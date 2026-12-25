# ARSL Psychomotor Testing - Hardware Review v12

The complete v11 hardware review is retained, including Black Pill firmware compatibility, keyboard mode, all five modules, encrypted database, authentication and reports. Use the v11 README for operating instructions and hardware limitations.

## Changes
- Department is removed from the registration form, candidate list, search filter and profile. Search filtering is now by Norm group. Existing database column and existing department data are preserved without a destructive migration; new registrations with no legacy department use an internal "Not specified" value.
- Four shared norm groups: General, Drivers, Crane Operators and Heavy Equipment Operators. Validation, registration and settings use the same list. These are group labels only; approved occupational norm tables are not installed.
- Session views and report/CSV exports identify the **current candidate norm group**. This is not a historical norm snapshot or a validated score. The proposed branded demo PDF is not yet integrated.
- Settings > Backup & restore (administrator) displays live encrypted database size, disk free space, registered candidates, completed full assessments, all sessions, page size and engine maximum. No secret keys or identity details are shown. No changes are made to the database by this inspection.
- Source-linked verification includes department-free registration, preservation of legacy values, rejection of invalid groups and administrator-only storage inspection.

## Build and verify (PowerShell in Software folder)
```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-candidates
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

Close the previous version before starting this one. Use fictional data only. Existing encrypted accounts and assessments remain in the same Windows profile. Keep a verified backup; do not delete or replace the existing database or key envelope.

## Capacity estimate
There is no application-defined count limit on candidates or assessment sessions. The database stores raw results and console event traces, including joystick samples, rather than just scores. Use **2 MB per full assessment** as a preliminary budgeting assumption, not a measured average or maximum. A dedicated 10 GB budget would hold approximately 5,000 assessment records at that assumption; repeated tests consume additional storage. Keep separate capacity for backups, Windows and report exports. The actual database engine limit and disk space are shown in Settings. Windows/UI performance, large-volume storage behavior and actual record size must be validated on the target machine. Candidate/session lists currently load into memory; pagination and load testing are recommended before large deployments.

The v12 source and archive were checked statically on a Linux host without .NET SDK/WPF. Windows compilation, verification execution and hardware tests remain required.
