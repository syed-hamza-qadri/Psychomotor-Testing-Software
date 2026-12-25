# ARSL Psychomotor Testing — Workspace v8

Close v7 and extract this ZIP into a new folder. In PowerShell inside Software:
```powershell
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-candidates
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --auth-staging
```
Close the verification popup before using the last command. Use existing
staging credentials on the same Windows account. No new dependencies or schema
migration from v7 are needed. Older databases are upgraded by the prior migration.

## Changes / review checks
- About > Company: aligned read-only information for both roles, original Allied
  logo. Admin alone can click Edit information, save, or return with Back.
  After a successful save the read-only profile is shown again.
- About > Manufacturer: same read-only display for both roles, original gold
  Endura Logics logo, +923023021237, info@enduralogics.com, enduralogics.com,
  Karachi, Pakistan. Manufacturer values are fixed in build metadata.
  The backend rejects SaveManufacturer for any authenticated role; historic
  manufacturer rows are retained for compatibility but cannot override the
  current manufacturer display. This does not imply resistance to someone
  modifying or replacing the program files outside the application.
- Compact arrow at top of nested pages; full Back button at the bottom beside
  candidate and company save actions. Back also available in candidate details
  and pre-check. Account modal already has a Cancel button.
- Logout confirmation uses a rounded, red/white/gray themed window; Stay signed
  in (default keyboard focus / Escape) and Log out. Automatic session expiry
  still forces logout without prompting.
- Existing CNIC formatting, department list, age checks and authentication retained.
- Diagnostic now checks both roles are denied manufacturer writes and verifies
  old database manufacturer values cannot change fixed metadata.

## Limits
WPF compilation and runtime tests must be run on Windows; static XML/delimiter
checks and ZIP integrity checked on Linux. Continue using fictional test records.
Production deployment, security/recovery review, hardware and actual assessment
engines remain pending.
