# ARSL Psychomotor Testing — Hardware Review v18

Incremental correction of v17. Both standalone DT practice and guided practice within a full assessment now use the same progression: colour practice (10 cues, 1.5 s), audio self-check, pedal practice (8 cues, 1.5 s), mixed practice (18 cues, 1.5 s), separate fast-paced mixed practice instructions, then fast-paced practice (18 cues, 1 s). All nine controls appear twice in each mixed drill. No separate recovery practice. Standalone completion requires four completed drills and both audio checks; full assessment still supports practice skip. Standalone practice finishes without starting a scored test. Full assessment continues to the existing scored test instructions.

Scored DT remains 135 normal / 135 stress / 135 recovery, intervals 1.5 / 1 / 1.5 s, 9 minutes nominal. ZBA, other modules, firmware, database, security and mappings unchanged. Existing stored results are not rewritten.

## Windows acceptance
From PowerShell in Software:
```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\ModuleTests\DtReview.SelfTest
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

- Select single-module practice, DT. Finish the existing familiarization and normal mixed drill; verify the fast-paced instruction page and 18 mixed cues at one-second intervals. Verify completion is recorded only after the final drill and audio self-check.
- Select full assessment and confirm the same sequence, skip controls, scored test instructions and unchanged scored plan.
- Repeat on keyboard and console. Follow v17 acceptance checks and use fictional data. Windows runtime, C# self-tests and hardware tests remain pending; source and ZIP checks are not substitutes for these.
