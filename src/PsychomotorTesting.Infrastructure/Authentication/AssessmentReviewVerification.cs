using System.Security.Cryptography;
namespace PsychomotorTesting.Infrastructure.Authentication;

public static class AssessmentReviewVerification
{
    private sealed class Clock:TimeProvider
    {
        private DateTimeOffset now=DateTimeOffset.UtcNow;private long ticks;
        public override DateTimeOffset GetUtcNow()=>now;
        public override long GetTimestamp()=>ticks;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public void Advance(int min){now=now.AddMinutes(min);ticks+=TimeSpan.FromMinutes(min).Ticks;}
    }
    private static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException("Assessment review verification failed: "+message);}
    private static void Reject(Action action)
    {
        try{action();}
        catch(UnauthorizedAccessException){return;}
        catch(InvalidOperationException){return;}
        catch(ArgumentException){return;}
        throw new InvalidOperationException("Assessment review verification failed: rejected action succeeded");
    }
    private static string[] order()=>new[]{"DT","SIGNAL","2HAND","ZBA","COG"};
    public static string Run()
    {
        var root=Path.Combine(Path.GetTempPath(),"ARSL-review-verification-"+Guid.NewGuid().ToString("N"));
        string secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var clock=new Clock();
        try
        {
            string candidateId,reviewId;
            using(var store=StagingAuthentication.OpenAt(root,clock))
            {
                store.CreateInitialAdministrator("ReviewAdmin",secret);
                var auth=store.SignIn("ReviewAdmin",secret,SignInMode.Administrator)!;
                var candidate=store.SaveCandidate(auth,new("","Fictional Review","Operations",
                    DateTime.Today.AddYears(-25).ToString("yyyy-MM-dd"),"Not specified","General",true,"Verification only","0000000000000","03000000000"));
                candidateId=candidate.Id;
                var order=new[]{"DT","SIGNAL","2HAND","ZBA","COG"};
                Reject(()=>store.BeginAssessmentReview(auth,candidateId,true,new[]{"COG"}));
                var grant=store.BeginAssessmentReview(auth,candidateId,true,order);reviewId=grant.Id;
                Reject(()=>store.AppendAssessmentModule(grant,"COG",true,"Out of order","{}"));
                store.AppendAssessmentModule(grant,"DT",true,"Fictional result","{}");
                Reject(()=>store.AppendAssessmentModule(grant,"DT",true,"Duplicate result","{}"));
                Reject(()=>store.FinishAssessmentReview(grant,true,""));
                clock.Advance(240);
                // Active session and assessment retain authorization after elapsed time.
                store.AppendAssessmentModule(grant,"SIGNAL",true,"Fictional result","{}");
                store.AppendAssessmentModule(grant,"2HAND",true,"Fictional result","{}");
                store.AppendAssessmentModule(grant,"ZBA",true,"Fictional result","{}");
                store.AppendAssessmentModule(grant,"COG",true,"Fictional result","{}");
                store.FinishAssessmentReview(grant,true,"");
                Reject(()=>store.AppendAssessmentModule(grant,"COG",true,"Closed","{}"));
                Check(store.IsSessionValid(auth),"Sign-in remains active");
                var another=store.SignIn("ReviewAdmin",secret,SignInMode.Administrator)!;
                var practice=store.BeginAssessmentReview(another,candidateId,false,new[]{"ZBA"});
                store.AppendAssessmentModule(practice,"ZBA",false,"Incomplete practice","{}");
                store.FinishAssessmentReview(practice,false,"Operator ended verification");
                Reject(()=>store.AppendAssessmentModule(practice,"ZBA",true,"Closed","{}"));
                var revoked=store.BeginAssessmentReview(another,candidateId,false,new[]{"COG"});
                store.SignOut(another);
                Reject(()=>store.AppendAssessmentModule(revoked,"COG",true,"Revoked","{}"));
            }
            using(var store=StagingAuthentication.OpenAt(root,clock))
            {
                var auth=store.SignIn("ReviewAdmin",secret,SignInMode.Administrator)!;
                var reviews=store.ListAssessmentReviews(auth);
                Check(reviews.Count==3&&reviews.Count(r=>r.Status=="Completed")==1&&reviews.Count(r=>r.Status=="Incomplete")==2&&reviews.Any(r=>r.Reason.Contains("before the session was finalized")),"Persistent review states");
                Check(store.GetAssessmentModules(auth,reviewId).Select(r=>r.Code).SequenceEqual(new[]{"DT","SIGNAL","2HAND","ZBA","COG"}),"Persisted sequence");
                Check(reviews.All(x=>x.CandidateId==candidateId),"Candidate association");
                var backup=Path.Combine(root,"VerifiedBackup.zip");
                store.CreateHardwareReviewBackup(auth,backup);
                Check(File.Exists(backup),"Backup created");
                Check(store.LastBackupUtc(auth) is not null,"Backup date recorded");
                Reject(()=>store.CreateHardwareReviewBackup(auth,backup));
                using(var zip=System.IO.Compression.ZipFile.OpenRead(backup))
                    Check(zip.Entries.Count==2&&zip.GetEntry("accounts.db")!=null&&zip.GetEntry("database-key.dpapi")!=null,"Backup entries");
                store.AuthorizeReviewExport(auth,reviewId);
                store.SignOut(auth);
                Reject(()=>store.AuthorizeReviewExport(auth,reviewId));
                Reject(()=>store.ListAssessmentReviews(auth));
            }
            // Checkpoint, pause, resume after an unexpected stop, resume limits and the resume window.
            string pausedId;
            using(var store=StagingAuthentication.OpenAt(root,clock))
            {
                var auth=store.SignIn("ReviewAdmin",secret,SignInMode.Administrator)!;
                var order=new[]{"DT","SIGNAL","2HAND","ZBA","COG"};
                var grant=store.BeginAssessmentReview(auth,candidateId,true,order);pausedId=grant.Id;
                store.AppendAssessmentModule(grant,"DT",true,"Fictional result","{}");
                store.SaveAssessmentCheckpoint(grant,"SIGNAL","{\"index\":12}");
                Reject(()=>store.SaveAssessmentCheckpoint(grant,"SIGNAL","[]"));
                Reject(()=>store.SaveAssessmentCheckpoint(grant,"OTHER","{}"));
                store.PauseAssessmentReview(grant,"Candidate unwell");
                Reject(()=>store.SaveAssessmentCheckpoint(grant,"SIGNAL","{}"));
                var listed=store.ListInterruptedReviews(auth);
                Check(listed.Count==1&&listed[0].State=="Paused"&&listed[0].CanResume&&listed[0].CompletedModules==1,"Paused session is listed");
                var resumed=store.ResumeAssessmentReview(auth,pausedId);
                Check(resumed.CompletedCodes.SequenceEqual(new[]{"DT"})&&resumed.CheckpointCode=="SIGNAL"&&resumed.CheckpointJson.Contains("12"),"Resume returns completed modules and checkpoint");
                Reject(()=>store.ResumeAssessmentReview(auth,pausedId));
                store.SaveAssessmentCheckpoint(resumed.Grant,"SIGNAL","{\"index\":40}");
            }
            using(var store=StagingAuthentication.OpenAt(root,clock))
            {
                // The previous store ended without finishing the session, as after a power cut.
                var auth=store.SignIn("ReviewAdmin",secret,SignInMode.Administrator)!;
                var listed=store.ListInterruptedReviews(auth);
                Check(listed.Count==1&&listed[0].State=="Interrupted"&&listed[0].CanResume&&listed[0].Recoveries==1&&listed[0].Id==pausedId,"An unexpected stop keeps the session as interrupted");
                var resumed=store.ResumeAssessmentReview(auth,pausedId);
                Check(resumed.CheckpointJson.Contains("40"),"Latest checkpoint is kept");
                store.AppendAssessmentModule(resumed.Grant,"SIGNAL",true,"Fictional result","{}");
                Reject(()=>store.ResumeAssessmentReview(auth,pausedId));
                foreach(var code in new[]{"2HAND","ZBA","COG"})store.AppendAssessmentModule(resumed.Grant,code,true,"Fictional result","{}");
                store.FinishAssessmentReview(resumed.Grant,true,"");
                var finished=store.ListAssessmentReviews(auth).Single(r=>r.Id==pausedId);
                Check(finished.Status=="Completed"&&finished.Reason.Contains("Paused: Candidate unwell")&&finished.Reason.Contains("Unexpected interruption"),"The report keeps the interruption history");
                Check(store.ListInterruptedReviews(auth).Count==0,"A finished session is not listed");
                // Resume limit.
                var limit=store.BeginAssessmentReview(auth,candidateId,true,order());
                string limitId=limit.Id;
                store.SaveAssessmentCheckpoint(limit,"DT","{\"index\":1}");
                store.PauseAssessmentReview(limit,"Console fault");
                var again=store.ResumeAssessmentReview(auth,limitId);store.PauseAssessmentReview(again.Grant,"Candidate requested a break");
                again=store.ResumeAssessmentReview(auth,limitId);store.PauseAssessmentReview(again.Grant,"Console fault");
                var entry=store.ListInterruptedReviews(auth).Single();
                Check(!entry.CanResume&&entry.Recoveries==2,"A session cannot be resumed more than twice");
                Reject(()=>store.ResumeAssessmentReview(auth,limitId));
                store.CloseInterruptedReview(auth,limitId,"Operator decided not to resume");
                Check(store.ListInterruptedReviews(auth).Count==0&&store.ListAssessmentReviews(auth).Single(r=>r.Id==limitId).Status=="Incomplete","A closed session is incomplete");
                // Resume window.
                var late=store.BeginAssessmentReview(auth,candidateId,true,order());
                store.PauseAssessmentReview(late,"Candidate unwell");
                clock.Advance(25*60);
            }
            using(var store=StagingAuthentication.OpenAt(root,clock))
            {
                var auth=store.SignIn("ReviewAdmin",secret,SignInMode.Administrator)!;
                Check(store.ListInterruptedReviews(auth).Count==0&&store.ListAssessmentReviews(auth).Any(r=>r.Reason.Contains("24 hour resume window")),"A session is closed after the resume window");
                store.SignOut(auth);
            }
            return "PASS — fixed module sequence, duplicate / premature completion rejected, manual sign-out policy retained, scoped review grant, sign-out revocation, encrypted database reopen, incomplete practice and interrupted review recovered, encrypted backup verified, report export access checked.\nTemporary fictional records only.";
        }
        finally{try{Directory.Delete(root,true);}catch{}}
    }
}
