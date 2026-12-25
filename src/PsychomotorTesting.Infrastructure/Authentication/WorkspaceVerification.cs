using System.Security.Cryptography;
namespace PsychomotorTesting.Infrastructure.Authentication;
public static class WorkspaceVerification
{
    public static string Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"ARSL-workspace-verify-"+Guid.NewGuid().ToString("N"));
        string origin=Path.Combine(root,"original"),restored=Path.Combine(root,"restored"),archive=Path.Combine(root,"portable.zip");
        var pass=Convert.ToHexString(RandomNumberGenerator.GetBytes(20));var recovery=StagingAuthentication.NewRecoveryKey();
        try
        {
            using(var store=StagingAuthentication.OpenAt(origin,TimeProvider.System))
            {
                store.CreateInitialAdministrator("VerifyAdmin",pass);
                var a=store.SignIn("VerifyAdmin",pass,SignInMode.Administrator)??throw new InvalidOperationException("Login failed.");
                // Bulk fixture only in a temporary database, not a production registration path.
                var key=WindowsKeyProtection.Unprotect(File.ReadAllBytes(Path.Combine(origin,"database-key.dpapi")));
                try
                {
                    using var c=AuthDatabase.Open(Path.Combine(origin,"accounts.db"),Convert.ToHexString(key),false);
                    using var tx=c.BeginTransaction();using var cmd=c.CreateCommand();cmd.Transaction=tx;
                    cmd.CommandText="""
                    WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i<10000)
                    INSERT INTO CandidateProfiles(Id,Name,Department,BirthDate,Gender,NormGroup,Notes,Consent,RegisteredUtc,ModifiedUtc,CreatedById,ModifiedById,Revision,Cnic,Mobile)
                    SELECT printf('VERIFY-%05d',i),printf('Fictional %05d',i),'Not specified','1990-01-01','Not specified','General','',1,1,1,(SELECT min(Id) FROM UserAccounts),(SELECT min(Id) FROM UserAccounts),1,printf('%013d',i),'+923000000000' FROM n;
                    """;
                    cmd.ExecuteNonQuery();tx.Commit();
                }finally{CryptographicOperations.ZeroMemory(key);}
                var first=store.SearchCandidates(a,"",null,0);var last=store.SearchCandidates(a,"",null,199);
                if(first.Total!=10000||first.Rows.Count!=50||last.Rows.Count!=50||first.Rows[0].Id==last.Rows[0].Id)throw new InvalidOperationException("Paging failed.");
                var search=store.SearchCandidates(a,"VERIFY-10000",null,0);
                if(search.Total!=1||search.Rows[0].Id!="VERIFY-10000")throw new InvalidOperationException("Search failed.");
                store.CreatePortableBackup(a,archive,recovery);store.SignOut(a);
            }
            bool rejected=false;
            try{StagingAuthentication.RestorePortableAt(restored,archive,StagingAuthentication.NewRecoveryKey());}catch(CryptographicException){rejected=true;}
            if(!rejected)throw new InvalidOperationException("Wrong recovery key accepted.");
            StagingAuthentication.RestorePortableAt(restored,archive,recovery);
            using(var store=StagingAuthentication.OpenAt(restored,TimeProvider.System))
            {
                var a=store.SignIn("VerifyAdmin",pass,SignInMode.Administrator)??throw new InvalidOperationException("Restored login failed.");
                if(store.SearchCandidates(a,"",null,0).Total!=10000)throw new InvalidOperationException("Restored data incorrect.");
                store.SignOut(a);
            }
            rejected=false;try{StagingAuthentication.RestorePortableAt(restored,archive,recovery);}catch(InvalidOperationException){rejected=true;}
            if(!rejected)throw new InvalidOperationException("Restore overwrote existing profile.");
            return "PASS — 10,000 synthetic candidate records, 50-row paging, database search, portable backup, wrong-key rejection, restored login and data, existing-profile overwrite rejected.";
        }
        finally{try{Directory.Delete(root,true);}catch{}}
    }
}
