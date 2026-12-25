# ARSL Psychomotor Testing — Hardware Review v13

This is an incremental UI/reporting revision of v12. No database schema, firmware, input mappings, assessment rules or scoring thresholds were changed.

## Build (PowerShell, in Software)
```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

Close v12 before running v13. Preserve the existing encrypted database and its key envelope. Use fictional records only. See v11 and v12 READMEs for hardware, security and storage verification.

## Changes
- Mouse wheel works over cards and input areas. A nested grid with additional rows scrolls its own rows until it reaches an edge, then the workspace scrolls.
- Settings is collapsed completely in Operator Mode; administrator-only navigation and service-side authorization are preserved.
- Interactive export, delete-operator and module notice dialogs use the workspace styling. Native Save As remains the system file picker. Developer-only verification popups and a last-resort startup error fallback remain native.
- Results & reports includes an isolated fictional sample, accessible without creating a candidate or running an assessment. It never writes candidate/session data or authorizes an actual session export.
- Real session reports present readable test metric summaries and recorded two-hand run details instead of a JSON window. Raw evidence remains in encrypted storage and is not exposed by the regular report interface.
- Save PDF creates an A4 multi-page PDF directly without a printer or third-party PDF dependency. WPF renders the logo and Unicode text at 192 dpi as page images (not searchable/selectable). The file picker selects the location; use a new filename, because existing files are never overwritten. Real PDF/CSV exports remain admin-only and are subject to service-side authorization/auditing.
- The sample is fictional, and no overall fitness grade or occupational norm is invented. Actual incomplete and practice sessions remain distinct from completed full assessments.

## Windows acceptance checks
1. In Admin Mode, scroll inside cards and over candidate/session tables. Verify long tables can scroll to the last row; continue scrolling at their boundary to move the page.
2. In Operator Mode verify Settings is entirely absent, About remains available, and real export is not offered.
3. Open Results & reports > Open sample report in either role, verify all five sections, and Save sample PDF. Open in Edge or another PDF reader; inspect page boundaries and text, logo, warning and two-hand run details. Confirm cancellation doesn't create a file and an existing file isn't overwritten.
4. Open a stored fictional practice/full session as an administrator and save PDF/CSV. Verify practice is labeled, missing modules are indicated, results agree with the stored review, and raw JSON is no longer displayed.
5. Confirm export and deletion dialogs match the logout dialog theme. Cancel them and verify nothing changes.
6. Run the v12 database verification and console/keyboard hardware tests; no changes were made to those workflows.

Linux source/archive checks only; WPF UI and PDF generation require Windows testing. The report is a development record, not an approved fitness/selection report.
