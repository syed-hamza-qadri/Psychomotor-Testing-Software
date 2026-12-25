using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PsychomotorTesting.Infrastructure.Storage;

namespace PsychomotorTesting.Infrastructure.Authentication;

internal sealed class UserAccount
{
    public long Id { get; set; }
    public string Username { get; set; } = "";
    public string NormalizedUsername { get; set; } = "";
    public string Role { get; set; } = "";
    public string PasswordRecord { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public int FailedAttempts { get; set; }
    public long? FailureWindowUtc { get; set; }
    public long? LockedUntilUtc { get; set; }
    public long CreatedUtc { get; set; }
}

internal sealed class AuthAuditEntry
{
    public long Id { get; set; }
    public long? AccountId { get; set; }
    public string Event { get; set; } = "";
    public long OccurredUtc { get; set; }
}

internal sealed class AuthDatabase(DbContextOptions<AuthDatabase> options) : DbContext(options)
{
    internal DbSet<UserAccount> Accounts => Set<UserAccount>();
    internal DbSet<AuthAuditEntry> Audit => Set<AuthAuditEntry>();
    internal DbSet<CandidateEntity> Candidates => Set<CandidateEntity>();
    internal DbSet<ConsentEvent> ConsentEvents => Set<ConsentEvent>();
    internal DbSet<OrganizationEntity> Organizations => Set<OrganizationEntity>();
    internal DbSet<ManufacturerEntity> Manufacturers => Set<ManufacturerEntity>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var accounts = model.Entity<UserAccount>();
        accounts.ToTable("UserAccounts", t => t.HasCheckConstraint("CK_UserAccounts_Role", "Role IN ('Administrator','Operator')"));
        accounts.HasKey(x => x.Id);
        accounts.HasIndex(x => x.NormalizedUsername).IsUnique();
        accounts.Property(x => x.Username).IsRequired().HasMaxLength(64);
        accounts.Property(x => x.NormalizedUsername).IsRequired().HasMaxLength(64);
        accounts.Property(x => x.Role).IsRequired().HasMaxLength(20);
        accounts.Property(x => x.PasswordRecord).IsRequired().HasMaxLength(200);
        var audit = model.Entity<AuthAuditEntry>();
        audit.ToTable("AuthenticationAudit");
        audit.HasKey(x => x.Id);
        audit.Property(x => x.Event).IsRequired().HasMaxLength(64);
        audit.HasIndex(x => x.OccurredUtc);
        audit.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        var candidate = model.Entity<CandidateEntity>();
        candidate.ToTable("CandidateProfiles");
        candidate.HasKey(x => x.Id);
        candidate.HasIndex(x=>x.Cnic).IsUnique().HasFilter("Cnic <> ''");
        candidate.Property(x => x.Id).HasMaxLength(64);
        candidate.Property(x => x.Revision).IsConcurrencyToken();
        candidate.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        candidate.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ModifiedById).OnDelete(DeleteBehavior.Restrict);
        var consent = model.Entity<ConsentEvent>();
        consent.ToTable("CandidateConsentEvents");
        consent.HasKey(x => x.Id);
        consent.HasOne<CandidateEntity>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Restrict);
        consent.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        var organization = model.Entity<OrganizationEntity>();
        organization.ToTable("OrganizationProfile");
        organization.HasKey(x => x.Id);
        model.Entity<ManufacturerEntity>().ToTable("ManufacturerProfile").HasKey(x=>x.Id);
    }

    // Only an explicitly keyed connection; never fall back to ordinary SQLite.
    internal static SqliteConnection Open(string path, string password, bool create)
    {
        if (string.IsNullOrEmpty(password)) throw new InvalidOperationException("Database key is required.");
        SqlCipherProvider.Initialize();
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Password = password, Pooling = false, DefaultTimeout = 5,
            Mode = create ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite,
            ForeignKeys = true
        }.ToString());
        try
        {
            connection.Open();
            using var verify = connection.CreateCommand();
            verify.CommandText = "PRAGMA cipher_version;";
            if (verify.ExecuteScalar() is not string v || !v.StartsWith("4.", StringComparison.Ordinal))
                throw new InvalidOperationException("SQLCipher provider not verified.");
            verify.CommandText = "SELECT count(*) FROM sqlite_master;";
            _ = verify.ExecuteScalar();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    internal static AuthDatabase FromConnection(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<AuthDatabase>().UseSqlite(connection).Options);
}
