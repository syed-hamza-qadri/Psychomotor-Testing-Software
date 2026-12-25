# ARSL Psychomotor Testing — Hardware Review v20

Incremental revision of v19. USB recovery is now operator-controlled and preserves the active assessment. This is still an engineering review; use fictional data.

## USB disconnect and resume
- All five integrated modules automatically pause when the physical console stream is disconnected or invalid. A shared recovery dialog waits for the console, shows its status and COM port, and allows the operator to resume after verification. The reader automatically retries the selected COM port. If Windows changes the port, refresh and select the replacement port in the dialog.
- Because the supplied prototype firmware sends button edges rather than a complete current button-state bitmap, the post-reconnect verification deliberately requires press/release of all nine controls, both joystick ranges and return to neutral. Raw verification packets are not delivered to the running test or included as scored responses. The resume gate checks connection generation, stream validity and neutral controls again under the serial lock at the moment of confirmation.
- Resume never occurs automatically. DT repeats its interrupted stimulus with paused time excluded; Signal Detection repeats the interrupted interval; Cognitrone repeats an unanswered item or advances from completed feedback; ZBA repeats the interrupted trial or proceeds after completed feedback; Two-Hand restarts the interrupted run with new centre calibration. Completed trials/runs and prior module rows remain intact. When disconnected on instructions or between runs, return to that screen. The full assessment retains its sequence; if a connection changes between modules, the operator is prompted to verify it again.
- Capture interruption and recovery events, generation, COM port and trace offsets are saved in the existing record payload. The firmware's device clock is not synchronized to the PC; a USB reset may reset its clock. Treat interrupted results as provisional; no occupational grading validation is claimed. Capture fault is cleared only after successful operator verification, and failure to verify or choosing End session marks the assessment incomplete.
- The application must remain open. This change is not crash/reboot checkpoint recovery.

## Power
The Windows keep-awake request is now held by the complete assessment workflow, covering single-module practice and the full assessment from launch through instructions, inter-module breaks, scoring, recovery dialog and completion. Windows normal idle-display and idle-sleep behaviour is restored when leaving the workflow. No global power-plan change; intentional sleep, forced shutdown and managed lock policies are not overridden.

## Windows acceptance (PowerShell inside Software)
```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\ModuleTests\ConsoleProtocol.SelfTest
dotnet run --project .\ModuleTests\DtReview.SelfTest
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

1. Single-module physical practice: unplug USB during each of the five modules. Confirm pause and automatic recovery popup, and wait with cable out. No trial progresses. Resume must be disabled until reconnection and all controls verified.
2. Reconnect same port, press/release nine controls, move both axes through both extremes and centre. Click Resume. Verify appropriate restart point, prior recorded results, and no diagnostic input scored. Repeat during an audio/pedal instruction or between runs. Test a different COM port via Refresh ports and Connect.
3. Repeat unplug during recovery (including after ready, before clicking Resume). Previous connection verification must reset; no bypass via a held button or off-centre joystick. End with reason and confirm incomplete records.
4. In a full assessment, reconnect during a module and complete it; verify subsequent modules start with the new verified generation. Disconnect between modules and confirm recoverable verification without losing completed modules.
5. Temporarily configure a short Windows display/idle timeout and use only console input during practice/full assessment. Wait past the timeout on a recovery or inter-module screen. The display should stay awake; verify `powercfg /requests`, then exit and ensure the request is released. Restore original Windows settings.
6. Repeat v19 pause/keyboard tests and score/export regression. Existing DT intervals (1.5/1/1.5 seconds), practice, ZBA motion/paths, all trial counts, score formulas, database schema, encryption and firmware unchanged.

Source/static and ZIP checks are performed in Linux; the Windows WPF build, C# self-tests, USB hardware reconnect and power acceptance need to be performed on the assessment PC.
