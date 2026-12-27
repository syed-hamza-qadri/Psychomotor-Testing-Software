# Scoring

Source: client document "Scoring and Grading Developer Specification v1.1" (27 Dec 2026). The scoring version label is `EL-PILOT-2.0`. The maths is in `src\PsychomotorTesting.Core\Scoring`. The report code is `src\PsychomotorTesting.Desktop\Views\Preview\ReportScoring.cs`.

## Module measures

| Module | Measure |
| --- | --- |
| Determination Test | On time correct answers / 135 x 100, separately for the Normal, Stress and Recovery phases. Late, wrong and missing answers get no credit. The module score is the average of the three phase scores |
| Signal Detection | d prime = z(hit rate) minus z(false alarm rate). Hit rate = (hits + 0.5) / 41. False alarm rate = (false alarm intervals + 0.5) / 201. Forty targets and 200 other intervals. 36 hits and 4 false alarm intervals give 3.23 |
| Two Hand Coordination | Ten scored runs. Adjusted time T' = T + (cap - T) x E / 100, adjusted error = E. A run that reaches the cap counts as T' = cap and E = 100. Mean adjusted time and mean adjusted error are scored. Trainability (run 1 against run 10, time in percent, error in points) is reported and not graded |
| Time and Movement Anticipation | Median time error (MDT) over 48 trials and median position error (MDD) over the 24 trials of part 2. A component score is the score of the median x valid responses / trials. A component without a valid response scores 0 |
| Cognitrone | Accuracy = (hits + correct rejections) / 200 x 100. A speed remark (mean answer time: up to 2 s very quick, up to 3 good, up to 4 normal, up to 5 slightly delayed, up to 6 delayed, above 6 significantly delayed) is shown only when all 200 items were answered, nothing was omitted or restarted, and accuracy is at least 85 percent for both the match and the non match items. It is a remark and not a grade |

These raw measures are shown in every full assessment report. The combined score needs reference data.

## From measure to score

Each measure is placed against the reference results of the approved profile. Percentile P = 100 x (reference results worse than the candidate + half of the ties) / N. For duration, error and deviation measures lower is better. P is then turned into a score S by straight lines between these points:

| P | 0 | 20 | 35 | 60 | 75 | 90 | 100 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| S | 0 | 60 | 70 | 80 | 85 | 90 | 100 |

P = 50 gives S = 76.00.

Module scores:

1. Determination: average of the Normal, Stress and Recovery scores.
2. Signal Detection: score of d prime.
3. Two Hand: average of the score for mean adjusted time and the score for mean adjusted error.
4. Time and Movement: average of the MDT component and the MDD component.
5. Cognitrone: score of accuracy.

Overall index = average of the five module scores, 20 percent each. There is no partial overall: when one module is missing, incomplete or invalid, the overall index is not available.

## Grades

Values are shown with two decimals (half rounds up). The rounded value is used for the grade. Averages use the unrounded values.

| Score | Grade | Performance |
| --- | --- | --- |
| 90 to 100 | A+ | Excellent |
| 85 to below 90 | A | Very Good |
| 80 to below 85 | B+ | Good |
| 70 to below 80 | B | Average |
| 60 to below 70 | C+ | Below Average |
| below 60 | C | Poor |

A C grade is marked as an area for review. It is not a fitness decision.

## When grades appear

Grades appear only when an approved reference profile matches the session on occupation, input mode (console or keyboard), test form, scoring version, and norm group and version. There is no reference data in the software. With no matching approved profile every report shows the raw results and the grades as "Not available". A practice session and a single module run have no grades.

## Installing reference data

Only after the client has approved the data. Put a file named `reference_results.json` in this folder on the computer:

`%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor\ReferenceData\`

```json
{
  "profile": {
    "version": "reference set 1",
    "normGroup": "Operators",
    "occupation": "Heavy equipment operator",
    "inputMode": "Console",
    "testForm": "ARSL full assessment",
    "scoringVersion": "EL-PILOT-2.0",
    "approved": true,
    "approvedBy": "Name of the approving person"
  },
  "results": {
    "DtNormal":        [ 88.1, 91.4 ],
    "DtStress":        [ 80.2, 84.0 ],
    "DtRecovery":      [ 86.5, 89.9 ],
    "SignalDPrime":    [ 3.2, 3.9 ],
    "TwoHandDuration": [ 31.5, 28.2 ],
    "TwoHandError":    [ 4.2, 3.1 ],
    "ZbaMdt":          [ 0.71, 0.64 ],
    "ZbaMdd":          [ 38.0, 41.5 ],
    "CogAccuracy":     [ 94.5, 96.0 ]
  }
}
```

The example shows two numbers per list to keep it short. Every list needs at least 30 results (a software limit, not from the client document). `inputMode` is `Console` or `Keyboard`. A file with `approved` not true, a different scoring version, test form or input mode, a missing list, a value that is not a number, or too few results is refused and the report says why. A file in the earlier format (without `profile`) is refused.

Do not use the grades for occupational fitness or employment decisions before the client has validated them by occupation, input mode and test version.

## Values that depend on client confirmation

Each is one constant in the code.

| Value | Set to | Document says | Where |
| --- | --- | --- | --- |
| Two Hand time limit per run | 300 s | 90 s (the worked example also uses 90 s) | `Modules\TwoHandReview\Core\Tracking.cs`, `Track.Limit` |
| ZBA timing and position deadlines | 60 s and 60 s | 6 s and 15 s | `Modules\ZbaReview\Trials.cs`, `Limits` |
| ZBA direction score denominator | 24 | 48 | `Core\Scoring\ModuleScoring.cs`, `ZbaScoring.DirectionTrials` |

## Check

Run `dotnet run --project .\tests\ScoringSelfTest` and `dotnet run --project .\tests\ReportScoringSelfTest`. They check the specification examples (d prime 3.23, adjusted time 68.80, P = 50 gives 76.00, 77.00 gives B), the grade edges, the Two Hand and ZBA rules, the Cognitrone speed rules, the reference profile checks and the no partial overall rule.
