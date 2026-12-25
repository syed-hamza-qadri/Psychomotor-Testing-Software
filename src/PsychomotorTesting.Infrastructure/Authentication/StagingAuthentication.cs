using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace PsychomotorTesting.Infrastructure.Authentication;

public enum SignInMode { Operator, Administrator }

// Token must be present in the service's server-side (in-process) session dictionary.
// Username and role are display data only; privileged operations recheck the database.
public sealed class AuthSession
{
    internal AuthSession(Guid token, string username, SignInMode mode)
    { Token = token; Username = username; Mode = mode; }
    internal Guid Token { get; }
    public string Username { get; }
    public SignInMode Mode { get; }
}

public sealed record AccountSummary(string Username, string Role, bool Enabled, long Id=0)
{ public string Status => Enabled?"Active":"Removed"; }

// Isolated, durable authentication and fictional candidate staging. No real candidate information.
// Guarded by a single-process file lease and an explicit keyed SQLite connection.
public sealed partial class StagingAuthentication : IDisposable
{
    private readonly object _gate = new();
    private readonly string _file;
    private byte[] _key;
    private readonly FileStream _lease;
    private readonly Dictionary<Guid, (long AccountId, long Started)> _sessions = new();
    private bool _disposed;
    private const int MaxFailures = 5;
    private const long LockSeconds = 300;
    private readonly TimeProvider _clock;

    private StagingAuthentication(string file, byte[] key, FileStream lease, TimeProvider clock)
    { _file = file; _key = key; _lease = lease; _clock = clock; }

