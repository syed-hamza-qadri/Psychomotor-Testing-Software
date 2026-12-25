using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;

namespace PsychomotorTesting.Infrastructure.Storage;

// Development acceptance gate. Never opens the real application database,
// never stores an operator password, and never leaves a persistent key.
public static class StorageVerification
{
    public static string Run()
    {
        SqlCipherProvider.Initialize();
        var directory = Path.Combine(Path.GetTempPath(), "ARSL-storage-verification-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "verification.db");
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var wrong = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var marker = "ARSL_STORAGE_CHECK_" + Guid.NewGuid().ToString("N");

        try
        {
            string version;
            using (var connection = Open(file, password, SqliteOpenMode.ReadWriteCreate))
            {
                version = Convert.ToString(Scalar(connection, "PRAGMA cipher_version;")) ?? "";
                if (string.IsNullOrWhiteSpace(version) || !version.StartsWith("4.", StringComparison.Ordinal))
                    throw new InvalidOperationException("Expected SQLCipher 4.x; encryption provider was not verified.");

                using (var create = connection.CreateCommand())
                {
                    create.CommandText = "CREATE TABLE verification (marker TEXT NOT NULL);";
                    create.ExecuteNonQuery();
                }
                using var insert = connection.CreateCommand();
                insert.CommandText = "INSERT INTO verification(marker) VALUES ($marker);";
                insert.Parameters.AddWithValue("$marker", marker);
                if (insert.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Verification write failed.");
            }
            var bytes = File.ReadAllBytes(file);
            if (bytes.Length < 16 || bytes.AsSpan(0,16).SequenceEqual(Encoding.ASCII.GetBytes("SQLite format 3\0")) ||
                bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(marker)) >= 0)
                throw new InvalidOperationException("Plaintext SQLite header or verification marker detected.");

            using (var connection = Open(file, password, SqliteOpenMode.ReadOnly))
            {
                if (!Equals(Scalar(connection, "SELECT marker FROM verification;"), marker))
                    throw new InvalidOperationException("Correct-key read-back failed.");
                if (!Equals(Scalar(connection, "PRAGMA integrity_check;"), "ok"))
                    throw new InvalidOperationException("Database integrity check failed.");
            }
            RequireRejected(file, wrong);
            RequireRejected(file, "");
            return $"SQLCipher {version}\n\nPASS — encrypted file created\nPASS — correct key read and integrity check\nPASS — wrong key rejected\nPASS — missing key rejected\nPASS — no plaintext header or test marker\n\nOnly temporary fictional test data was used. Production key management and authentication are not enabled.";
        }
        finally
        {
            // With pooling disabled, all handles should be closed. A cleanup error
            // fails the verification instead of silently accumulating test files.
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SqliteConnection Open(string path, string password, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = path, Mode = mode, Password = password, Pooling = false, DefaultTimeout = 5 }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void RequireRejected(string path, string password)
    {
        try
        {
            using var connection = Open(path, password, SqliteOpenMode.ReadOnly);
            _ = Scalar(connection, "SELECT marker FROM verification;");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 26) // SQLITE_NOTADB
        {
            return;
        }
        throw new InvalidOperationException("A connection without the correct key could access the database.");
    }
}
