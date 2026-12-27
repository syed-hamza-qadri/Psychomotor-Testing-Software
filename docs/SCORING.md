# Scoring

Source: client document "Scoring and Grading Developer Specification v1.3". The scoring version label is `EL-PILOT-3.0`. Every module is scored directly from its own results. There is no reference data, norm table or import. The maths is in `src\PsychomotorTesting.Core\Scoring`. The report code is `src\PsychomotorTesting.Desktop\Views\Preview\ReportScoring.cs`.

## Module scores

| Module | Score |
| --- | --- |
| Determination Test | 405 cues in three phases of 135 (Normal 1.5 s, Stress 1 s, Recovery 1.5 s). Phase score = 100 x on time correct answers / 135. Late, wrong and missing answers get no credit. Module = average of the three phases. 120 of 135 gives 88.89, grade A |
| Signal Detection | 240 intervals of 2.5 s (10 minutes), 40 targets at random places, 200 non targets. H = target intervals with a hit, F = non target intervals with a false alarm (one per interval). Score = clamp(100 x (H / 40 - F / 200), 0, 100). 36 hits and 4 false alarm intervals give 88, grade A. Extra presses are logged |
| Two Hand Coordination | Ten scored runs, 180 s limit each, no checkpoints. T = actual time, E = 100 x time outside the path / T. D is interpolated between T = 20 s (100), 30 (90), 45 (80), 60 (70), 90 (60) and 180 (0). A = clamp(100 - 2 E, 0, 100). Run score = square root of D x A. Module = mean of the ten run scores. A timed out run has D = A = run score = 0 and keeps its measured T and E. Example T = 30 s, E = 10 % gives D 90, A 80, run score 84.85. The mean D, mean A and the module are graded separately |
| Time and Movement Anticipation | Phase 1: 24 time only trials. Phase 2: 24 time and position trials. h = true hidden travel time, r = time from the disappearance to the GREEN press, L = length of the selectable crossing line, x = selected position, x0 = actual crossing position. Time = clamp(100 x (1 - abs(r - h) / h), 0, 100). Direction = clamp(100 x (1 - abs(x - x0) / (0.25 L)), 0, 100). T1, T2 and D2 are the means over exactly 24 trials each, a missing response scores 0. Phase 1 = T1. Phase 2 = (T2 + D2) / 2. Final = (T1 + T2 + 2 x D2) / 4. A true hidden time of 4 s with an estimate of 5 s gives 75. A position error of 5 % of L gives 80. One perfect trial and 23 omissions give 4.17 |
| Cognitrone | 200 items, 80 matches and 120 non matches. Score = 50 x (M / 80 + R / 120), M = correct matches, R = correct rejections. 76 of 80 and 116 of 120 give 95.83. Answering non match every time gives 50 |

Deadlines of ZBA: 60 s after the dot disappears for the time response and 60 s after the position marker appears for the position. Presses while the dot is visible are logged and ignored. Without a time response the trial scores 0 for time and, in phase 2, 0 for direction. Without a position response the direction scores 0 and the time score stays. A trial whose h or L is not above 0 is a technical fault and the module has no result.

Raw measures shown beside the scores: DT counts per phase and extra presses; Signal H, F, misses, extra presses, hit and false alarm rates; Two Hand timeouts and the trainability of run 1 against run 10 (duration improvement only when both runs reached the end, error change in percentage points, mistakes and completion of both runs); ZBA missing responses, early and late counts, median absolute time and position errors, signed time bias; Cognitrone raw accuracy, category rates, errors, omissions, working time and mean decision time.

The Cognitrone speed remark (mean time up to 2 s very quick, up to 3 good, up to 4 normal, up to 5 slightly delayed, up to 6 delayed, above 6 significantly delayed) is shown only when all 200 items were answered, nothing was omitted, no scored exposure was restarted and both categories are at least 85 %. Otherwise the report says it is withheld and why.

## Overall score

Overall = (DT + Signal + Two Hand + ZBA + Cognitrone) / 5. Unrounded module scores are averaged. Values are shown with two decimals (half rounds up) and the rounded value is used for the grade. When a module is missing, incomplete or invalid there is no overall score and no average of four modules. Module 80, 75, 85, 65, 80 gives 77.00, grade B.

| Score | Grade | Performance |
| --- | --- | --- |
| 90 to 100 | A+ | Excellent |
| 85 to below 90 | A | Very Good |
| 80 to below 85 | B+ | Good |
| 70 to below 80 | B | Average |
| 60 to below 70 | C+ | Below Average |
| below 60 | C | Poor |

A component or module with grade C is listed as an area for review. It is not a fitness decision.

## Eligibility

Practice, pauses and the console pre check are not scored. A unit that was interrupted by a technical fault is not scored. Completed data is kept, the assessment resumes under the recovery rules and the interrupted unit is replaced. Incomplete or invalid modules keep their raw results and their grade and the overall score are withheld. Historical raw results are never changed.

## Report

The report shows the grades of the components, modules and overall, the overall percent, the raw measures and timing, the input mode, interruptions and the scoring version. Do not use the grades for occupational fitness or employment decisions before the client has validated them.

## Check

Run `dotnet run --project .\tests\ScoringSelfTest` and `dotnet run --project .\tests\ReportScoringSelfTest`. They check the acceptance examples (88.89, 88, 84.85, 75, 80, 4.17, 95.83, 50, 77.00 B), the grade edges, the module rules, missing and invalid data, and the reading of saved results.
