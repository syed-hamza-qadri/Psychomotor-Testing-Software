using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace PsychomotorTesting.Infrastructure.Authentication;
public sealed partial class StagingAuthentication
{
    public static string NewRecoveryKey()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static byte[] DecodeRecoveryKey(string text)
    {
        var key=Convert.FromHexString(text.Trim());
        if(key.Length!=32){CryptographicOperations.ZeroMemory(key);throw new ArgumentException("Recovery key must contain 64 hexadecimal characters.");}
        return key;
    }
    private static byte[] FileDigest(string file){using var f=File.OpenRead(file);return SHA256.HashData(f);}
    private static void CheckIntegrity(string path,byte[] key)
    {
        using var c=AuthDatabase.Open(path,Convert.ToHexString(key),false);
        using var cmd=c.CreateCommand();cmd.CommandText="PRAGMA integrity_check;";
        if(!string.Equals(cmd.ExecuteScalar() as string,"ok",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Database integrity check failed.");
        cmd.CommandText="PRAGMA foreign_key_check;";using var reader=cmd.ExecuteReader();if(reader.Read())throw new InvalidOperationException("Foreign key integrity check failed.");
    }
    public void CreatePortableBackup(AuthSession session,string destination,string recoveryKey)
    {
        var secret=DecodeRecoveryKey(recoveryKey);
        try
        {
            lock(_gate)
            {
                destination=Path.GetFullPath(destination);
                if(!destination.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||File.Exists(destination))throw new InvalidOperationException("Choose a new ZIP filename.");
                if(_reviewLeases.Count!=0)throw new InvalidOperationException("Finish the active review first.");
                EnsureBackupSpace(destination);
                using(var connection=AuthDatabase.Open(_file,KeyText(),false))
                using(var db=AuthDatabase.FromConnection(connection))
                {var actor=RequireSession(db,session,true);Audit(db,actor.Id,"PortableBackupRequested");db.SaveChanges();}
                CheckIntegrity(_file,_key);
                if(new[]{"-wal","-shm","-journal"}.Any(s=>File.Exists(_file+s)))throw new InvalidOperationException("Database must be closed cleanly.");
                var digest=FileDigest(_file);var nonce=RandomNumberGenerator.GetBytes(12);var cipher=new byte[32];var tag=new byte[16];
                using(var aes=new AesGcm(secret,16))aes.Encrypt(nonce,_key,cipher,tag,digest);
                string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                    {
                        using(var zip=new ZipArchive(f,ZipArchiveMode.Create,true))
                        {
                            zip.CreateEntryFromFile(_file,"accounts.db",CompressionLevel.NoCompression);
                            using var e=zip.CreateEntry("recovery-v1.bin",CompressionLevel.NoCompression).Open();
                            e.Write(nonce);e.Write(tag);e.Write(cipher);e.Write(digest);
                        }
                        f.Flush(true);
                    }
                    using(var zip=ZipFile.OpenRead(temp))
                    using(var e=zip.GetEntry("accounts.db")!.Open())
                        if(!CryptographicOperations.FixedTimeEquals(SHA256.HashData(e),digest))throw new InvalidOperationException("Backup verification failed.");
                    File.Move(temp,destination,false);
                    RecordBackup(session);
                }
                finally{if(File.Exists(temp))File.Delete(temp);}
            }
        }
        finally{CryptographicOperations.ZeroMemory(secret);}
    }
    public static void RestorePortableBackup(string archive,string recoveryKey)
    {
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(string.IsNullOrWhiteSpace(local))throw new InvalidOperationException("Local application data is unavailable.");
        RestorePortableAt(Path.Combine(local,"EnduraLogics","ARSL-Psychomotor","AuthStaging-v1"),archive,recoveryKey);
    }
    internal static void RestorePortableAt(string root,string archive,string recoveryKey)
    {
        // No extraction of arbitrary entry paths. Only a new, empty account store can be restored.
        Directory.CreateDirectory(root);
        using var lease=new FileStream(Path.Combine(root,"instance.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        string target=Path.Combine(root,"accounts.db"),envelope=Path.Combine(root,"database-key.dpapi");
        if(File.Exists(target)||File.Exists(envelope)||new[]{"-wal","-shm","-journal"}.Any(s=>File.Exists(target+s)))
            throw new InvalidOperationException("Restore requires a new Windows application data profile. Existing data was not changed.");
        byte[] secret=DecodeRecoveryKey(recoveryKey),key=new byte[32];string temporary=Path.Combine(root,"restore-"+Guid.NewGuid().ToString("N")+".db");
        bool madeTarget=false,madeEnvelope=false;
        try
        {
            using(var zip=ZipFile.OpenRead(archive))
            {
                if(zip.Entries.Count!=2)throw new InvalidDataException("Invalid portable backup.");
                var data=zip.GetEntry("accounts.db")??throw new InvalidDataException("Database missing.");
                var entry=zip.GetEntry("recovery-v1.bin")??throw new InvalidDataException("Recovery envelope missing.");
                if(entry.Length!=92||data.Length<4096)throw new InvalidDataException("Invalid recovery package.");
                byte[] enc=new byte[92];using(var e=entry.Open())e.ReadExactly(enc);
                using(var aes=new AesGcm(secret,16))aes.Decrypt(enc.AsSpan(0,12),enc.AsSpan(28,32),enc.AsSpan(12,16),key,enc.AsSpan(60,32));
                // Refuse decompression beyond the currently available target disk capacity.
                var drive=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))!);
                if(data.Length>drive.AvailableFreeSpace)throw new IOException("Insufficient free space.");
                using(var e=data.Open())using(var f=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    byte[] buffer=new byte[81920];long copied=0;int n;
                    while((n=e.Read(buffer))>0){copied+=n;if(copied>data.Length)throw new InvalidDataException("Invalid backup entry length.");f.Write(buffer,0,n);}
                    if(copied!=data.Length)throw new InvalidDataException("Incomplete backup entry.");f.Flush(true);
                }
                if(!CryptographicOperations.FixedTimeEquals(FileDigest(temporary),enc.AsSpan(60,32)))throw new InvalidDataException("Backup integrity check failed.");
            }
            CheckIntegrity(temporary,key);
            // Reprotect for the current Windows account before activating the restored database.
            var wrapped=WindowsKeyProtection.Protect(key);
            using(var f=new FileStream(envelope,FileMode.CreateNew,FileAccess.Write,FileShare.None)){madeEnvelope=true;f.Write(wrapped);f.Flush(true);}
            File.Move(temporary,target,false);madeTarget=true;
        }
        catch
        {
            if(madeTarget)File.Delete(target);
            if(madeEnvelope)File.Delete(envelope);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);CryptographicOperations.ZeroMemory(key);
            if(File.Exists(temporary))File.Delete(temporary);
        }
    }
}
