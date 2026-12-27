using System.IO.Compression;
using System.Security.Cryptography;
namespace PsychomotorTesting.Infrastructure.Authentication;

public sealed partial class StagingAuthentication
{
    // A backup is bound to the same Windows DPAPI identity. It is not a
    // portable recovery key, and restore is never allowed over an open database.
    public void CreateHardwareReviewBackup(AuthSession session,string destination)
    {
        lock(_gate)
        {
            destination=Path.GetFullPath(destination);
            if(!destination.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||File.Exists(destination))
                throw new InvalidOperationException("Choose a new ZIP filename.");
            if(_reviewLeases.Count!=0)throw new InvalidOperationException("Finish the active review first.");
            EnsureBackupSpace(destination);
            using(var connection=AuthDatabase.Open(_file,KeyText(),false))
            using(var db=AuthDatabase.FromConnection(connection))
            {
                var actor=RequireSession(db,session,true);
                Audit(db,actor.Id,"EncryptedBackupRequested");db.SaveChanges();
                using var check=connection.CreateCommand();check.CommandText="PRAGMA integrity_check;";
                if(!string.Equals(check.ExecuteScalar() as string,"ok",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Database integrity check failed.");
            }
            if(new[]{"-wal","-shm","-journal"}.Any(s=>File.Exists(_file+s)))throw new InvalidOperationException("The database is not closed cleanly.");
            var keyfile=Path.Combine(Path.GetDirectoryName(_file)!,"database-key.dpapi");
            string temporary=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var fs=new FileStream(temporary,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                {
                    using(var zip=new ZipArchive(fs,ZipArchiveMode.Create,true))
                    {
                        zip.CreateEntryFromFile(_file,"accounts.db",CompressionLevel.NoCompression);
                        zip.CreateEntryFromFile(keyfile,"database-key.dpapi",CompressionLevel.NoCompression);
                    }
                    fs.Flush(true);
                }
                using(var zip=ZipFile.OpenRead(temporary))
                {
                    foreach(var (name,path) in new[]{("accounts.db",_file),("database-key.dpapi",keyfile)})
                    {
                        using var entry=zip.GetEntry(name)!.Open();using var original=File.OpenRead(path);
                        if(!CryptographicOperations.FixedTimeEquals(SHA256.HashData(entry),SHA256.HashData(original)))
                            throw new InvalidOperationException("Backup verification failed.");
                    }
                }
                File.Move(temporary,destination,false);
                RecordBackup(session);
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
    }
    // The copy and its verification need room for one more copy of the database. Network paths are not measured.
    private void EnsureBackupSpace(string destination)
    {
        var need=new FileInfo(_file).Length+(16L<<20);
        try
        {
            var root=Path.GetPathRoot(destination);
            if(string.IsNullOrEmpty(root))return;
            if(new DriveInfo(root).AvailableFreeSpace<need)throw new IOException("Not enough free space on the destination drive for this backup.");
        }
        catch(ArgumentException){}
        catch(UnauthorizedAccessException){}
    }
    // The finished backup is recorded in the audit trail so the last backup date can be shown.
    // A failed record must not turn a finished backup into an error.
    private void RecordBackup(AuthSession session)
    {
        try
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            var actor=RequireSession(db,session,true);
            Audit(db,actor.Id,"BackupCompleted");db.SaveChanges();
        }
        catch(Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or IOException or Microsoft.Data.Sqlite.SqliteException or Microsoft.EntityFrameworkCore.DbUpdateException){}
    }
    public DateTimeOffset? LastBackupUtc(AuthSession session)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,true);
            var last=db.Audit.Where(a=>a.Event=="BackupCompleted").Max(a=>(long?)a.OccurredUtc);
            return last is null?null:DateTimeOffset.FromUnixTimeSeconds(last.Value);
        }
    }
    // Restore from the sign in screen. Only an empty profile (no administrator yet, so no other data can exist) is replaced.
    // The empty store is moved aside, never deleted. The program must be closed and opened again afterwards.
    public void RestoreIntoEmptyProfile(string archive,string recoveryKey)
    {
        string root;
        lock(_gate)
        {
            if(_disposed)throw new ObjectDisposedException(nameof(StagingAuthentication));
            if(!RequiresAdministratorSetup())throw new InvalidOperationException("Restore requires an empty profile. Existing data was not changed.");
            root=Path.GetDirectoryName(_file)!;
        }
        Dispose();
        var aside=Path.Combine(root,"empty-profile-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(aside);
        var moved=new List<(string From,string To)>();
        try
        {
            foreach(var name in new[]{"accounts.db","accounts.db-wal","accounts.db-shm","accounts.db-journal","database-key.dpapi"})
            {
                var from=Path.Combine(root,name);
                if(!File.Exists(from))continue;
                var to=Path.Combine(aside,name);
                File.Move(from,to);moved.Add((from,to));
            }
            RestorePortableAt(root,archive,recoveryKey);
        }
        catch
        {
            foreach(var (from,to) in moved)if(File.Exists(to)&&!File.Exists(from))File.Move(to,from);
            throw;
        }
    }
    public void AuthorizeReviewExport(AuthSession session,string id)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            var actor=RequireSession(db,session,true);
            if(!ReviewTablesExist(connection))throw new InvalidOperationException("No saved assessments.");
            using(var cmd=ReviewCommand(connection,null,"SELECT count(*) FROM AssessmentReviewSessionsV1 WHERE Id=$id AND Status<>'In progress';",("$id",id)))
                if(Convert.ToInt32(cmd.ExecuteScalar())!=1)throw new InvalidOperationException("Assessment report unavailable.");
            Audit(db,actor.Id,"AssessmentReportExportAuthorized");db.SaveChanges();
        }
    }
}