    public static StagingAuthentication Open()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local)) throw new InvalidOperationException("Local application data is unavailable.");
        var root = Path.Combine(local,
            "EnduraLogics", "ARSL-Psychomotor", "AuthStaging-v1");
        return OpenAt(root, TimeProvider.System);
    }

    internal static StagingAuthentication OpenAt(string root, TimeProvider clock)
    {
        Directory.CreateDirectory(root);
        var lease = new FileStream(Path.Combine(root, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        byte[]? key = null;
        try
        {
            var file = Path.Combine(root, "accounts.db");
            var envelope = Path.Combine(root, "database-key.dpapi");
            bool exists = File.Exists(file);
            if (exists != File.Exists(envelope))
                throw new InvalidOperationException("Database and key envelope must both exist. Automatic recreation is blocked.");
            if (!exists)
            {
                if (new[]{"-wal","-shm","-journal"}.Any(suffix => File.Exists(file+suffix)))
                    throw new InvalidOperationException("Orphaned database sidecar detected.");
                key = RandomNumberGenerator.GetBytes(32);
                var protectedKey = WindowsKeyProtection.Protect(key);
                using var output = new FileStream(envelope, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                output.Write(protectedKey);
                output.Flush(flushToDisk: true);
            }
            else
            {
                if (new FileInfo(envelope).Length is < 1 or > 16384) throw new InvalidOperationException("Invalid key envelope.");
                key = WindowsKeyProtection.Unprotect(File.ReadAllBytes(envelope));
            }
            if (key.Length != 32) throw new InvalidOperationException("Invalid database key.");
            StagingSchema.Initialize(file, Convert.ToHexString(key), exists);
            var store=new StagingAuthentication(file, key, lease, clock);
            store.InitializeWorkspaceIndexes();
            store.RecoverUnfinishedReviews();
            return store;
        }
        catch
        {
            if (key is not null) CryptographicOperations.ZeroMemory(key);
            lease.Dispose();
            throw;
        }
    }

    private long Now => _clock.GetUtcNow().ToUnixTimeSeconds();
    private void CheckOpen() { ObjectDisposedException.ThrowIf(_disposed, this); }
    private string KeyText() { CheckOpen(); return Convert.ToHexString(_key); }
    private static bool ValidUsername(string name) => name.Length is >= 3 and <= 64 &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');
    private static string Normalize(string name) => name.ToUpperInvariant();
    private static string Role(SignInMode mode) => mode switch
    { SignInMode.Administrator => "Administrator", SignInMode.Operator => "Operator", _ => throw new ArgumentOutOfRangeException(nameof(mode)) };
    private void Audit(AuthDatabase db, long? id, string action) => db.Audit.Add(new AuthAuditEntry
        { AccountId = id, Event = action, OccurredUtc = Now });

    public bool RequiresAdministratorSetup()
    {
        lock (_gate)
        {
            using var connection = AuthDatabase.Open(_file, KeyText(), false);
            using var db = AuthDatabase.FromConnection(connection);
            return !db.Accounts.Any();
        }
    }

    private static UserAccount NewAccount(string username, string password, SignInMode mode, long now)
    {
        username = username.Trim();
        if (!ValidUsername(username)) throw new ArgumentException("Username must contain 3–64 letters, digits, dots, underscores or hyphens.");
        return new UserAccount { Username = username, NormalizedUsername = Normalize(username), Role = Role(mode),
            PasswordRecord = PasswordRecords.Create(password), Enabled = true, CreatedUtc = now };
    }

    public void CreateInitialAdministrator(string username, string password)
    {
        lock (_gate)
        {
            using var connection = AuthDatabase.Open(_file, KeyText(), false);
            using var db = AuthDatabase.FromConnection(connection);
            using var tx = db.Database.BeginTransaction();
            if (db.Accounts.Any()) throw new InvalidOperationException("Initial setup is not available.");
            var account = NewAccount(username, password, SignInMode.Administrator, Now);
            db.Accounts.Add(account); db.SaveChanges();
            Audit(db, account.Id, "InitialAdministratorCreated"); db.SaveChanges(); tx.Commit();
        }
    }

    // Null is the same result for unknown accounts, wrong passwords, role mismatch,
    // disabled accounts and lockouts. UI must not reveal which case applied.
    public AuthSession? SignIn(string username, string password, SignInMode mode)
    {
        username=username.Trim();
        var normalized=Normalize(username);
        var required=Role(mode);
        long? verifiedId;string? verifiedRecord;
        lock(_gate)
        {
            using var c=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(c);
            var snapshot=ValidUsername(username)?db.Accounts.AsNoTracking().SingleOrDefault(x=>x.NormalizedUsername==normalized):null;
            verifiedId=snapshot?.Id;verifiedRecord=snapshot?.PasswordRecord;
        }
        // Expensive password verification outside database transaction and global lock.
        bool passwordMatches;
        if(verifiedRecord is null){PasswordRecords.DummyVerify(password);passwordMatches=false;}
        else passwordMatches=PasswordRecords.Verify(password,verifiedRecord);
        lock (_gate)
        {
            using var connection = AuthDatabase.Open(_file, KeyText(), false);
            using var db = AuthDatabase.FromConnection(connection);
            using var tx = db.Database.BeginTransaction();
            var account=ValidUsername(username)?db.Accounts.SingleOrDefault(x=>x.NormalizedUsername==normalized):null;
            // A concurrently changed password/account never inherits the previous verification.
            if(account?.Id!=verifiedId||account?.PasswordRecord!=verifiedRecord)passwordMatches=false;
            var now=Now;
            bool locked = account?.LockedUntilUtc is long until && until > now;
            bool allowed = account is not null && account.Enabled && !locked && passwordMatches && account.Role == required;
            if (!allowed)
            {
                if (account is not null && account.Enabled && !locked)
                {
                    if (account.FailureWindowUtc is null || now - account.FailureWindowUtc.Value >= LockSeconds ||
                        account.LockedUntilUtc is not null)
                    { account.FailedAttempts = 0; account.FailureWindowUtc = now; account.LockedUntilUtc = null; }
                    account.FailedAttempts++;
                    if (account.FailedAttempts >= MaxFailures) account.LockedUntilUtc = now + LockSeconds;
                }
                Audit(db, account?.Id, "SignInDenied"); db.SaveChanges(); tx.Commit();
                return null;
            }
            account!.FailedAttempts = 0; account.FailureWindowUtc = null; account.LockedUntilUtc = null;
            Audit(db, account.Id, "SignInSucceeded"); db.SaveChanges(); tx.Commit();
            _sessions.Clear(); _reviewLeases.Clear(); // one signed-in account per application instance
            var token = Guid.NewGuid();
            _sessions[token] = (account.Id, _clock.GetTimestamp());
            return new AuthSession(token, account.Username, mode);
        }
    }

    private UserAccount RequireSession(AuthDatabase db, AuthSession session, bool adminOnly)
    {
        if (!_sessions.TryGetValue(session.Token, out var stored))
        { _sessions.Remove(session.Token); throw new UnauthorizedAccessException("Sign in again."); }
        var account = db.Accounts.SingleOrDefault(x => x.Id == stored.AccountId);
        if (account is null || !account.Enabled || account.Role != Role(session.Mode) ||
            (adminOnly && account.Role != Role(SignInMode.Administrator)))
            throw new UnauthorizedAccessException("Access denied.");
        return account;
    }

    public bool IsSessionValid(AuthSession session)
    {
        lock (_gate)
        {
            using var connection = AuthDatabase.Open(_file, KeyText(), false);
            using var db = AuthDatabase.FromConnection(connection);
            try { _ = RequireSession(db, session, false); return true; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    public IReadOnlyList<AccountSummary> ListAccounts(AuthSession session)
    {
        lock (_gate)
        {
            using var connection = AuthDatabase.Open(_file, KeyText(), false);
            using var db = AuthDatabase.FromConnection(connection);
            _ = RequireSession(db, session, true);
            return db.Accounts.AsNoTracking().OrderBy(a => a.Username)
                .Select(a => new AccountSummary(a.Username, a.Role, a.Enabled, a.Id)).ToArray();
        }
    }

    public void CreateOperator(AuthSession session, string username, string password)
    {
        lock (_gate)
        {
            using var connection = AuthDatabase.Open(_file, KeyText(), false);
            using var db = AuthDatabase.FromConnection(connection);
            using var tx = db.Database.BeginTransaction();
            var admin = RequireSession(db, session, true);
            var account = NewAccount(username, password, SignInMode.Operator, Now);
            if (db.Accounts.Any(x => x.NormalizedUsername == account.NormalizedUsername))
                throw new ArgumentException("Username already exists.");
            db.Accounts.Add(account); db.SaveChanges();
            Audit(db, admin.Id, "OperatorAccountCreated"); db.SaveChanges(); tx.Commit();
        }
    }

    public void SignOut(AuthSession session)
    {
        lock (_gate)
        {
            if (!_sessions.Remove(session.Token, out var stored)) return;
            foreach(var token in _reviewLeases.Where(x=>x.Value.SessionToken==session.Token).Select(x=>x.Key).ToArray())_reviewLeases.Remove(token);
            using var connection = AuthDatabase.Open(_file, KeyText(), false);
            using var db = AuthDatabase.FromConnection(connection);
            Audit(db, stored.AccountId, "SignedOut"); db.SaveChanges();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _sessions.Clear(); _reviewLeases.Clear(); _disposed = true;
            CryptographicOperations.ZeroMemory(_key);
            _key = [];
            _lease.Dispose();
        }
    }
}
