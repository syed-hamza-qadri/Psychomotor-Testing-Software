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
                Reject(()=>store.CreateHardwareReviewBackup(auth,backup));
                using(var zip=System.IO.Compression.ZipFile.OpenRead(backup))
                    Check(zip.Entries.Count==2&&zip.GetEntry("accounts.db")!=null&&zip.GetEntry("database-key.dpapi")!=null,"Backup entries");
                store.AuthorizeReviewExport(auth,reviewId);
                store.SignOut(auth);
                Reject(()=>store.AuthorizeReviewExport(auth,reviewId));
                Reject(()=>store.ListAssessmentReviews(auth));
            }
            return "PASS — fixed module sequence, duplicate / premature completion rejected, manual sign-out policy retained, scoped review grant, sign-out revocation, encrypted database reopen, incomplete practice and interrupted review recovered, encrypted backup verified, report export access checked.\nTemporary fictional records only.";
        }
        finally{try{Directory.Delete(root,true);}catch{}}
    }
}
