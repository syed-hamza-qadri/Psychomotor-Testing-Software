namespace PsychomotorTesting.Infrastructure.Authentication;

public sealed record DatabaseCapacityInfo(long FileBytes,long PageSize,long PageCount,long MaximumPages,long? FreeDiskBytes,
    long CandidateCount,long CompletedAssessments,long TotalSessions)
{
    public long MaximumBytes => checked(PageSize*MaximumPages);
}

public sealed partial class StagingAuthentication
{
    // Admin-only, read-only inspection of the existing encrypted store.
    // No key, path or candidate identity is exposed to the UI.
    public DatabaseCapacityInfo GetDatabaseCapacity(AuthSession session)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,true);
            long Scalar(string sql)
            {
                using var cmd=connection.CreateCommand();cmd.CommandText=sql;
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
            long pages=Scalar("PRAGMA page_count;");
            long size=Scalar("PRAGMA page_size;");
            long max=Scalar("PRAGMA max_page_count;");
            long candidates=Scalar("SELECT COUNT(*) FROM CandidateProfiles;");
            long total=0,completed=0;
            if(ReviewTablesExist(connection))
            {
                total=Scalar("SELECT COUNT(*) FROM AssessmentReviewSessionsV1;");
                completed=Scalar("SELECT COUNT(*) FROM AssessmentReviewSessionsV1 WHERE Status='Completed' AND Mode='Full assessment';");
            }
            long? free=null;
            try
            {
                var root=Path.GetPathRoot(Path.GetFullPath(_file));
                if(!string.IsNullOrEmpty(root))free=new DriveInfo(root).AvailableFreeSpace;
            }
            catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
            return new(new FileInfo(_file).Length,size,pages,max,free,candidates,completed,total);
        }
    }
}
