# ARSL Psychomotor Testing — Hardware Review v19

Incremental correction to v18: keep the display awake during each integrated module and give the operator a safe way to resume DT after a recoverable interruption.

## Power management
- Windows sometimes sees serial-console input as inactivity, even while a module is presenting stimuli. All five integrated modules now hold a scoped Windows idle-sleep and display-idle request via SetThreadExecutionState. It remains active during instructions, practice, scored trials and pauses, and is cleared when the module exits (including errors). It does not alter the Windows power plan, bypass login/security policies or prevent intentional sleep, lid closure or shutdown.
- Native suspend/resume messages pause active trials across all five modules. Existing loss-of-focus and rendering-gap safeguards are preserved; Cognitrone and ZBA also detect a long UI timing gap. Screen saver and managed lock policies may still run.
- If Windows rejects the request, the module does not start and a themed explanation is shown.

Reference: https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setthreadexecutionstate

## Resume
DT now shows a persistent Session paused screen with Resume, End session and applicable practice controls after a timing gap, focus loss, sleep notification or Ctrl+P. Escape retains the existing confirmation workflow; cancelling leaves the pause screen visible. Resume repeats the interrupted stimulus after controls are released and a short preparation interval. Completed stimuli and their responses are retained; the interrupted exposure and presses are discarded. Pause time is excluded from the logical test clock. Interruption reasons are stored with the review payload. Other modules retain their existing resume or restart-current-run behavior; Two-Hand button wording is clarified. DT audio playback failure remains incomplete rather than fabricating results.

A genuinely interrupted console stream still requires a new physical pre-check; the software never bypasses the capture-fault gate. A closed application or restarted PC cannot restore the in-memory active trial. Prior persisted module results remain available; an interrupted assessment must be reviewed as such. Interruptions should be considered when interpreting scores; occupational norms remain unvalidated.

No changes to test schedules, counts, grade rules, database schema, encryption, firmware or controls. Both DT practice modes still include 18 mixed fast-paced stimuli at 1 s; scored DT remains 1.5 / 1 / 1.5 s, 405 trials.

## Windows acceptance
From PowerShell in Software:
```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\ModuleTests\DtReview.SelfTest
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

1. Set a short Windows idle-display timeout temporarily for testing; start a console module and use only console inputs. Verify display stays on beyond the timeout. Check all five modules. Use `powercfg /requests` in a separate terminal while a module is open (switching focus pauses it); verify the request disappears when leaving the module. Restore original Windows settings.
2. In DT normal and fast practice, press Ctrl+P, wait at least 10 seconds, then click Resume. Verify only the interrupted cue repeats, no countdown includes paused time, and the recorded trial counts remain correct. Repeat within the scored test, including first and last trials and the phase boundary.
3. Alt+Tab away or lock/unlock the PC during each module. Confirm paused screens, no silent completion, no unscored interruption included as a scored response. For Two-Hand resume restarts the current run. For ZBA and Cognitrone confirm the interrupted trial restarts.
4. Disconnect console during a pause; verify Resume does not bypass the failed capture or pre-check. Finish/end the interrupted session, reconnect and recheck.
5. Check Escape, cancellation, skip practice, end reason, report completeness, and keyboard mode. Use fictional data. Verify sleep/wake with the lid open, understanding deliberate sleep and USB disconnection may invalidate the current capture.

Source checks and archive integrity verified in Linux; .NET SDK/WPF runtime and console hardware are unavailable here. Compile, run self-tests and carry out the Windows acceptance procedure before deployment.
