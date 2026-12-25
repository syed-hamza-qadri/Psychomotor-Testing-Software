# ARSL — Authentication development milestone v4

Historical milestone: for the current integrated workspace and staging upgrade, see README_CANDIDATES_V5.md.

The original approved splash, sign-in styling and workspace preview are retained.
The sign-in screen now switches between Operator and Administrator mode. This only
selects the requested role; the encrypted database account determines authorization.

## Windows x64: restore and verify

Open PowerShell in Software:
```powershell
dotnet tool restore
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-auth
```

This runs a temporary, randomized integration test under the current Windows profile.
Expected: a PASS dialog. If not, share the exact build error or diagnostic. No
real account or candidate information is required.

## Use the durable authentication staging app

```powershell
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --auth-staging
```

1. First run: select Create first administrator. Choose a fictional username
   and unique test-only password of 8–128 characters. No default password exists.
2. Sign in as Administrator. Create a test operator account.
3. Return to sign in, switch to Operator Mode, sign in as the operator.
4. Verify the operator cannot access account-management controls. Wrong-mode
   credentials are rejected by the backend.
5. Close and reopen with the same command; test accounts remain available.
6. The stage has a 15-minute absolute session expiry, and 5 unsuccessful attempts
   in 5 minutes lock a known account for 5 minutes (including after restart).
   Use the separate --verify-auth test to test lockout without waiting.

Persistent test storage:
%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor\AuthStaging-v1

The database is SQLCipher, keyed with a random key protected by Windows DPAPI
CurrentUser. Password records use versioned PBKDF2-HMAC-SHA256 with 600,000
iterations, unique 16-byte salts and constant-time comparison.
The audit table records account actions and timestamps, without passwords.
Do not use personal or real employee information. Do not publish the folder or key.
Do not move the database or delete its key. If initializing fails, preserve both
files and report the error; the program will not recreate a missing key/database.
Windows-user-level malware or someone who controls that Windows account is outside
the protections of app-level roles and DPAPI. Production requires restricted Windows
access, installer ACLs, secure backup and recovery, independent review and validation.

## Boundaries
- Debug flags only; Release startup still displays disabled sign-in until approved.
- Authenticated landing page is separate from the fictional workspace; no candidate
  data, hardware, scoring, or report export is connected yet.
- Audit records are ordinary database records, not tamper-evident logs.
- EF Core model and staging initialization are present; EnsureCreated is used ONLY
  in isolated staging. Reviewable production migrations and backups remain pending.
- Windows data protection and account flows have not been executed in this Linux
  environment; build and test them on the laptop before proceeding.
- Never reuse staging credentials or storage as production data.
