using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace PsychomotorTesting.Infrastructure.Authentication;

// Explicit, narrowly scoped authorization for a development assessment. It
// cannot open candidate profiles or administrative pages.
public sealed class AssessmentReviewGrant
{
    internal AssessmentReviewGrant(Guid token,string id){Token=token;Id=id;}
    internal Guid Token{get;}
    public string Id{get;}
}
public sealed record AssessmentReviewSummary(string Id,string CandidateId,string Candidate,string Mode,
    string Date,string Status,string Reason,string Modules);
public sealed record AssessmentModuleSummary(string Code,bool Completed,string Summary,string Payload);

public sealed partial class StagingAuthentication
{
    private sealed record ReviewLease(Guid SessionToken,long ActorId,string Role,string Id,string CandidateId,string[] Modules,long Started);
    private readonly Dictionary<Guid,ReviewLease> _reviewLeases=[];
    private static readonly string[] ReviewOrder=["DT","SIGNAL","2HAND","ZBA","COG"];
    private const string ReviewSchema="""
        CREATE TABLE IF NOT EXISTS AssessmentReviewSessionsV1 (
          Id TEXT PRIMARY KEY NOT NULL,
          CandidateId TEXT NOT NULL REFERENCES CandidateProfiles(Id) ON DELETE RESTRICT,
          ActorId INTEGER NOT NULL REFERENCES UserAccounts(Id) ON DELETE RESTRICT,
          Mode TEXT NOT NULL CHECK(Mode IN ('Practice','Full assessment')),
          Modules TEXT NOT NULL, StartedUtc INTEGER NOT NULL, EndedUtc INTEGER,
          Status TEXT NOT NULL CHECK(Status IN ('In progress','Completed','Incomplete')), Reason TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS AssessmentReviewModulesV1 (
          SessionId TEXT NOT NULL REFERENCES AssessmentReviewSessionsV1(Id) ON DELETE RESTRICT,
          Ordinal INTEGER NOT NULL CHECK(Ordinal BETWEEN 1 AND 5),
          Code TEXT NOT NULL CHECK(Code IN ('DT','SIGNAL','2HAND','ZBA','COG')),
          Completed INTEGER NOT NULL CHECK(Completed IN (0,1)),
          Summary TEXT NOT NULL, Payload TEXT NOT NULL, SavedUtc INTEGER NOT NULL,
          PRIMARY KEY(SessionId,Ordinal), UNIQUE(SessionId,Code)
        );
        CREATE TRIGGER IF NOT EXISTS AssessmentReviewModulesV1_NoUpdate
          BEFORE UPDATE ON AssessmentReviewModulesV1 BEGIN SELECT RAISE(ABORT,'Raw review result is immutable'); END;
        CREATE TRIGGER IF NOT EXISTS AssessmentReviewModulesV1_NoDelete
          BEFORE DELETE ON AssessmentReviewModulesV1 BEGIN SELECT RAISE(ABORT,'Raw review result is immutable'); END;
        """;
    private static SqliteCommand ReviewCommand(SqliteConnection connection,SqliteTransaction? tx,string sql,params (string Name,object Value)[] parameters)
    {
        var cmd=connection.CreateCommand();cmd.Transaction=tx;cmd.CommandText=sql;
        foreach(var (name,value) in parameters)cmd.Parameters.AddWithValue(name,value);
        return cmd;
    }
    private static bool ReviewTablesExist(SqliteConnection connection)
    {
        using var cmd=ReviewCommand(connection,null,"SELECT count(*) FROM sqlite_master WHERE type='table' AND name IN ('AssessmentReviewSessionsV1','AssessmentReviewModulesV1');");
        var n=Convert.ToInt32(cmd.ExecuteScalar());
        if(n==1)throw new InvalidOperationException("Assessment review schema incomplete.");
        return n==2;
    }
    public AssessmentReviewGrant BeginAssessmentReview(AuthSession session,string candidateId,bool full,string[] modules)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var tx=connection.BeginTransaction();
            using var db=AuthDatabase.FromConnection(connection);db.Database.UseTransaction(tx);
            var actor=RequireSession(db,session,false);
            if(full?!modules.SequenceEqual(ReviewOrder):modules.Length!=1||!ReviewOrder.Contains(modules[0]))
                throw new ArgumentException("Invalid assessment module sequence.");
            var candidate=db.Candidates.SingleOrDefault(c=>c.Id==candidateId);
            if(candidate is null||!candidate.Consent||candidate.Cnic.Length!=13||candidate.Mobile.Length==0||
                !DateOnly.TryParseExact(candidate.BirthDate,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,out var birth)||birth>DateOnly.FromDateTime(_clock.GetLocalNow().DateTime).AddYears(-18))
                throw new InvalidOperationException("Candidate profile and consent must be valid.");
            if(_reviewLeases.Values.Any(l=>l.SessionToken==session.Token))throw new InvalidOperationException("A review is already active.");
            using(var schema=ReviewCommand(connection,tx,ReviewSchema))schema.ExecuteNonQuery();
            string id="RV-"+Guid.NewGuid().ToString("N").ToUpperInvariant();
            using(var cmd=ReviewCommand(connection,tx,"INSERT INTO AssessmentReviewSessionsV1(Id,CandidateId,ActorId,Mode,Modules,StartedUtc,Status,Reason) VALUES($id,$candidate,$actor,$mode,$modules,$now,'In progress','');",
                ("$id",id),("$candidate",candidateId),("$actor",actor.Id),("$mode",full?"Full assessment":"Practice"),("$modules",string.Join(", ",modules)),("$now",Now)))cmd.ExecuteNonQuery();
            Audit(db,actor.Id,"AssessmentReviewStarted");db.SaveChanges();tx.Commit();
            var token=Guid.NewGuid();_reviewLeases[token]=new(session.Token,actor.Id,actor.Role,id,candidateId,modules.ToArray(),_clock.GetTimestamp());
            return new(token,id);
        }
    }
    private ReviewLease RequireReview(AuthDatabase db,AssessmentReviewGrant grant)
    {
        if(!_reviewLeases.TryGetValue(grant.Token,out var lease)||lease.Id!=grant.Id||
            !_sessions.TryGetValue(lease.SessionToken,out var stored)||stored.AccountId!=lease.ActorId)
            throw new UnauthorizedAccessException("Assessment review authorization revoked.");
        var account=db.Accounts.AsNoTracking().SingleOrDefault(a=>a.Id==lease.ActorId);
        if(account is null||!account.Enabled||account.Role!=lease.Role||
            !db.Candidates.Any(c=>c.Id==lease.CandidateId&&c.Consent))
            throw new UnauthorizedAccessException("Assessment review access denied.");
        return lease;
    }
    public void AppendAssessmentModule(AssessmentReviewGrant grant,string code,bool completed,string summary,string payload)
    {
        lock(_gate)
        {
            if(payload.Length is <2 or >8_000_000||summary.Length>500)throw new ArgumentException("Invalid review result size.");
            using(var doc=JsonDocument.Parse(payload)){if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Invalid review result.");}
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var tx=connection.BeginTransaction();
            using var db=AuthDatabase.FromConnection(connection);db.Database.UseTransaction(tx);
            var lease=RequireReview(db,grant);
            int n;
            using(var cmd=ReviewCommand(connection,tx,"SELECT count(*) FROM AssessmentReviewModulesV1 WHERE SessionId=$id;",("$id",lease.Id)))n=Convert.ToInt32(cmd.ExecuteScalar());
            using(var cmd=ReviewCommand(connection,tx,"SELECT count(*) FROM AssessmentReviewModulesV1 WHERE SessionId=$id AND Completed=0;",("$id",lease.Id)))
                if(Convert.ToInt32(cmd.ExecuteScalar())!=0)throw new InvalidOperationException("Incomplete module cannot be followed by another module.");
            if(n>=lease.Modules.Length||code!=lease.Modules[n])throw new InvalidOperationException("Unexpected or duplicate module.");
            using(var cmd=ReviewCommand(connection,tx,"INSERT INTO AssessmentReviewModulesV1(SessionId,Ordinal,Code,Completed,Summary,Payload,SavedUtc) SELECT $id,$ordinal,$code,$complete,$summary,$payload,$now WHERE EXISTS (SELECT 1 FROM AssessmentReviewSessionsV1 WHERE Id=$id AND Status='In progress');",
                ("$id",lease.Id),("$ordinal",n+1),("$code",code),("$complete",completed?1:0),("$summary",summary),("$payload",payload),("$now",Now)))
                if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Assessment review is closed.");
            EnsureRecovery(connection,tx);
            using(var cp=ReviewCommand(connection,tx,"UPDATE AssessmentReviewRecoveryV1 SET CheckpointCode='',Checkpoint='' WHERE SessionId=$id;",("$id",lease.Id)))cp.ExecuteNonQuery();
            Audit(db,lease.ActorId,"AssessmentModuleRecorded");db.SaveChanges();tx.Commit();
        }
    }
    public void FinishAssessmentReview(AssessmentReviewGrant grant,bool completed,string reason)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var tx=connection.BeginTransaction();
            using var db=AuthDatabase.FromConnection(connection);db.Database.UseTransaction(tx);
            var lease=RequireReview(db,grant);
            using(var cmd=ReviewCommand(connection,tx,"SELECT count(*) FROM AssessmentReviewModulesV1 WHERE SessionId=$id AND Completed=1;",("$id",lease.Id)))
                if(completed&&Convert.ToInt32(cmd.ExecuteScalar())!=lease.Modules.Length)throw new InvalidOperationException("All modules must be completed.");
            string state=completed?"Completed":"Incomplete";
            string history=RecoverySummary(connection,tx,lease.Id);
            string stored=completed?history:Required(reason,500,"Interruption reason")+(history.Length>0?" | "+history:"");
            using(var cmd=ReviewCommand(connection,tx,"UPDATE AssessmentReviewSessionsV1 SET Status=$status,Reason=$reason,EndedUtc=$now WHERE Id=$id AND Status='In progress';",
                ("$status",state),("$reason",stored),("$now",Now),("$id",lease.Id)))
                if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Assessment review is closed.");
            Audit(db,lease.ActorId,completed?"AssessmentReviewCompleted":"AssessmentReviewIncomplete");db.SaveChanges();tx.Commit();
            _reviewLeases.Remove(grant.Token);
        }
    }
    public IReadOnlyList<AssessmentReviewSummary> ListAssessmentReviews(AuthSession session)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,false);
            if(!ReviewTablesExist(connection))return [];
            using var cmd=ReviewCommand(connection,null,"SELECT s.Id,s.CandidateId,c.Name,s.Mode,s.StartedUtc,s.Status,s.Reason,s.Modules FROM AssessmentReviewSessionsV1 s JOIN CandidateProfiles c ON s.CandidateId=c.Id ORDER BY s.StartedUtc;");
            using var reader=cmd.ExecuteReader();
            var rows=new List<AssessmentReviewSummary>();
            while(reader.Read())rows.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),
                DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(4)).ToLocalTime().ToString("yyyy-MM-dd"),
                reader.GetString(5)=="In progress"?"Interrupted (not finalized)":reader.GetString(5),reader.GetString(6),reader.GetString(7)));
            return rows;
        }
    }
    public IReadOnlyList<AssessmentModuleSummary> GetAssessmentModules(AuthSession session,string id)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,false);
            if(!ReviewTablesExist(connection))return [];
            using var cmd=ReviewCommand(connection,null,"SELECT Code,Completed,Summary,Payload FROM AssessmentReviewModulesV1 WHERE SessionId=$id ORDER BY Ordinal;",("$id",id));
            using var reader=cmd.ExecuteReader();
            var rows=new List<AssessmentModuleSummary>();
            while(reader.Read())rows.Add(new(reader.GetString(0),reader.GetInt64(1)!=0,reader.GetString(2),reader.GetString(3)));
            return rows;
        }
    }
}
