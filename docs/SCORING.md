# Scoring

This file explains the extra measures and the combined score. The source is the client document "Workflow and Scoring v1.1" (23 Dec 2026). The maths is in `src\PsychomotorTesting.Core\Scoring`. The report code is `src\PsychomotorTesting.Desktop\Views\Preview\ReportScoring.cs`.

## Measures that need no reference data

These are shown in every full assessment report.

| Measure | How it is worked out |
| --- | --- |
| Signal Detection d prime | z(hit rate) minus z(false alarm rate). Hit rate = (hits + 0.5) / 41. False alarm rate = (intervals with a false alarm + 0.5) / 441. The numbers 41 and 441 are 40 targets + 1 and 440 other intervals + 1. |
| Two Hand mean duration and mean error | Average of the ten scored runs. Error percent of a run = time outside the track / run time x 100. All ten runs must be completed, numbered 1 to 10 and comparable (95 percent coverage or more). If a run was repeated, the last completed attempt is used. |
| Determination accuracy | On time correct answers / 405 x 100 |
| Time and Movement | Median time error (MDT) and median position error (MDD) |
| Cognitrone accuracy | (hits + correct rejections) / 200 x 100 |

## Combined score

Each of the five modules is turned into a score from 0 to 100 and the five scores are averaged (20 percent each).

1. Determination: accuracy.
2. Signal Detection: d prime.
3. Two Hand: average of the score for mean duration and the score for mean error. Lower is better.
4. Time and Movement: average of the score for MDT and the score for MDD. Lower is better.
5. Cognitrone: accuracy.

A score is the empirical reference midrank: the percentage of reference results that are worse than the candidate, plus half of the ties. Overall index = average of the five scores, rounded once to two decimals (half rounds up). Then:

| Overall index | Grade | Performance |
| --- | --- | --- |
| 90 to 100 | A+ | Excellent |
| 85 to below 90 | A | Very Good |
| 80 to below 85 | B+ | Good |
| 70 to below 80 | B | Average |
| 60 to below 70 | C+ | Below Average |
| 0 to below 60 | C | Poor |

The fictional example of the client document (80, 75, 85, 65, 80) gives 77.00 percent, grade B, Average. It is shown in the sample report.

## When there is no combined score

The software ships with no reference data. Until a validated reference file is installed, every report shows the raw results and the combined score as "Not available". There is never a partial grade: if one module is missing, not completed or invalid, there is no combined score. A practice session has no combined score.

## Installing reference data

Only after the client has approved the data. Put a file named `reference_results.json` in this folder on the computer:

`%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor\ReferenceData\`

The file looks like this. Every list needs at least 30 numbers (our own safety limit, not from the client document). The names of the lists are fixed.

```json
{
  "version": "EL-PILOT-1.0 reference set 1",
  "results": {
    "DtAccuracy":      [ 88.1, 91.4 ],
    "SignalDPrime":    [ 3.2, 3.9 ],
    "TwoHandDuration": [ 31.5, 28.2 ],
    "TwoHandError":    [ 4.2, 3.1 ],
    "ZbaMdt":          [ 0.71, 0.64 ],
    "ZbaMdd":          [ 38.0, 41.5 ],
    "CogAccuracy":     [ 94.5, 96.0 ]
  }
}
```

The example shows only two numbers per list to keep it short. A real file needs 30 or more. A file that is missing a list, has a value that is not a number, or has too few results is refused and the report says why.

Do not use the combined score for occupational fitness or employment decisions before the client has validated it (by occupation, input mode and test version).

## Check

Run `dotnet run --project .\tests\ScoringSelfTest`. It checks the z scores, d prime, the Two Hand means, the grade bands and their edges, the example (77.00, B), the midrank rule and the "no partial grade" rule.
