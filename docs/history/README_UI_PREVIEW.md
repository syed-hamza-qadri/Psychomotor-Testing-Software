# ARSL Psychomotor Testing — approved UI refinement and production foundation (v3)

This is an updated copy of the supplied Software folder, not a new application.
The existing splash screen, login screen, logo, corporate theme, solution,
project dependencies, lock files and native SQLCipher DLLs are preserved.
App.xaml.cs, the scoped Resources/WorkspaceTheme.xaml and the new Infrastructure/Storage components contain the additional development work. The original CorporateTheme, login and splash remain untouched.

## Run on Windows x64

Install the .NET 10 x64 SDK and the Visual C++ x64 redistributable. Since the
native DLLs are included you do not need to rebuild SQLCipher for this UI review.
Open PowerShell in the extracted Software folder (the one containing the solution):

```powershell
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --ui-preview
```

The explicit flag opens the DESIGN PREVIEW workspace. It is not an authenticated
admin session. Ordinary launch retains the existing splash and disabled login:

```powershell
dotnet run --project .\PsychomotorTesting.Desktop
```

Release startup does not accept the preview route, and the preview window
constructor rejects Release use. All UI preview state is in memory and resets
on closing. Use only fictional examples; never enter actual personal information
or passwords. No database, export, console I/O, actual session or scoring occurs.

## Pages

- Dashboard: counts, session summary, quick actions, console state, administrator/operator layout switch.
- Candidates: search by name/ID/date, department filter, registration, duplicate ID check,
  consent, profile edits and history.
- Testing: select candidate, practice or full assessment, individual module, 2HAND runs,
  hardware pre-check layout and explicit preview acknowledgment.
- Separate fullscreen candidate window: instruction, guided practice, active placeholder per
  DT / SIGNAL / 2HAND / ZBA / COG, sequential battery navigation, pause/recovery and abort reason.
  Ctrl+P or Escape opens pause; no real timing or input collection.
- Results and reports: filter by type/name/ID/date, session detail with no fabricated metrics;
  export, amendments and re-score controls intentionally disabled.
- Settings: organization, account/role layout, hardware/calibration, norms,
  backup/restore and audit layout, manufacturer information.

Module integration points: Views/Preview/ModulePreviewHost.cs and
SessionPreviewWindow.cs. The actual module code will need a validated production
assessment host and session engine; this preview is not that engine.

## Review checklist on Windows
1. Open regular startup; splash and sign-in should be unchanged.
2. Open preview using the command above.
3. Add a fictional candidate; confirm duplicate IDs are rejected and search works.
4. Select a candidate with consent, choose practice, acknowledge preview pre-check,
   open module and navigate instruction / practice / placeholder.
5. Repeat with full assessment; advance through all five modules in order.
6. Pause and resume, then abort another session with a reason.
7. Review results and differentiate practice from full assessment.
8. Open each settings section; switch to Operator on dashboard and verify settings
   navigation is disabled. This is a UI affordance, not real authorization.
9. Return to sign-in. Verify Release launch never opens the preview route.

## Verification and limits
XML structure and archive contents were checked in a Linux environment. Windows
WPF compilation and interactive display were NOT tested here (no .NET SDK /
Windows WPF runtime available). Please run the commands above and share any
build errors. Existing SQLCipher 4.6.1 DLLs are preserved for development;
production encryption validation, package review, key recovery, authentication,
hardware integration, persistence and scoring are pending. Generated bin/obj
folders are omitted; NuGet restores from the existing lock files.

## UI refinement v2
Rounded cards, navigation, buttons, inputs and custom dropdowns, neutral/red hover and selection states, aligned form fields, improved dashboard and scroll reset. In Windows, verify dropdown opening/keyboard selection, calendar opening and date selection, table sorting/selection and scrolling, all five navigation entries, and the session pause/abort dialogs. The theme is scoped to preview windows only.


## Final UI refinement
Module names are displayed in full in the setup selector, ordered module list, session headings and report details.
The abbreviated codes remain internal identifiers only. The module list uses neutral line icons.
The v2 Canvas naming conflict is corrected in SessionPreviewWindow.cs.

## First production-development gate: encrypted database verification
From the Software folder on Windows x64, run:

```powershell
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-storage
```

The separate Debug diagnostic shows PASS or FAIL in a dialog. It loads the bundled native SQLCipher and checks the
cipher version, writes a temporary fictional marker, closes the database, checks for a plaintext SQLite header/marker,
opens with the correct key, runs an integrity check and verifies that incorrect and absent keys are refused.
No real database, persistent credentials or key files are created. The temporary folder is removed when the check exits.
The test is a gate, not proof that the shipped dependencies, installer or full application are secure.

Next: production database path/ACL and key provisioning/recovery policy; schema/migrations;
first-run administrator setup; authentication, authorization and audit; then candidate persistence and session orchestration.
The normal login is still intentionally disabled; the debug preview remains isolated.
The existing native binaries and NuGet lock files have not changed. No new packages are required.

Windows compilation and the new storage diagnostic could not be executed on the Linux development host.
Please report the actual diagnostic result before real candidate data or authentication is implemented.
