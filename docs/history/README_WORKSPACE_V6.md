# ARSL Psychomotor Testing — Workspace v6

## Start in PowerShell, inside the extracted Software folder
Close previous builds. The project uses the same .NET 10 SDK, locked NuGet
dependencies and bundled x64 SQLCipher native DLLs. No new installations.

```powershell
Unblock-File -LiteralPath ".\.config\dotnet-tools.json"
dotnet tool restore
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-auth
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-candidates
```
Close the verification popups in turn. If both PASS:
```powershell
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --auth-staging
```

Use existing staging credentials on the same Windows account. New installation:
switch to Administration Mode and complete initial administrator setup when
prompted. Encrypted staging DB path remains unchanged. v4/v5 upgrade adds
columns and a manufacturer table, retains existing records, and makes an encrypted
pre-upgrade copy named accounts.db.pre-v6-*.backup. Keep the DPAPI key envelope;
do not delete the database or key. This is not cross-PC recovery.

## Changes
- DOB selectors: day/month/year, valid days for months/leap years, live age,
  minimum 18 years enforced by UI AND backend. Legacy invalid/missing data
  retained but cannot proceed to assessment setup until corrected.
- CNIC required, 13 digits (hyphens accepted); unique when supplied. Pakistani
  mobile required, normalized to +92. Format validation only, no identity
  verification. Existing records retain IDs and receive blank fields; administrator
  fills these rather than fabricating data.
- Automatic immutable candidate ID assigned upon save, random ARSL-prefixed ID
  with collision checks and primary key enforcement.
- Admin can edit candidate details via Candidates > View profile > Edit profile.
- Company and Manufacturer pages visible to both roles; admin-only changes.
- Settings marked Administrator only for operators; explicit Log out.
- Settings > Users & roles: create, select and edit active operator, optionally
  reset password or delete access. Deletion disables account and preserves
  historical references and reserves username. No hard delete or admin removal.
- Password minimum 8, maximum 128, as requested. Longer unique passphrases
  recommended; existing password hashes and lockout remain unchanged.
- Verification includes v4/v5 migration, 18+ boundary, duplicates, formats,
  admin/operator authorization, password reset and operator removal.

## Limits
Fictional staging data only. Never enter actual CNICs or real candidate records yet.
Recovery-key/restore workflow, audit hardening, production access controls and
hardware/assessment integration are pending. Windows WPF compilation and diagnostic
execution must be checked on the development PC. No assessment engines added.
