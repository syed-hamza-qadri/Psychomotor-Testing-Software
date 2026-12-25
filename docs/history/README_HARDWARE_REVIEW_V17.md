# ARSL Psychomotor Testing — Hardware Review v17

Incremental revision of v16. Use fictional data during engineering acceptance; the assessment is not yet a validated occupational fitness instrument.

## Determination Test
- Standalone practice remains unchanged: 10 colour cues at 1.5 s, audio demonstration/self-check, 8 pedal cues at 1.5 s, and 18 mixed cues at 1.5 s.
- Guided practice in a full assessment adds a separate Fast-paced practice instruction page after the normal combined practice. This stage presents 18 mixed cues (two of each of the nine controls), at intervals of 1.0 s, without repeating individual control practice. It lasts 18 seconds excluding preparation. Skip practice remains available. Practice metrics are separate from scored metrics.
- Scored Normal: 135 cues × 1.5 s = 202.5 s.
- Scored Stress: 135 cues × 1.0 s = 135 s.
- Scored Recovery: 135 cues × 1.5 s = 202.5 s.
- Total: 405 cues, 540 seconds (9 minutes), excluding preparation, instructions and practice. Phase transitions are automatic. Same randomized balanced control pool. Correct/delayed classification now uses the revised stimulus interval; the classification algorithm and provisional grade rules are unchanged. Do not treat results obtained under the older timing as interchangeable with these results.
- Audio files, keyboard and console mappings unchanged. Audio durations are 0.38 s and 0.45 s.

## Time-Movement Anticipation
- Fine marker adjustment: 2 design units per press instead of 5, then continuous motion at 75 units/s after holding for 250 ms. Frame movement is capped at 50 ms of elapsed movement, avoiding jumps following UI stalls.
- Both control directions and the existing confirmation mapping remain unchanged. Practice and scored tests use the same adjustment behavior. The 15-second position response limit, paths, ball speeds, trial counts and scoring are unchanged.

## Windows verification
Back up the encrypted database/key using the existing procedure before updating; do not delete the database.

From PowerShell inside Software:

```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\ModuleTests\DtReview.SelfTest
dotnet run --project .\ModuleTests\ZbaReview.SelfTest
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

1. Standalone DT practice: confirm normal combined practice ends as before.
2. Full assessment: after combined practice, confirm Fast-paced practice instructions appear. Test all nine controls and verify mixed cues at one-second intervals. Confirm practice can be skipped, including this stage.
3. Finish scored DT: confirm 135 observations per phase, 405 overall and nominal nine-minute duration. Confirm practice records are excluded from scored metrics.
4. ZBA: tap each direction once; marker should move only slightly. Hold each direction; movement should be smooth and stop on release. Check both target line orientations, confirm with black button, and verify scored and practice position responses. Test with keyboard and physical console.
5. Repeat v16 pre-check and regression checklist.

Source changes are versioned. Existing records are not rewritten. Other modules, database schema, encryption, firmware and report layout are unchanged. Source and archive checks performed in Linux; Windows WPF build, .NET self-tests and physical console acceptance still need to be run.
