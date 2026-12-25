using System.Globalization;
using System.Security.Cryptography;

namespace PsychomotorTesting.Infrastructure.Authentication;

internal static class PasswordRecords
{
    // Versioned, built-in PBKDF2-HMAC-SHA256; benchmark on target PC.
    internal const int Iterations = 600_000;
    private const string Algorithm = "pbkdf2-sha256-v1";
    internal static bool PolicyAllows(string password) => password.Length is >= 8 and <= 128;

    internal static string Create(string password)
    {
        if (!PolicyAllows(password)) throw new ArgumentException("Use a password containing 8–128 characters.");
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        try { return string.Join("$", Algorithm, Iterations.ToString(CultureInfo.InvariantCulture), Convert.ToBase64String(salt), Convert.ToBase64String(hash)); }
        finally { CryptographicOperations.ZeroMemory(hash); }
    }

    internal static bool Verify(string password, string record)
    {
        var parts = record.Split('$');
        if (password.Length > 128 || parts.Length != 4 || parts[0] != Algorithm ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations) ||
            iterations is < Iterations or > 2_000_000) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            if (salt.Length != 16 || expected.Length != 32) return false;
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            try { return CryptographicOperations.FixedTimeEquals(actual, expected); }
            finally { CryptographicOperations.ZeroMemory(actual); }
        }
        catch (FormatException) { return false; }
    }

    // Unknown usernames perform comparable work rather than skipping the KDF.
    internal static void DummyVerify(string password)
    {
        var actual = Rfc2898DeriveBytes.Pbkdf2(password.Length <= 128 ? password : "",
            new byte[16], Iterations, HashAlgorithmName.SHA256, 32);
        CryptographicOperations.ZeroMemory(actual);
    }
}
