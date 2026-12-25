using System.Security.Cryptography;

namespace PsychomotorTesting.Infrastructure.Authentication;

// Self-test isolated from durable staging and release databases.
public static class AuthenticationVerification
{
    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        private long _ticks;
        public override DateTimeOffset GetUtcNow() => _now;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void AdvanceMinutes(int minutes) { _now = _now.AddMinutes(minutes); _ticks += TimeSpan.FromMinutes(minutes).Ticks; }
    }

    public static string Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "ARSL-auth-verification-" + Guid.NewGuid().ToString("N"));
        var clock = new TestClock();
        var pass = Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
        var wrong = Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
        try
        {
            var first = PasswordRecords.Create(pass);
            var other = PasswordRecords.Create(pass);
            Require(first != other && PasswordRecords.Verify(pass,first) && !PasswordRecords.Verify(wrong,first),
                "Password hashing");
            using (var store = StagingAuthentication.OpenAt(root,clock))
            {
                Require(store.RequiresAdministratorSetup(),"Initial setup available");
                store.CreateInitialAdministrator("TestAdmin",pass);
                Require(!store.RequiresAdministratorSetup(),"Setup closes after first admin");
                Denied(() => store.CreateInitialAdministrator("TestSecondAdmin",pass),typeof(InvalidOperationException));
                var admin = store.SignIn("testadmin",pass,SignInMode.Administrator)
                    ?? throw new InvalidOperationException("Administrator authentication failed.");
                store.CreateOperator(admin,"TestOperator",pass);
                Denied(() => store.CreateOperator(admin,"testoperator",pass),typeof(ArgumentException));
                Require(store.ListAccounts(admin).Count == 2,"Account creation and unique usernames");
                store.SignOut(admin);
                Denied(() => store.ListAccounts(admin),typeof(UnauthorizedAccessException));
                Require(store.SignIn("TestOperator",pass,SignInMode.Administrator) is null,"Operator denied administrator mode");
                var op = store.SignIn("testoperator",pass,SignInMode.Operator)
                    ?? throw new InvalidOperationException("Operator login failed.");
                Denied(() => store.CreateOperator(op,"UnauthorizedCreation",pass),typeof(UnauthorizedAccessException));
                Denied(() => store.ListAccounts(op),typeof(UnauthorizedAccessException));
                clock.AdvanceMinutes(24*60);
                Require(store.IsSessionValid(op),"Session stays valid until sign out");
                store.SignOut(op);
                Require(!store.IsSessionValid(op),"Manual sign out revokes session");
                for (int i=0;i<5;i++) Require(store.SignIn("TestAdmin",wrong,SignInMode.Administrator) is null,"Wrong password");
            }
            using (var store = StagingAuthentication.OpenAt(root,clock))
            {
                Require(store.SignIn("TestAdmin",pass,SignInMode.Administrator) is null,"Persistent lockout");
                clock.AdvanceMinutes(6);
                var admin = store.SignIn("TestAdmin",pass,SignInMode.Administrator)
                    ?? throw new InvalidOperationException("Lockout did not expire.");
                Require(store.ListAccounts(admin).Count==2,"Reopen encrypted accounts");
                store.SignOut(admin);
            }
            Require(File.ReadAllBytes(Path.Combine(root,"accounts.db")).AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes("TestAdmin"))<0,
                "No plaintext test username");
            // Missing key must fail closed; no replacement or DB reset.
            File.Move(Path.Combine(root,"database-key.dpapi"),Path.Combine(root,"envelope-test-copy"));
            Denied(() => { using var reopened = StagingAuthentication.OpenAt(root,clock); },typeof(InvalidOperationException));
            return "PASS — unique salted password hashes and wrong-password rejection\nPASS — one-time administrator setup and unique accounts\nPASS — operator denied administrator login and privileged operations\nPASS — persistent session until logout\nPASS — persisted failed-login lockout and recovery\nPASS — DPAPI key and encrypted accounts reopen\nPASS — missing key fails closed\n\nTemporary test database only. No real candidate information was used.";
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
    }

    private static void Require(bool condition,string check)
    { if(!condition) throw new InvalidOperationException("Authentication verification failed: "+check); }
    private static void Denied(Action action,Type expected)
    {
        try { action(); }
        catch(Exception e) when(e.GetType()==expected) { return; }
        throw new InvalidOperationException("Expected operation denial did not occur.");
    }
}
