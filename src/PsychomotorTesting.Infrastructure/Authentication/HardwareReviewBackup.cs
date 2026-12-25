using System.IO.Compression;
using System.Security.Cryptography;
namespace PsychomotorTesting.Infrastructure.Authentication;

public sealed partial class StagingAuthentication
{
    private void RecoverUnfinishedReviews()
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            if(!ReviewTablesExist(connection))return;
            using var tx=connection.BeginTransaction();
            using var cmd=ReviewCommand(connection,tx,
                "UPDATE AssessmentReviewSessionsV1 SET Status='Incomplete',Reason='Application closed before the session was finalized.',EndedUtc=$now WHERE Status='In progress';",("$now",Now));
            cmd.ExecuteNonQuery();tx.Commit();
        }
    }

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
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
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
