# Testing

## What exists

Nine small console programs in `tests`. They link a few source files from Desktop and check rules with fixed inputs.

| Program | Checks |
| --- | --- |
| `DtReview.SelfTest` | DT plan, order and balance over many seeds, saved progress (round trip, rebuilt schedule, repeat of the last stimulus) |
| `SignalReview.SelfTest` | SIGNAL plan (240 intervals, 40 targets, 10 per quarter) and targets, saved progress |
| `TwoHandReview.SelfTest` | 2HAND track and run maths, saved runs |
| `ZbaReview.SelfTest` | ZBA trial plan (two parts, three shapes, limits) and scoring, saved progress |
| `CogReview.SelfTest` | COG items, bands and rules, saved progress |
| `ConsoleProtocol.SelfTest` | Console line parser and the practice pre check policy |
| `ScoringSelfTest` | Specification examples (d prime, adjusted Two Hand time, percentile to score, grades), module and overall scores, reference profile checks, joystick direction text |
| `ReportScoringSelfTest` | Reading saved module results for the report: d prime, Two Hand, ZBA and Cognitrone measures, overall index with and without a matching approved profile, missing module, refused reference files |
| `ReportPdfSelfTest` | Builds the PDF report with the real builder and the embedded Inter font files: margins, no text over the footer, blocks not cut between pages, long names, special characters, 500 reports in a row. Pass a logo JPEG and an output folder to also keep the PDF files for a look |

Run each with `dotnet run --project .\tests\<Name>`. A failing check prints FAIL and the program ends with an error code.

The file `docs\ci\build-and-test.yml` is a GitHub Actions workflow that builds the solution (Debug and Release) and runs every program in `tests` on each push. To switch it on, copy it to `.github\workflows\build-and-test.yml` in the repository (a tool could not create that folder).

## What is not covered

* The data layer (sign in, lockout, keys, backup, backup date, restore, restore from the sign in screen, upgrade). Debug builds have `--verify-*` options (`--verify-auth`, `--verify-storage`, `--verify-candidates`, `--verify-assessment-review`, `--verify-workspace`), which show results in a message box. `--verify-workspace` creates 10,000 test candidates and checks paging, search and backup, so it is the heavy data test.
* The user interface.
* The save and resume of an interrupted session in the encrypted database. `--verify-assessment-review` (Debug) checks it: checkpoint, pause, resume after a stop, the limit of two resumes, the 24 hour window and the report history. It needs the Windows build.
* A real power cut or forced close in each module. Check on Windows: end the application from Task Manager during each of the five modules in a full assessment, start it again, resume from Interrupted sessions and confirm that completed modules are kept and the interrupted unit is repeated.
* The console link state machine (needs a fake serial port).

## Note

The test projects are not in the solution yet, so `dotnet build` does not build them.
