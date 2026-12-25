# ARSL — Account and Candidate Workspace (v5)

Authentication v4 was verified on the Windows development PC. v5 connects the
approved workspace to that authentication service and encrypted staging database.
Use fictional records only.

## Run in Windows PowerShell from Software

Close all previous builds first. If Windows marks the downloaded tool manifest as
blocked, unblock only this trusted project manifest:

```powershell
Unblock-File -LiteralPath ".\.config\dotnet-tools.json"
dotnet tool restore
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-candidates
```

The diagnostic uses an isolated temporary database, creates a simulated v4 account
schema, tests the additive upgrade, then tests persistent candidate records,
duplicate IDs, revision checks, consent events, admin-only edits, admin-only
company changes and signed-out denials. No real staging accounts are touched.

If the tests pass:

```powershell
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --auth-staging
```

Your existing v4 test accounts remain in the same staging folder. On first v5
launch, a clean v4 database is upgraded transactionally; the previous encrypted
file is copied to a uniquely named accounts.db.pre-v5-*.backup alongside it.
The same DPAPI key is required; this is NOT the final recoverable backup system.
Do not remove database-key.dpapi. If anything fails, keep the files and report
the error. The code does not silently reset or replace them.

## Review
- Login as administrator: dashboard shows actual encrypted staging candidate count,
  not a sample candidate. Settings: Users & roles creates an operator; Organization
  saves name, branch and address in the database.
- Login as operator: register and search fictional profiles. Existing record edits
  and company settings are admin-only (conservative permission choice, revisit if
  the client wants operator corrections or consent updates).
- Verify duplicate ID rejection; restart the program to check records remain.
- Admin can edit existing profiles; consent changes retain a timestamp and actor
  in a linked history table. Editing checks the previous record revision.
- No actual test can launch from authenticated staging. Testing setup and pre-check
  layout are visible, but renderer, hardware, scores and exports stay disabled.
- Original --ui-preview remains Debug-only, fictional and separate.
- No production release authentication route is enabled yet.

Database structure: UserAccounts, AuthenticationAudit, CandidateProfiles,
CandidateConsentEvents, OrganizationProfile. Existing v4 staging tables are retained,
and schema revision is tracked with SQLite user_version=2. New staging DBs use
EF EnsureCreated; v4 upgrade uses reviewed additive SQL, not EF migration history.
Production uses a separately reviewed, recoverable schema and migrations before
real data is accepted. Encrypted backup/restore and recovery-key workflow, audit
tamper evidence, deployment ACLs, hardware integration and full assessment validation
remain pending. All stage credentials and records are test-only.

Candidate ID is normalized to upper-case, and allows ASCII letters, digits, dash,
underscore, period and slash. Fields are bounded; date of birth is ISO stored
and cannot be in the future. Registration date is distinct from future assessment
dates, which will be recorded by the assessment engine.

Windows compilation and the v5 candidate diagnostic have not yet been run by the
author; XAML XML structure and archive contents were checked on Linux.
