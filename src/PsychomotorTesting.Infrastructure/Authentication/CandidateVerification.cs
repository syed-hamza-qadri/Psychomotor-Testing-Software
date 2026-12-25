using System.Security.Cryptography;

namespace PsychomotorTesting.Infrastructure.Authentication;

public static class CandidateVerification
{
    public static string Run()
    {
        var root=Path.Combine(Path.GetTempPath(),"ARSL-candidates-verification-"+Guid.NewGuid().ToString("N"));
        var adminPass=Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
        var operatorPass=Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
        try
        {
            using(var store=StagingAuthentication.OpenAt(root,TimeProvider.System))
            {
                store.CreateInitialAdministrator("TestAdmin",adminPass);
                var admin=store.SignIn("TestAdmin",adminPass,SignInMode.Administrator) ?? throw new InvalidOperationException("Admin login");
                store.CreateOperator(admin,"TestOperator",operatorPass);store.SignOut(admin);
            }
            // Simulate the previously shipped v4 schema in a TEMPORARY test store only.
            WithDatabase(root,db=>
            {
                using var command=db.CreateCommand();
                command.CommandText="DROP TABLE AssessmentReviewModulesV1; DROP TABLE AssessmentReviewSessionsV1; DROP TABLE WorkspaceMigrationHistory; DROP TABLE CandidateIdSequence; DROP TABLE CandidateConsentEvents; DROP TABLE CandidateProfiles; DROP TABLE OrganizationProfile; DROP TABLE ManufacturerProfile; PRAGMA user_version=0;";
                command.ExecuteNonQuery();
            });
            var input=new CandidateInput("","Fictional Candidate","Operations",DateTime.Today.AddYears(-18).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),"Not specified","General",true,"Test-only note","00000-0000000-0","03000000000");
            using(var store=StagingAuthentication.OpenAt(root,TimeProvider.System))
            {
                Require(Directory.GetFiles(root,"*.backup").Length==1,"Encrypted pre-upgrade copy");
                var op=store.SignIn("TestOperator",operatorPass,SignInMode.Operator) ?? throw new InvalidOperationException("Operator login after upgrade");
                Denied(()=>store.SaveCandidate(op,input with{Consent=false}),typeof(ArgumentException));
                Require(store.ListCandidates(op).Count==0,"No profile without consent");
                var stored=store.SaveCandidate(op,input);
                Require(stored.Department=="Operations","Legacy registration data retained");
                Require(stored.Id=="ARSL-000001"&&stored.Consent&&stored.Revision==1&&stored.Cnic=="0000000000000"&&stored.Mobile=="+923000000000","Candidate creation and normalization");
                input=input with{Id=stored.Id};
                Denied(()=>store.SaveCandidate(op,input with{Cnic="0000000000001",BirthDate=DateTime.Today.AddYears(-18).AddDays(1).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)}),typeof(ArgumentException));
                Denied(()=>store.SaveCandidate(op,input with{Cnic="123"}),typeof(ArgumentException));
                Denied(()=>store.SaveCandidate(op,input with{Cnic="0000-00000000-1"}),typeof(ArgumentException));
                Denied(()=>store.SaveCandidate(op,input with{Cnic="0000000000001",Mobile="123"}),typeof(ArgumentException));
                Require(store.GetManufacturer(op).Name=="Endura Logics","Manufacturer read");
                Denied(()=>store.GetDatabaseCapacity(op),typeof(UnauthorizedAccessException));
                Denied(()=>store.SaveManufacturer(op,new("Unauthorized","","")),typeof(UnauthorizedAccessException));
                Denied(()=>store.UpdateOperator(op,1,"Other",null),typeof(UnauthorizedAccessException));
                Denied(()=>store.RemoveOperator(op,1),typeof(UnauthorizedAccessException));
                Denied(()=>store.SaveCandidate(op,input),typeof(ArgumentException));
                Denied(()=>store.SaveCandidate(op,input with {Notes="Unauthorized edit"},stored.Revision),typeof(UnauthorizedAccessException));
                Denied(()=>store.SaveOrganization(op,new("Unauthorized name","","")),typeof(UnauthorizedAccessException));
                store.SignOut(op);
                Denied(()=>store.ListCandidates(op),typeof(UnauthorizedAccessException));
                var admin=store.SignIn("TestAdmin",adminPass,SignInMode.Administrator) ?? throw new InvalidOperationException("Admin login after upgrade");
                var changed=store.SaveCandidate(admin,input with{Consent=false,Notes="Updated fictional note",Department="",NormGroup="Heavy Equipment Operators"},stored.Revision);
                Require(changed.Revision==2&&!changed.Consent&&changed.Department=="Operations"&&changed.NormGroup=="Heavy Equipment Operators","Administrator edit preserves legacy department and accepts new norm group");
                Denied(()=>store.SaveCandidate(admin,input,stored.Revision),typeof(InvalidOperationException));
                store.SaveOrganization(admin,new("Allied Rental Services Limited","Fictional Centre","Fictional address","000","fictional@example.invalid","https://example.invalid"));
                Denied(()=>store.SaveManufacturer(admin,new("Unauthorized","Fictional support","Fictional address","https://example.invalid")),typeof(UnauthorizedAccessException));
                var operatorId=store.ListAccounts(admin).Single(a=>a.Role=="Operator").Id;
                var newPassword=Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
                Denied(()=>store.UpdateOperator(admin,operatorId,"RenamedOperator","1234567"),typeof(ArgumentException));
                store.UpdateOperator(admin,operatorId,"RenamedOperator",newPassword);
                store.SignOut(admin);
                Require(store.SignIn("TestOperator",operatorPass,SignInMode.Operator) is null,"Old username rejected");
                Require(store.SignIn("RenamedOperator",operatorPass,SignInMode.Operator) is null,"Old password rejected");
                var renamed=store.SignIn("RenamedOperator",newPassword,SignInMode.Operator)??throw new InvalidOperationException("New credentials rejected");
                store.SignOut(renamed);
                admin=store.SignIn("TestAdmin",adminPass,SignInMode.Administrator)??throw new InvalidOperationException("Admin re-login");
                store.RemoveOperator(admin,operatorId);
                Require(!store.ListAccounts(admin).Single(a=>a.Id==operatorId).Enabled,"Operator removed");
                store.SignOut(admin);
                Require(store.SignIn("RenamedOperator",newPassword,SignInMode.Operator) is null,"Removed login rejected");
            }
            using(var store=StagingAuthentication.OpenAt(root,TimeProvider.System))
            {
                var admin=store.SignIn("TestAdmin",adminPass,SignInMode.Administrator)??throw new InvalidOperationException("Reopen login");
                var candidate=store.ListCandidates(admin).Single();
                Require(candidate.Revision==2&&!candidate.Consent&&candidate.Notes=="Updated fictional note"&&candidate.Department=="Operations"&&candidate.NormGroup=="Heavy Equipment Operators","Candidate persistence");
                Require(store.GetOrganization(admin).Branch=="Fictional Centre","Organization persistence");
                Require(store.GetManufacturer(admin)==ManufacturerRecord.Default && store.GetManufacturer(admin).Phone=="+923023021237","Fixed manufacturer details and phone");
                Require(store.GetOrganization(admin).Email=="fictional@example.invalid","Company contact persistence");
                store.SignOut(admin);
            }
            WithDatabase(root,db=>{
                using var command=db.CreateCommand();
                command.CommandText="SELECT count(*) FROM CandidateConsentEvents ;";
                Require(Convert.ToInt64(command.ExecuteScalar())==2,"Consent history");
            });
            // Recreate the v5 shape in this temporary test database, preserving its rows.
            WithDatabase(root,db=>{
                using var cmd=db.CreateCommand();
                cmd.CommandText="DROP INDEX IX_CandidateProfiles_Cnic; ALTER TABLE CandidateProfiles DROP COLUMN Cnic; ALTER TABLE CandidateProfiles DROP COLUMN Mobile; DROP TABLE ManufacturerProfile; ALTER TABLE OrganizationProfile DROP COLUMN Phone; ALTER TABLE OrganizationProfile DROP COLUMN Email; ALTER TABLE OrganizationProfile DROP COLUMN Website; PRAGMA user_version=2;";
                cmd.ExecuteNonQuery();
            });
            using(var store=StagingAuthentication.OpenAt(root,TimeProvider.System))
            {
                Require(Directory.GetFiles(root,"*.backup").Length==2,"v5 encrypted pre-upgrade copy");
                var admin=store.SignIn("TestAdmin",adminPass,SignInMode.Administrator)??throw new InvalidOperationException("v5 upgrade login");
                var retained=store.ListCandidates(admin).Single();
                Require(retained.Id==input.Id && retained.Revision==2 && retained.Cnic=="" && retained.Mobile=="","v5 candidate preserved");
                Require(store.GetOrganization(admin).Branch=="Fictional Centre","v5 company preserved");
                store.SignOut(admin);
            }
            // Recreate the v6 table shape and verify the lightweight contact upgrade.
            WithDatabase(root,db=>{
                using var cmd=db.CreateCommand();
                cmd.CommandText="INSERT INTO ManufacturerProfile(Id,Name,Contact,Address,Website) VALUES(1,'Legacy vendor','Legacy contact','Legacy address','legacy'); ALTER TABLE OrganizationProfile DROP COLUMN Phone; ALTER TABLE OrganizationProfile DROP COLUMN Email; ALTER TABLE OrganizationProfile DROP COLUMN Website; ALTER TABLE ManufacturerProfile DROP COLUMN Website; PRAGMA user_version=3;";
                cmd.ExecuteNonQuery();
            });
            using(var store=StagingAuthentication.OpenAt(root,TimeProvider.System))
            {
                Require(Directory.GetFiles(root,"*.backup").Length==3,"v6 encrypted pre-upgrade copy");
                var admin=store.SignIn("TestAdmin",adminPass,SignInMode.Administrator)??throw new InvalidOperationException("v6 upgrade login");
                Require(store.GetOrganization(admin).Branch=="Fictional Centre" && store.GetOrganization(admin).Email==OrganizationRecord.Default.Email,"v6 company and default contacts");
                Require(store.GetManufacturer(admin)==ManufacturerRecord.Default,"Legacy manufacturer rows cannot override fixed info");
                Require(store.ListCandidates(admin).Single().Id==input.Id,"v6 candidate preserved");
                store.SignOut(admin);
            }
            using(var store=StagingAuthentication.OpenAt(root,TimeProvider.System))
            {
                var admin=store.SignIn("TestAdmin",adminPass,SignInMode.Administrator)??throw new InvalidOperationException("Final login");
                var added=store.SaveCandidate(admin,input with{Id="",Department="",NormGroup="Heavy Equipment Operators",Cnic="0000000000001"});
                Require(added.Id=="ARSL-000002"&&added.Department=="Not specified"&&added.NormGroup=="Heavy Equipment Operators","Department-free registration");
                var capacity=store.GetDatabaseCapacity(admin);
                Require(capacity.CandidateCount==2&&capacity.FileBytes>0&&capacity.PageSize>0&&capacity.MaximumPages>=capacity.PageCount,"Admin database capacity inspection");
                Denied(()=>store.SaveCandidate(admin,input with{Id="",Department="",NormGroup="Invalid",Cnic="0000000000002"}),typeof(ArgumentException));
                store.SignOut(admin);
            }
            return "PASS — v4, v5 and v6 database upgrades with encrypted pre-upgrade copies\nPASS — consent required for registration, sequential IDs and duplicate-CNIC rejection\nPASS — department-free registration, preserved legacy values and Heavy Equipment Operators norm group\nPASS — 18+ age boundary and identity-format validation\nPASS — operator denied candidate, account and company changes\nPASS — manufacturer details immutable for both roles\nPASS — administrator edits and stale revision rejected\nPASS — consent history persisted\nPASS — operator rename/reset/delete and old credentials rejected\nPASS — candidate, company and manufacturer records reopened\nPASS — signed-out access rejected\n\nTemporary fictional database only; no production records used.";
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    private static void WithDatabase(string root,Action<Microsoft.Data.Sqlite.SqliteConnection> action)
    {
        var key=WindowsKeyProtection.Unprotect(File.ReadAllBytes(Path.Combine(root,"database-key.dpapi")));
        try{using var db=AuthDatabase.Open(Path.Combine(root,"accounts.db"),Convert.ToHexString(key),false);action(db);}
        finally{CryptographicOperations.ZeroMemory(key);}
    }
    private static void Require(bool result,string check)
    {if(!result)throw new InvalidOperationException("Candidate verification failed: "+check);}
    private static void Denied(Action action,Type expected)
    {
        try{action();}
        catch(Exception e)when(e.GetType()==expected){return;}
        throw new InvalidOperationException("Expected denial was not enforced.");
    }
}
