using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace PsychomotorTesting.Infrastructure.Authentication;

public sealed record WorkspacePage<T>(IReadOnlyList<T> Rows,int Total);
public sealed partial class StagingAuthentication
{
    public WorkspacePage<CandidateRecord> SearchCandidates(AuthSession session,string query,string? norm,int page,int limit=50)
    {
        CheckPage(page,limit);
        lock(_gate)
        {
            using var c=AuthDatabase.Open(_file,KeyText(),false);using var db=AuthDatabase.FromConnection(c);
            _=RequireSession(db,session,false);
            var q=db.Candidates.AsNoTracking();
            if(!string.IsNullOrEmpty(norm))q=q.Where(x=>x.NormGroup==norm);
            query=query.Trim().ToUpperInvariant();
            if(query.Length>0)
            {
                var digits=query.Replace("-","").Replace(" ","");
                bool date=DateOnly.TryParseExact(query,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)&&day.Year is >=1900 and <=9998;
                var start=date?new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue,DateTimeKind.Local)).ToUnixTimeSeconds():long.MaxValue;
                var end=date?new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue,DateTimeKind.Local)).ToUnixTimeSeconds():long.MaxValue;
                q=q.Where(x=>x.Name.ToUpper().Contains(query)||x.Id.Contains(query)||(digits.Length>0&&(x.Cnic.Contains(digits)||x.Mobile.Contains(digits)))||(x.RegisteredUtc>=start&&x.RegisteredUtc<end));
            }
            int count=q.Count();
            return new(q.OrderBy(x=>x.Name).ThenBy(x=>x.Id).Skip(checked(page*limit)).Take(limit).ToArray().Select(ToRecord).ToArray(),count);
        }
    }
    public CandidateRecord? GetCandidate(AuthSession session,string id)
    {
        lock(_gate)
        {
            using var c=AuthDatabase.Open(_file,KeyText(),false);using var db=AuthDatabase.FromConnection(c);
            _=RequireSession(db,session,false);var value=db.Candidates.AsNoTracking().SingleOrDefault(x=>x.Id==id);return value==null?null:ToRecord(value);
        }
    }
    private static void CheckPage(int page,int limit)
    {if(page<0||limit is <1 or >100||page>int.MaxValue/limit)throw new ArgumentOutOfRangeException(nameof(page));}
    public WorkspacePage<AssessmentReviewSummary> SearchAssessmentReviews(AuthSession session,string query,string? mode,string? candidateId,int page,int limit=50)
    {
        CheckPage(page,limit);
        lock(_gate)
        {
            using var c=AuthDatabase.Open(_file,KeyText(),false);using var db=AuthDatabase.FromConnection(c);
            _=RequireSession(db,session,false);if(!ReviewTablesExist(c))return new([],0);
            var parameters=new List<(string Name,object Value)>();
            string where=" WHERE 1=1";
            if(!string.IsNullOrEmpty(mode)){where+=" AND s.Mode=$mode";parameters.Add(("$mode",mode));}
            if(!string.IsNullOrEmpty(candidateId)){where+=" AND s.CandidateId=$candidate";parameters.Add(("$candidate",candidateId));}
            query=query.Trim();
            if(query.Length>0)
            {
                where+=" AND (instr(upper(c.Name),upper($q))>0 OR instr(upper(s.CandidateId),upper($q))>0 OR instr(upper(s.Id),upper($q))>0";
                parameters.Add(("$q",query));
                if(DateOnly.TryParseExact(query,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)&&day.Year is >=1900 and <=9998)
                {
                    where+=" OR (s.StartedUtc >= $start AND s.StartedUtc < $end)";
                    parameters.Add(("$start",new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue,DateTimeKind.Local)).ToUnixTimeSeconds()));
                    parameters.Add(("$end",new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue,DateTimeKind.Local)).ToUnixTimeSeconds()));
                }
                where+=")";
            }
            const string from=" FROM AssessmentReviewSessionsV1 s JOIN CandidateProfiles c ON s.CandidateId=c.Id";
            int count;using(var cmd=ReviewCommand(c,null,"SELECT count(*)"+from+where,parameters.ToArray()))count=Convert.ToInt32(cmd.ExecuteScalar());
            parameters.Add(("$limit",limit));parameters.Add(("$offset",checked(page*limit)));
            using var rows=ReviewCommand(c,null,"SELECT s.Id,s.CandidateId,c.Name,s.Mode,s.StartedUtc,s.Status,s.Reason,s.Modules"+from+where+" ORDER BY s.StartedUtc DESC,s.Id DESC LIMIT $limit OFFSET $offset",parameters.ToArray());
            using var reader=rows.ExecuteReader();var result=new List<AssessmentReviewSummary>(limit);
            while(reader.Read())result.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(4)).ToLocalTime().ToString("yyyy-MM-dd"),reader.GetString(5)=="In progress"?"Interrupted (not finalized)":reader.GetString(5),reader.GetString(6),reader.GetString(7)));
            return new(result,count);
        }
    }
    private void InitializeWorkspaceIndexes()
    {
        lock(_gate)
        {
            using var c=AuthDatabase.Open(_file,KeyText(),false);using var tx=c.BeginTransaction();
            using(var cmd=ReviewCommand(c,tx,ReviewSchema))cmd.ExecuteNonQuery();
            using(var cmd=ReviewCommand(c,tx,"""
                CREATE TABLE IF NOT EXISTS WorkspaceMigrationHistory (Version INTEGER PRIMARY KEY, AppliedUtc INTEGER NOT NULL);
                CREATE INDEX IF NOT EXISTS IX_CandidateProfiles_Name_Id ON CandidateProfiles(Name,Id);
                CREATE INDEX IF NOT EXISTS IX_CandidateProfiles_Norm_Name_Id ON CandidateProfiles(NormGroup,Name,Id);
                CREATE INDEX IF NOT EXISTS IX_ReviewSessions_Started ON AssessmentReviewSessionsV1(StartedUtc DESC,Id DESC);
                CREATE INDEX IF NOT EXISTS IX_ReviewSessions_Candidate_Started ON AssessmentReviewSessionsV1(CandidateId,StartedUtc DESC,Id DESC);
                CREATE INDEX IF NOT EXISTS IX_ReviewSessions_Mode_Started ON AssessmentReviewSessionsV1(Mode,StartedUtc DESC,Id DESC);
                INSERT OR IGNORE INTO WorkspaceMigrationHistory(Version,AppliedUtc) VALUES(1,$now);
                CREATE TABLE IF NOT EXISTS CandidateIdSequence (Id INTEGER PRIMARY KEY CHECK(Id=1), LastIssued INTEGER NOT NULL CHECK(LastIssued>=0));
                INSERT OR IGNORE INTO CandidateIdSequence(Id,LastIssued)
                    SELECT 1,COALESCE(MAX(CAST(substr(Id,6) AS INTEGER)),0)
                    FROM CandidateProfiles WHERE Id LIKE 'ARSL-%' AND length(substr(Id,6)) BETWEEN 1 AND 12
                    AND substr(Id,6) NOT GLOB '*[^0-9]*';
                INSERT OR IGNORE INTO WorkspaceMigrationHistory(Version,AppliedUtc) VALUES(2,$now);
                """,("$now",Now)))cmd.ExecuteNonQuery();
            tx.Commit();
        }
    }
    public IReadOnlyList<string> GetAnonymousModuleCounts(AuthSession session)
    {
        lock(_gate)
        {
            using var c=AuthDatabase.Open(_file,KeyText(),false);using var db=AuthDatabase.FromConnection(c);
            var actor=RequireSession(db,session,true);
            var rows=new List<string>{"Session type,Module,Completed,Incomplete"};
            if(ReviewTablesExist(c))
            {
                using var cmd=ReviewCommand(c,null,"""
                    SELECT s.Mode,m.Code,SUM(CASE WHEN m.Completed=1 THEN 1 ELSE 0 END),
                    SUM(CASE WHEN m.Completed=0 THEN 1 ELSE 0 END)
                    FROM AssessmentReviewModulesV1 m JOIN AssessmentReviewSessionsV1 s ON s.Id=m.SessionId
                    WHERE s.Status<>'In progress' GROUP BY s.Mode,m.Code ORDER BY s.Mode,m.Code
                    """);
                using var reader=cmd.ExecuteReader();
                while(reader.Read())rows.Add($"{reader.GetString(0)},{reader.GetString(1)},{reader.GetInt64(2)},{reader.GetInt64(3)}");
            }
            Audit(db,actor.Id,"AnonymousAggregateExportAuthorized");db.SaveChanges();return rows;
        }
    }
}
