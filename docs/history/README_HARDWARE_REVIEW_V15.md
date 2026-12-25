# ARSL Psychomotor Testing — Hardware Review v15

Incremental correction to v14, for fictional-data engineering and hardware acceptance only. No approved occupational norms or fitness grading. See README_HARDWARE_REVIEW_V14.md for earlier features, recovery and acceptance requirements; the following changes supersede the corresponding v14 instructions.

## Corrections
- A new candidate cannot be created without consent recorded, in either preview or encrypted staging. Both UI and storage enforce it. Administrators can still withdraw consent on existing records; assessments then remain blocked.
- New registrations receive sequential local database IDs: ARSL-000001, ARSL-000002, etc. ARSL identifies the company; the suffix is the registration sequence, not personal information. A transactional persistent counter prevents duplicate IDs and failed saves do not consume numbers. Older IDs and linked results are preserved without renaming. Independent databases have independent numbering.
- One candidate dropdown on Testing, with inline search by typing a name or ID. Results are bounded to 50 matches (plus a pinned selected candidate if needed), with a debounce; narrow the query to find candidates outside the first 50. Explicitly select a matching record before continuing. The Candidates page still supports full database paging.
- About values stay read-only but selectable with the mouse and Ctrl+C. Separate Copy information buttons removed. Company editing remains administrator-only; manufacturer details immutable.
- Integrated instruction and familiarization pages no longer display Back buttons that return to themselves. Escape on those pages offers End assessment confirmation with a reason; cancelling stays on the same instruction. Escape during practice offers return to instructions; Escape during scoring offers ending the assessment. A confirmed end is marked incomplete.
- No changes to test plans, stimulus counts, scoring models, keyboard mappings, firmware, audio files or timing configurations.

## Build and verify (Windows PowerShell, inside Software)
Close the previous version and back up the encrypted database/key using the established safe backup procedure before running the upgrade. Do not delete the previous database.

```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-candidates
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-auth
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-assessment-review
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-workspace
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

## Regression checklist
1. Attempt new registration without consent: no row or ID allocated. Check consent and save: ID assigned. Repeat with second distinct fictional profile and inspect the sequence. Reject duplicate CNIC, underage birth date and invalid mobile. Reopen the application and verify sequence continues. Existing profiles keep their IDs; an admin can withdraw consent and testing is blocked.
2. Testing: open dropdown without typing, select a row; type name or ID inside the same dropdown, wait for matching rows, and explicitly select one. With a larger database search a candidate beyond the initial 50 rows, and confirm the selected ID in pre-check and reports. Type a nonmatching value; continuation must refuse. Navigate away during search; no stale results should be shown.
3. About: select and copy each value with Ctrl+C; no separate Copy button. Operator cannot edit, manufacturer remains locked.
4. In each module: verify no integrated instruction Back button, Escape prompts to end assessment (Cancel stays on the instruction), and active practice Escape returns to instructions only when confirmed. Scored Escape confirmation and end reason retain prior results but mark assessment incomplete. Check skip, keyboard and physical console paths.
5. Check top and bottom Back actions on candidate forms, profile, company edit, result details and pre-check; each returns to its parent workspace screen.
6. Repeat v14 full acceptance checklist. Do not interpret provisional metrics as fitness decisions.

## Verification limits
Source-level checks, XML/JSON parsing, ZIP integrity, unchanged model/firmware comparison and isolated SQLite counter semantics were performed in Linux. Windows .NET/WPF, SQLCipher/DPAPI execution and actual console hardware are not available here. Run the Windows checks above before using the build. This is not a production release.
