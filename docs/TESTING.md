# Testing

## What exists

Nine small console programs in `tests`. They link a few source files from Desktop and check rules with fixed inputs.

| Program | Checks |
| --- | --- |
| `DtReview.SelfTest` | DT plan, order and balance over many seeds |
| `SignalReview.SelfTest` | SIGNAL plan and targets |
| `TwoHandReview.SelfTest` | 2HAND track and run maths |
| `ZbaReview.SelfTest` | ZBA trial plan and scoring |
| `CogReview.SelfTest` | COG items, bands and rules |
| `ConsoleProtocol.SelfTest` | Console line parser and the practice pre check policy |
| `ScoringSelfTest` | d prime, Two Hand means, combined score, grade bands, reference midrank |
| `ReportScoringSelfTest` | Reading saved module results for the report: d prime, Two Hand means, combined score with and without reference data, missing module, broken reference file |
| `ReportPdfSelfTest` | Builds the PDF report with the real builder and the embedded Inter font files: margins, no text over the footer, blocks not cut between pages, long names, special characters, 500 reports in a row. Pass a logo JPEG and an output folder to also keep the PDF files for a look |

Run each with `dotnet run --project .\tests\<Name>`. A failing check prints FAIL and the program ends with an error code.

The file `docs\ci\build-and-test.yml` is a GitHub Actions workflow that builds the solution (Debug and Release) and runs every program in `tests` on each push. To switch it on, copy it to `.github\workflows\build-and-test.yml` in the repository (a tool could not create that folder).

## What is not covered

* The data layer (sign in, lockout, keys, backup, restore, upgrade). Debug builds have `--verify-*` options (`--verify-auth`, `--verify-storage`, `--verify-candidates`, `--verify-assessment-review`, `--verify-workspace`), which show results in a message box. `--verify-workspace` creates 10,000 test candidates and checks paging, search and backup, so it is the heavy data test.
* The user interface.
* The console link state machine (needs a fake serial port).

## Note

The test projects are not in the solution yet, so `dotnet build` does not build them.
