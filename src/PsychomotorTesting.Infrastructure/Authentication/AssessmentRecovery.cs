using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.Json;

namespace PsychomotorTesting.Infrastructure.Authentication;

// A session that stopped before it was finished. State Paused: the operator ended it for a valid reason.
// State Interrupted: the computer, power or application stopped unexpectedly.
public sealed record ReviewRecoveryEntry(string Id,string CandidateId,string Candidate,string Mode,string State,string Reason,
    string Updated,int Recoveries,int CompletedModules,int TotalModules,bool CanResume,string Note);

public sealed record ReviewResume(AssessmentReviewGrant Grant,string[] Modules,string[] CompletedCodes,string CheckpointCode,string CheckpointJson);

public sealed partial class StagingAuthentication
{
    // A session can be resumed twice at most, and only within 24 hours of the stop.
    public const int MaxRecoveries=2;
    public const int ResumeWindowHours=24;
    private const string RecoverySchema="""
        CREATE TABLE IF NOT EXISTS AssessmentReviewRecoveryV1 (
          SessionId TEXT PRIMARY KEY NOT NULL REFERENCES AssessmentReviewSessionsV1(Id) ON DELETE RESTRICT,
          State TEXT NOT NULL CHECK(State IN ('Active','Interrupted','Paused')),
          Reason TEXT NOT NULL, Recoveries INTEGER NOT NULL, CheckpointCode TEXT NOT NULL, Checkpoint TEXT NOT NULL,
          Log TEXT NOT NULL, UpdatedUtc INTEGER NOT NULL
        );
        """;
    private static void EnsureRecovery(SqliteConnection connection,SqliteTransaction? tx)
    {
        using var cmd=ReviewCommand(connection,tx,RecoverySchema);
        cmd.ExecuteNonQuery();
    }
    private string LogLine(string text)=>_clock.GetLocalNow().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+" "+text;
    private static string AppendLog(string log,string line)=>log.Length==0?line:log+"\n"+line;

