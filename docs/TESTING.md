# Testing

## What exists

Seven small console programs in `tests`. They link a few source files from Desktop and check rules with fixed inputs.

| Program | Checks |
| --- | --- |
| `DtReview.SelfTest` | DT plan, order and balance over many seeds |
| `SignalReview.SelfTest` | SIGNAL plan and targets |
| `TwoHandReview.SelfTest` | 2HAND track and run maths |
| `ZbaReview.SelfTest` | ZBA trial plan and scoring |
| `CogReview.SelfTest` | COG items, bands and rules |
| `ConsoleProtocol.SelfTest` | Console line parser and the practice pre check policy |
| `ScoringSelfTest` | d prime, Two Hand means, combined score, grade bands, reference midrank |

Run each with `dotnet run --project .\tests\<Name>`. A failing check throws an error.

## What is not covered

* The data layer (sign in, lockout, keys, backup, restore, upgrade). Debug builds have `--verify-*` options, which show results in a message box.
* The user interface.
* The console link state machine (needs a fake serial port).

## Note

The test projects are not in the solution yet, so `dotnet build` does not build them.
