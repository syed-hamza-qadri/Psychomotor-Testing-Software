# ARSL Psychomotor Testing — Integrated assessment review v9

This is a **Debug staging review**, built on the approved Workspace v8. All five original standalone WPF module implementations are included in the desktop app. No new NuGet dependencies, hardware drivers, SQLCipher build or SDK installation are needed for the keyboard review. Existing sign-in and encrypted candidate storage remain unchanged.

## Run on Windows
Close the previous version. Extract this ZIP into a NEW folder. Open PowerShell inside its Software folder.

    dotnet restore --locked-mode
    dotnet build -c Debug
    dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --verify-assessment-review

Close the diagnostic popup. Then:

    dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --auth-staging

Use the same Windows account and your existing staging credentials. The authenticated staging database remains in its previous LocalAppData folder. If you only want to try the workflow without persistent records or credentials:

    dotnet run --project .\PsychomotorTesting.Desktop -c Debug -- --ui-preview

The normal Release route remains fail-closed for the unvalidated assessment engines. Use fictional data only.

## Review sequence
Testing → choose candidate, Practice or Full Assessment → pre-check → acknowledge keyboard-only review → Start keyboard review.
Practice runs one selected module. Full Assessment:
1. Determination Test: colours; tone demonstration and self-check; pedal demonstration/practice; combined practice; Normal, Stress, Recovery scored (11 min 15 sec).
2. Signal Detection: highlighted practice followed by unhighlighted scored trials. Available source is Signal Review v1: 15 practice intervals, 200 scored intervals (40 targets, 160 non-targets), nominal 8 min 20 sec, randomized occurrence of target intervals. Dot visibility increased moderately.
3. Two-Hand Coordination: practice and 10 scored runs; per-run duration, excursions, error duration and improvement vs Run 1 and previous run. Practice-only allows selected 1–10 runs.
4. Time-Movement Anticipation: six guided timing/position examples then 48 scored trials, compact sine waves and faster final trials. Practice now shows the calculated position at GREEN press in orange and actual crossing in green. Late estimates outside the field are shown using feedback-only zoom.
5. Cognitrone: two guided examples followed by 200 scored items (80 matching, 120 nonmatching). Practice-only includes 10 practice items. Existing development accuracy and speed formulas retained.

An operator confirmation appears before each module. Module screens are fullscreen; the workspace is inaccessible until the module closes. A module completion is saved before moving to the next. Ending or interrupting a module stops the remainder of the battery. On DT, focus loss or timing interruption ends the module incomplete; other modules retain their existing pause/restart behaviour. On process termination the current uncommitted module may be lost, but earlier committed modules remain.

**Signal reconciliation:** the saved v1 source has the earlier interval schedule, not the 20-minute reference/test discussion. Any edits made only on the review laptop are not in this package. Before production, reconcile the confirmed target count, interval timing, scoring and accepted dot size against the latest approved local source. Do not treat these timings as standardized norms.

## Encrypted review storage
Review tables are added on first authenticated review inside the existing SQLCipher database using a transaction. Original v8 schema and its user_version, accounts and candidate records are not modified. No review data are written as plaintext JSON/CSV and no standalone report folder is created. The raw payload is retained within SQLCipher per module; an application-level API and SQLite triggers prohibit altering or deleting committed module rows. This is not protection against a Windows administrator who obtains the database key or modifies the executable. Mode, candidate ID, operator account, time, completion state, module order and raw results are associated. Practice data stay distinguishable from scored data. Aborted reviews retain available raw records and a reason. A crash leaves the session marked interrupted/not finalized; automatic recovery is pending.

A narrowly scoped, max-three-hour review grant permits only appending the selected battery's next result and closing that review. It does not renew the regular 15-minute authentication session, and sign-out or a new sign-in invalidates it. The authenticated workspace is inaccessible while a module is active; after review, the app signs out if the ordinary session has expired. Sign in again to view saved results.

Results & reports displays raw per-module summaries and lets authenticated users inspect read-only raw records. Preview mode only stores in memory. Official PDF/CSV, norms, fitness classifications, backup/restore, physical console tests, synchronized MCU timestamps and production security validation remain pending.

## Model checks
Run each source-linked console test (no WPF dependency):
    dotnet run --project .\ModuleTests\DtReview.SelfTest -c Release
    dotnet run --project .\ModuleTests\SignalReview.SelfTest -c Release
    dotnet run --project .\ModuleTests\TwoHandReview.SelfTest -c Release
    dotnet run --project .\ModuleTests\ZbaReview.SelfTest -c Release
    dotnet run --project .\ModuleTests\CogReview.SelfTest -c Release

Review checklist:
- Run the v9 storage verification with temporary synthetic data.
- Confirm prior login, candidate editor, About, logout and role restrictions still work.
- Test each practice mode, full sequence, cancellation, late ZBA feedback, session expiry, persistence after reopening, and no raw plaintext report files.
- Validate module timing on Windows and then with the real console, before enabling any production assessment.
- Run dotnet list package --vulnerable --include-transitive (online NuGet) and review the result.

## Validation limitations
The Linux authoring host has no .NET SDK or Windows WPF. Static source/XML/ZIP checks and schema checks are not equivalent to building or running this package on Windows. Hardware paths are deliberately disabled with non-connecting adapters; there is no automatic fallback to keyboard from live hardware. This is a development review, not a release-ready or psychometrically validated product. See PROJECT_DECISIONS.md.