    // Latest progress of the module that is running. Written after each completed unit of the module.
    public void SaveAssessmentCheckpoint(AssessmentReviewGrant grant,string code,string json)
    {
        lock(_gate)
        {
            if(json.Length is <2 or >8_000_000||!ReviewOrder.Contains(code))throw new ArgumentException("Invalid checkpoint.");
            using(var doc=JsonDocument.Parse(json)){if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Invalid checkpoint.");}
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var tx=connection.BeginTransaction();
            using var db=AuthDatabase.FromConnection(connection);db.Database.UseTransaction(tx);
            var lease=RequireReview(db,grant);
            if(!lease.Modules.SequenceEqual(ReviewOrder))throw new InvalidOperationException("Invalid checkpoint.");
            EnsureRecovery(connection,tx);
            using var cmd=ReviewCommand(connection,tx,"INSERT INTO AssessmentReviewRecoveryV1(SessionId,State,Reason,Recoveries,CheckpointCode,Checkpoint,Log,UpdatedUtc) VALUES($id,'Active','',0,$code,$cp,'',$now) "+
                "ON CONFLICT(SessionId) DO UPDATE SET State='Active',CheckpointCode=$code,Checkpoint=$cp,UpdatedUtc=$now;",
                ("$id",lease.Id),("$code",code),("$cp",json),("$now",Now));
            cmd.ExecuteNonQuery();
            tx.Commit();
        }
    }

    // The operator ended the session for a valid reason. Completed modules and the checkpoint stay, the session can be resumed.
    public void PauseAssessmentReview(AssessmentReviewGrant grant,string reason)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var tx=connection.BeginTransaction();
            using var db=AuthDatabase.FromConnection(connection);db.Database.UseTransaction(tx);
            var lease=RequireReview(db,grant);
            if(!lease.Modules.SequenceEqual(ReviewOrder))throw new InvalidOperationException("Only a full assessment can be paused.");
            reason=Required(reason,500,"Pause reason");
            EnsureRecovery(connection,tx);
            string log="";
            using(var read=ReviewCommand(connection,tx,"SELECT Log FROM AssessmentReviewRecoveryV1 WHERE SessionId=$id;",("$id",lease.Id)))
                if(read.ExecuteScalar() is string existing)log=existing;
            log=AppendLog(log,LogLine("Paused: "+reason));
            using(var cmd=ReviewCommand(connection,tx,"INSERT INTO AssessmentReviewRecoveryV1(SessionId,State,Reason,Recoveries,CheckpointCode,Checkpoint,Log,UpdatedUtc) VALUES($id,'Paused',$reason,0,'','',$log,$now) "+
                "ON CONFLICT(SessionId) DO UPDATE SET State='Paused',Reason=$reason,Log=$log,UpdatedUtc=$now;",
                ("$id",lease.Id),("$reason",reason),("$log",log),("$now",Now)))
                if(cmd.ExecuteNonQuery()<1)throw new InvalidOperationException("Assessment review is closed.");
            Audit(db,lease.ActorId,"AssessmentReviewPaused");db.SaveChanges();tx.Commit();
            _reviewLeases.Remove(grant.Token);
        }
    }

    private const string RecoveryListSql="""
        SELECT s.Id,s.CandidateId,c.Name,s.Mode,s.Modules,r.State,r.Reason,r.UpdatedUtc,r.Recoveries,r.Log,
               (SELECT count(*) FROM AssessmentReviewModulesV1 m WHERE m.SessionId=s.Id AND m.Completed=1)
        FROM AssessmentReviewSessionsV1 s JOIN CandidateProfiles c ON s.CandidateId=c.Id
        JOIN AssessmentReviewRecoveryV1 r ON r.SessionId=s.Id
        WHERE s.Status='In progress' AND r.State IN ('Interrupted','Paused') ORDER BY r.UpdatedUtc DESC;
        """;

    public IReadOnlyList<ReviewRecoveryEntry> ListInterruptedReviews(AuthSession session)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,false);
            if(!ReviewTablesExist(connection))return [];
            EnsureRecovery(connection,null);
            using var cmd=ReviewCommand(connection,null,RecoveryListSql);
            using var reader=cmd.ExecuteReader();
            var rows=new List<ReviewRecoveryEntry>();
            long now=Now;
            while(reader.Read())
            {
                long updated=reader.GetInt64(7);int recoveries=reader.GetInt32(8);
                bool inWindow=now-updated<=ResumeWindowHours*3600L;
                string note=!inWindow?"The 24 hour resume window has passed.":recoveries>=MaxRecoveries?"The session was already resumed twice.":"";
                string reason=reader.GetString(6);
                if(reason.Length==0)reason="Application or computer stopped unexpectedly.";
                rows.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),reader.GetString(5),reason,
                    DateTimeOffset.FromUnixTimeSeconds(updated).ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture),
                    recoveries,reader.GetInt32(10),reader.GetString(4).Split(", ").Length,inWindow&&recoveries<MaxRecoveries,note));
            }
            return rows;
        }
    }

    // Takes over an interrupted or paused session. Only the operator who started it or an administrator can resume it.
    public ReviewResume ResumeAssessmentReview(AuthSession session,string id)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var tx=connection.BeginTransaction();
            using var db=AuthDatabase.FromConnection(connection);db.Database.UseTransaction(tx);
            var actor=RequireSession(db,session,false);
            if(_reviewLeases.Values.Any(l=>l.SessionToken==session.Token))throw new InvalidOperationException("A review is already active.");
            if(!ReviewTablesExist(connection))throw new InvalidOperationException("Session cannot be resumed.");
            EnsureRecovery(connection,tx);
            string candidateId,modulesText,state,log,checkpointCode,checkpoint;long actorId,updated;int recoveries;
            using(var cmd=ReviewCommand(connection,tx,"SELECT s.CandidateId,s.Modules,s.ActorId,r.State,r.Log,r.CheckpointCode,r.Checkpoint,r.UpdatedUtc,r.Recoveries FROM AssessmentReviewSessionsV1 s JOIN AssessmentReviewRecoveryV1 r ON r.SessionId=s.Id WHERE s.Id=$id AND s.Status='In progress' AND s.Mode='Full assessment';",("$id",id)))
            using(var reader=cmd.ExecuteReader())
            {
                if(!reader.Read())throw new InvalidOperationException("Session cannot be resumed.");
                candidateId=reader.GetString(0);modulesText=reader.GetString(1);actorId=reader.GetInt64(2);state=reader.GetString(3);log=reader.GetString(4);
                checkpointCode=reader.GetString(5);checkpoint=reader.GetString(6);updated=reader.GetInt64(7);recoveries=reader.GetInt32(8);
            }
            if(state is not ("Interrupted" or "Paused"))throw new InvalidOperationException("Session cannot be resumed.");
            if(actor.Role!="Administrator"&&actor.Id!=actorId)throw new UnauthorizedAccessException("Only the operator who started the session or an administrator can resume it.");
            if(Now-updated>ResumeWindowHours*3600L)throw new InvalidOperationException("The resume window has passed.");
            if(recoveries>=MaxRecoveries)throw new InvalidOperationException("The session was already resumed twice.");
            var candidate=db.Candidates.SingleOrDefault(c=>c.Id==candidateId);
            if(candidate is null||!candidate.Consent||candidate.Cnic.Length!=13||candidate.Mobile.Length==0||
                !DateOnly.TryParseExact(candidate.BirthDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var birth)||
                birth>DateOnly.FromDateTime(_clock.GetLocalNow().DateTime).AddYears(-18))
                throw new InvalidOperationException("Candidate profile and consent must be valid.");
            var modules=modulesText.Split(", ");
            if(!modules.SequenceEqual(ReviewOrder))throw new InvalidOperationException("Session cannot be resumed.");
            var completed=new List<string>();
            using(var cmd=ReviewCommand(connection,tx,"SELECT Code,Completed FROM AssessmentReviewModulesV1 WHERE SessionId=$id ORDER BY Ordinal;",("$id",id)))
            using(var reader=cmd.ExecuteReader())
                while(reader.Read()){if(reader.GetInt64(1)==0)throw new InvalidOperationException("Session cannot be resumed.");completed.Add(reader.GetString(0));}
            if(completed.Count>=modules.Length)throw new InvalidOperationException("Session cannot be resumed.");
            log=AppendLog(log,LogLine("Resumed by "+actor.Role.ToLowerInvariant()+" (resume "+(recoveries+1)+" of "+MaxRecoveries+")"));
            using(var cmd=ReviewCommand(connection,tx,"UPDATE AssessmentReviewRecoveryV1 SET State='Active',Recoveries=$n,Log=$log,UpdatedUtc=$now WHERE SessionId=$id;",
                ("$n",recoveries+1),("$log",log),("$now",Now),("$id",id)))cmd.ExecuteNonQuery();
            Audit(db,actor.Id,"AssessmentReviewResumed");db.SaveChanges();tx.Commit();
            var token=Guid.NewGuid();
            _reviewLeases[token]=new(session.Token,actor.Id,actor.Role,id,candidateId,modules,_clock.GetTimestamp());
            // A checkpoint belongs to the first module that is not completed.
            if(checkpointCode.Length>0&&checkpointCode!=modules[completed.Count]){checkpointCode="";checkpoint="";}
            return new(new(token,id),modules,completed.ToArray(),checkpointCode,checkpoint);
        }
    }

    // The operator decides not to resume. Completed results are kept and the session is marked incomplete.
    public void CloseInterruptedReview(AuthSession session,string id,string reason)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var tx=connection.BeginTransaction();
            using var db=AuthDatabase.FromConnection(connection);db.Database.UseTransaction(tx);
            var actor=RequireSession(db,session,false);
            reason=Required(reason,500,"Reason");
            if(!ReviewTablesExist(connection))throw new InvalidOperationException("Session cannot be closed.");
            EnsureRecovery(connection,tx);
            using(var cmd=ReviewCommand(connection,tx,"UPDATE AssessmentReviewSessionsV1 SET Status='Incomplete',Reason=$reason,EndedUtc=$now WHERE Id=$id AND Status='In progress' AND Id NOT IN (SELECT SessionId FROM AssessmentReviewRecoveryV1 WHERE State='Active');",
                ("$reason",reason),("$now",Now),("$id",id)))
                if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Session cannot be closed.");
            Audit(db,actor.Id,"AssessmentReviewClosedIncomplete");db.SaveChanges();tx.Commit();
        }
    }

    // Text for the report: every pause, interruption and resume of the session.
    private string RecoverySummary(SqliteConnection connection,SqliteTransaction tx,string id)
    {
        EnsureRecovery(connection,tx);
        using var cmd=ReviewCommand(connection,tx,"SELECT Log FROM AssessmentReviewRecoveryV1 WHERE SessionId=$id;",("$id",id));
        if(cmd.ExecuteScalar() is not string log||log.Length==0)return "";
        string text=log.Replace("\n","; ");
        return text.Length>700?text[..700]:text;
    }

    private void RecoverUnfinishedReviews()
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            if(!ReviewTablesExist(connection))return;
            using var tx=connection.BeginTransaction();
            EnsureRecovery(connection,tx);
            var open=new List<(string Id,string Mode,int Completed,string? State,long Updated,int Recoveries,string Log)>();
            using(var cmd=ReviewCommand(connection,tx,"""
                SELECT s.Id,s.Mode,(SELECT count(*) FROM AssessmentReviewModulesV1 m WHERE m.SessionId=s.Id AND m.Completed=1),r.State,COALESCE(r.UpdatedUtc,s.StartedUtc),COALESCE(r.Recoveries,0),COALESCE(r.Log,'')
                FROM AssessmentReviewSessionsV1 s LEFT JOIN AssessmentReviewRecoveryV1 r ON r.SessionId=s.Id WHERE s.Status='In progress';
                """))
            using(var reader=cmd.ExecuteReader())
                while(reader.Read())
                    open.Add((reader.GetString(0),reader.GetString(1),reader.GetInt32(2),reader.IsDBNull(3)?null:reader.GetString(3),reader.GetInt64(4),reader.GetInt32(5),reader.GetString(6)));
            long now=Now;
            foreach(var s in open)
            {
                bool inWindow=now-s.Updated<=ResumeWindowHours*3600L;
                bool resumable=s.Mode=="Full assessment"&&s.Recoveries<=MaxRecoveries&&(s.State=="Active"||(s.State is null&&s.Completed>0)||s.State=="Interrupted"||s.State=="Paused");
                if(resumable&&inWindow&&(s.State=="Interrupted"||s.State=="Paused"))continue;
                if(resumable&&inWindow)
                {
                    string log=AppendLog(s.Log,LogLine("Unexpected interruption detected: the application or computer stopped before the session was finished."));
                    using var up=ReviewCommand(connection,tx,"INSERT INTO AssessmentReviewRecoveryV1(SessionId,State,Reason,Recoveries,CheckpointCode,Checkpoint,Log,UpdatedUtc) VALUES($id,'Interrupted','Application or computer stopped unexpectedly.',$n,'','',$log,$now) "+
                        "ON CONFLICT(SessionId) DO UPDATE SET State='Interrupted',Reason='Application or computer stopped unexpectedly.',Log=$log,UpdatedUtc=$now;",
                        ("$id",s.Id),("$n",s.Recoveries),("$log",log),("$now",now));
                    up.ExecuteNonQuery();
                    continue;
                }
                string why=resumable&&!inWindow?"The 24 hour resume window passed.":"Application closed before the session was finalized.";
                using var close=ReviewCommand(connection,tx,"UPDATE AssessmentReviewSessionsV1 SET Status='Incomplete',Reason=$reason,EndedUtc=$now WHERE Id=$id AND Status='In progress';",
                    ("$reason",why),("$now",now),("$id",s.Id));
                close.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }
}
