# Architecture

This page says how the code is laid out today, and what is planned. It describes the tree of version 1.1.0.

## Projects

| Project | Target | Role today |
| --- | --- | --- |
| `PsychomotorTesting.Desktop` | net10.0-windows (WPF) | Almost all code: sign in, workspace, five module windows, console link, scoring and plans, report writers |
| `PsychomotorTesting.Infrastructure` | net10.0 | Encrypted database (SQLite with SQLCipher), accounts and sign in, candidates, assessment records, backup and recovery, native files |
| `PsychomotorTesting.Core` | net10.0 | Scoring maths (percentile and score, d prime, module scores, overall index, grades) and joystick direction text. More pure rules can move here |
| `PsychomotorTesting.Application` | net10.0 | Empty. Planned home for use cases |

Desktop depends on Infrastructure. Application is referenced but holds no code yet. Core holds the scoring maths (see `docs\SCORING.md`).

## Main parts inside Desktop

* `Views/Authentication`, `MainWindow` and `App`: start up, sign in, first administrator.
* `Views/Preview`: the workspace window (candidates, session set up, results, settings, backup), report writers (PDF and CSV), dialogs. The folder name is historical; this is the production workspace.
* `Modules/DtReview`, `SignalReview`, `TwoHandReview`, `ZbaReview`, `CogReview`: one folder per test module. Each has a window, a model (plan and scoring rules) and, for some, a stimulus view.
* `Modules/ModuleFlow.cs`, `ReviewRunner.cs`: run the modules in order and collect their results.
* `Modules/ModuleCheckpoint.cs`: saves the progress of the running module in the background (`CheckpointWriter`), hands it back to the module on resume (`ModuleCheckpoint`) and lists the end reasons that allow a resume (`EndReasons`).
* `Hardware/ConsoleLink.cs`, `ConsoleProtocol.cs`: serial link to the response console and the text protocol parser.

## Data flow

1. Operator signs in. Accounts and keys live in the Infrastructure layer.
2. Operator registers or picks a candidate and starts a session.
3. `ReviewRunner` opens each module window. The module reads the console through `ConsoleLink` and returns a result payload (JSON text).
4. The workspace saves each module result into the encrypted database. While a module runs, its progress is saved after each unit (stimulus, interval, trial, item or run) in `AssessmentReviewRecoveryV1`, and removed when the module result is stored.
5. Reports (PDF, CSV) are built from the saved payloads. `ReportPdfBuilder` makes the PDF from plain text, set in Inter (a small Latin subset of Regular and SemiBold embedded in the file from `Assets\Fonts\Report`) with widths measured from the same font files (`ReportFontMetrics`), so it needs no window and is tested in `tests\ReportPdfSelfTest`. A module block stays in one piece and moves to the next page when it does not fit. Text that the report font cannot show (for example Arabic script) is drawn by `ReportPdfWriter` with the Windows fonts.

## Interrupted sessions

A full assessment that stops before the last module stays "In progress" in `AssessmentReviewSessionsV1` and has a row in `AssessmentReviewRecoveryV1` (state Paused, Interrupted or Active, reason, number of resumes, last checkpoint, history). Paused means the operator ended it for a valid reason (break, illness, technical issue, other with a note). Interrupted means the application or computer stopped. At start up an Active session is marked Interrupted. A session can be resumed within 24 hours and at most twice, by the operator who started it or an administrator. Completed modules are never run again. The interrupted unit is repeated and flagged in the module result. Practice and single module sessions are never resumed. The history is printed in the report as the interruption text. Resume and close actions are written to the audit log.

## Rules that must stay true

* The database key is protected by Windows (DPAPI, current user). The data folder is never moved or edited by hand.
* The console parser is strict. Any unknown line is a fault, not ignored.
* The diagnostic log holds no personal data.

## Known gaps (see the Full Software Review)

* Pure logic sits in Desktop and should move to Core.
* There are no interfaces between Desktop and Infrastructure, so the data layer is hard to test with fakes.
* Release builds open the encrypted storage and sign in (live mode). Debug needs `--auth-staging`. The screens still carry the test wording (staging, fictional data) until go live.
