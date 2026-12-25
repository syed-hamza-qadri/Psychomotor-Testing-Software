using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace PsychomotorTesting.Infrastructure.Authentication;

// Staging-only additive upgrade from the v4 EnsureCreated schema. Retains
// the existing encrypted account store and never drops or renames tables.
internal static class StagingSchema
{
    internal static void Initialize(string file,string key,bool existed)
    {
        long version;
        using (var connection=AuthDatabase.Open(file,key,!existed))
        using (var db=AuthDatabase.FromConnection(connection))
        {
            if(!existed)
            {
                if(!db.Database.EnsureCreated())throw new InvalidOperationException("Staging schema creation failed.");
                Execute(connection,"PRAGMA user_version=4;");
            }
            _=db.Accounts.Count();_=db.Audit.Count();
            version=Version(connection);
            if(version==4){Check(db);return;}
            if(version!=0 && version!=2 && version!=3)throw new InvalidOperationException("Unsupported staging schema version.");
            if(version==0)
            {
            // v4 had only these two mapped tables (SQLite internal tables excluded).
            using var check=connection.CreateCommand();
            check.CommandText="SELECT count(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%';";
            if(Convert.ToInt64(check.ExecuteScalar())!=2)
                throw new InvalidOperationException("Unrecognized v4 staging schema.");
            }
        }
        // Connections are closed and an exclusive app lease is held. In case of
        // an orphan journal or WAL, do not make an inconsistent file copy.
        if(new[]{"-wal","-shm","-journal"}.Any(s=>File.Exists(file+s)))
            throw new InvalidOperationException("Staging migration requires a clean database close.");
        File.Copy(file,file+".pre-v7-"+Guid.NewGuid().ToString("N")+".backup",false);
        using var upgraded=AuthDatabase.Open(file,key,false);
        using var tx=upgraded.BeginTransaction();
        foreach(var sql in (version==0?Statements.Concat(V6).Concat(V7):version==2?V6.Concat(V7):V7))
        {
            using var command=upgraded.CreateCommand();command.Transaction=tx;
            command.CommandText=sql;command.ExecuteNonQuery();
        }
        tx.Commit();
        using var upgradedDb=AuthDatabase.FromConnection(upgraded);Check(upgradedDb);
    }
    private static long Version(SqliteConnection connection)
    {
        using var command=connection.CreateCommand();command.CommandText="PRAGMA user_version;";
        return Convert.ToInt64(command.ExecuteScalar());
    }
    private static void Execute(SqliteConnection connection,string sql)
    {
        using var command=connection.CreateCommand();command.CommandText=sql;command.ExecuteNonQuery();
    }
    private static void Check(AuthDatabase db)
    {
        _=db.Candidates.Select(x=>new{x.Cnic,x.Mobile}).Take(1).ToArray();_=db.ConsentEvents.Count();_=db.Organizations.Take(1).ToArray();_=db.Manufacturers.Take(1).ToArray();
    }
    private static readonly string[] V7 =
    [
        "ALTER TABLE OrganizationProfile ADD COLUMN Phone TEXT NOT NULL DEFAULT '+92-21-35066901';",
        "ALTER TABLE OrganizationProfile ADD COLUMN Email TEXT NOT NULL DEFAULT 'rental@aesl.com.pk';",
        "ALTER TABLE OrganizationProfile ADD COLUMN Website TEXT NOT NULL DEFAULT 'https://arsl.com.pk/';",
        "ALTER TABLE ManufacturerProfile ADD COLUMN Website TEXT NOT NULL DEFAULT 'https://enduralogics.com/';",
        "UPDATE OrganizationProfile SET Address='Plot # E1, F1, Eastern Industrial Zone, Port Qasim Authority, Karachi, Pakistan' WHERE Id=1 AND Address='';",
        "UPDATE ManufacturerProfile SET Contact='info@enduralogics.com' WHERE Id=1 AND Contact='';",
        "UPDATE ManufacturerProfile SET Address='Karachi, Pakistan' WHERE Id=1 AND Address='';",
        "PRAGMA user_version=4;"
    ];
    private static readonly string[] V6 =
    [
        "ALTER TABLE CandidateProfiles ADD COLUMN Cnic TEXT NOT NULL DEFAULT '';",
        "ALTER TABLE CandidateProfiles ADD COLUMN Mobile TEXT NOT NULL DEFAULT '';",
        "CREATE UNIQUE INDEX IX_CandidateProfiles_Cnic ON CandidateProfiles(Cnic) WHERE Cnic <> '';",
        "CREATE TABLE ManufacturerProfile (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Contact TEXT NOT NULL, Address TEXT NOT NULL);",
        "PRAGMA user_version=3;"
    ];
    private static readonly string[] Statements =
    [
        """
        CREATE TABLE CandidateProfiles (
          Id TEXT NOT NULL PRIMARY KEY, Name TEXT NOT NULL, Department TEXT NOT NULL,
          BirthDate TEXT NOT NULL, Gender TEXT NOT NULL, NormGroup TEXT NOT NULL, Notes TEXT NOT NULL,
          Consent INTEGER NOT NULL, RegisteredUtc INTEGER NOT NULL, ModifiedUtc INTEGER NOT NULL,
          CreatedById INTEGER NOT NULL REFERENCES UserAccounts(Id) ON DELETE RESTRICT,
          ModifiedById INTEGER NOT NULL REFERENCES UserAccounts(Id) ON DELETE RESTRICT,
          Revision INTEGER NOT NULL
        );
        """,
        "CREATE INDEX IX_CandidateProfiles_CreatedById ON CandidateProfiles(CreatedById);",
        "CREATE INDEX IX_CandidateProfiles_ModifiedById ON CandidateProfiles(ModifiedById);",
        """
        CREATE TABLE CandidateConsentEvents (
          Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
          CandidateId TEXT NOT NULL REFERENCES CandidateProfiles(Id) ON DELETE RESTRICT,
          Recorded INTEGER NOT NULL, ActorId INTEGER NOT NULL REFERENCES UserAccounts(Id) ON DELETE RESTRICT,
          OccurredUtc INTEGER NOT NULL
        );
        """,
        "CREATE INDEX IX_CandidateConsentEvents_CandidateId ON CandidateConsentEvents(CandidateId);",
        "CREATE INDEX IX_CandidateConsentEvents_ActorId ON CandidateConsentEvents(ActorId);",
        """
        CREATE TABLE OrganizationProfile (
          Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL,
          Branch TEXT NOT NULL, Address TEXT NOT NULL
        );
        """,
        "PRAGMA user_version=2;"
    ];
}
