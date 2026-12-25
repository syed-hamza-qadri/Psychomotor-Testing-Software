# ARSL Psychomotor Testing — Hardware Review v11
**Pre-production test build. Not approved for real candidate selection.**

## 1. Build and run
Close the previous app. Extract this archive into a NEW folder. In VS Code, open the **Software** folder, then open PowerShell there:

```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-assessment-review
```

The verification uses temporary fictional records, including encrypted database reopen, crash recovery, backup and export authorization. Close the popup. Run the authenticated app:

```powershell
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

Existing staging accounts and database remain under the same Windows profile. Do not delete the old database or key file. If there is no existing account, create the initial administrator through the app. For in-memory practice only use `--ui-preview` instead. No new NuGet packages were added; the existing locked dependencies and SQLCipher native binaries are retained. The Windows CDC interface must enumerate as a COM port; close Arduino Serial Monitor and previous test apps before opening it here.

## 2. Console connection
Testing → candidate → session mode → Continue to pre-check → Physical console → Refresh ports → select COM port → Connect.
A valid periodic joystick stream is needed for the connected indicator. Press and release all nine buttons/pedals, move each joystick to both extremes, then release. All controls must be checked, joystick range observed, and no unexpected messages received before the session can start. A separate Keyboard review mode remains available; hardware mode never silently falls back to keyboard scoring.

The interface only displays console connection and COM port, not the microcontroller name. The adapter now matches the supplied STM32F401CCU6 Black Pill sketch, EnduraLogics prototype firmware v1.1. The unmodified sketch is included in Firmware for reference only; no reflash is required if this is already installed.
- USB serial, 115200 baud, 8N1, DTR/RTS enabled.
- CRLF/LF terminated ASCII `E,Green,P,123456`, `E,Green,R,145678`, and `J,2048,2070,345678`; device microseconds are parsed as unsigned 32-bit values (including wrap to zero). Exact firmware startup READY/FORMAT lines are recognized. Untimestamped, malformed, unknown or checksum-framed messages are rejected.
- Nine digital mappings match the sketch: Red PB10, Green PA1, Blue PA2, Yellow PA3, White PA4, AudioHigh PA5, AudioLow PA6, PedalL PA7, PedalR PA8. Joystick X PB0, Y PB1; 12-bit ADC, 8-sample average, nominal 100 Hz; firmware uses 10 ms debounce. The code comment mentions an unconnected left pedal; both pedals must physically work to pass the full pre-check.
- Host receipt clock remains the scoring reference pending synchronized physical timing tests. Device timestamps, host tick frequency and a bounded button trace are retained in encrypted module records for timing analysis, along with first/last device joystick timestamps and sample count.
- On stream loss or malformed data during capture, the module is incomplete; previously committed modules remain. Reconnect and repeat the complete pre-check before starting a new session. The firmware does not send a full input-state snapshot or sequence/checksum, so automatic continuation would not safely establish input states. Window-focus/manual pauses remain available without a transport fault.
- Joystick range screening uses 1600/2500 raw boundaries; actual centre calibration happens before each coordination run. These are hardware-review acceptance values, not clinical criteria.

## 3. Module battery and scoring
1. Determination Test: 135 Normal (2 s), 135 Stress (1 s), 135 Recovery (2 s) — 405 stimuli, 11 min 15 s nominal. Existing staged colour/tone/pedal/combined practice, correct, delayed, incorrect, missed, extra presses and timing retained.
2. Signal Detection: 15 practice intervals; **480 scored intervals / 40 targets / 440 distractor intervals / 20 minutes**. One square visible for 1 s, 2.5 s response interval, continuous dot-field. First target at 2.5 s; six subsequent 2.5 s onset gaps, others between 20 and 50 s (necessary to maintain 40 targets over 20 minutes). Variable seed each session. Hits, misses, false alarms, correct inaction, response times. Different frequency from v9; validate with client before production.
3. Two-Hand Coordination: guided practice, 10 scored runs, duration, error duration, excursions, route coverage, comparison to first and previous run. Timed-out or incomplete route is not comparable.
4. Time-Movement Anticipation: six guided examples, 48 scored trials. Preserves compact sinusoidal motion and practice-only orange marker at estimated press position. Median absolute time and spatial deviation.
5. Cognitrone: 2 guided examples, 200 scored items (80 match,120 nonmatch), 10 items only for separate practice mode. Existing provisional grading and speed rules retained, with accuracy safeguards.

**Grading:** module raw metrics are recorded in the database. Cognitrone's existing provisional grade and speed comment are displayed/exported; no invented percentile tables, overall percentage or occupational fitness classifications. The legacy sample report does not establish valid cutoffs. Approval of scoring norms and physical timing remains required.

## 4. Results and recovery
Existing account roles, password hashing, login lockout, session expiry, encrypted SQLite/SQLCipher, DPAPI key envelope, candidate validation and append-only review results carry forward. The app records console vs keyboard input and COM port with each v10 raw result. On restart, previously unfinalized records are marked incomplete; previous committed modules remain. The current unsaved module can be lost in a crash. An expired ordinary login is not silently renewed; sign in again after the battery.

Administrators can print individual review summaries (select Microsoft Print to PDF if installed) or export CSV. These exports are **not encrypted** and require confirmation. CSV uses a new filename and omits CNIC/mobile. Operator can view saved results but not export. These are review reports, not approved client fitness reports.

Administrators can create an encrypted backup through Settings → Backup & restore. The archive contains the encrypted database and protected DPAPI key envelope; it validates copied hashes and checks database integrity first. It is **not portable disaster recovery**: the original Windows user/DPAPI identity is required. For recovery testing only, close all app instances, keep a separate untouched copy of the complete existing storage folder, and test the archive on the original Windows identity using a separate safe test environment. Do not overwrite the working database or delete its key. Cross-account recovery and an atomic restore workflow remain release gates.

## 5. Verification checklist
Run model tests from Software:
```powershell
Get-ChildItem .\ModuleTests -Directory | ForEach-Object {
    dotnet run --project $_.FullName -c Release
    if ($LASTEXITCODE -ne 0) { throw "Module test failed: $($_.Name)" }
}
```

Run `dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-storage`, then `--verify-auth`, `--verify-candidates`, `--verify-assessment-review` separately. Test both sign-in modes, candidate edit permissions, all controls, both joystick directions and centre, every module practice, full battery, candidate exit, cable disconnect/reconnect, report export, backup and reopen. Confirm no plaintext raw files are created unless an administrator explicitly exports a report. Check actual stimulus/audio/USB timing on real hardware. Run package vulnerability check on the Windows machine with network access:
```powershell
dotnet list package --vulnerable --include-transitive
```
 
## 6. Release gates
Source was edited and archive checked on a Linux host without .NET SDK or Windows WPF. A Windows build/run, actual serial compatibility, full battery performance, live input accuracy, latency/jitter, disconnect and battery recovery, complete security review, approved norms/overall grade, portable key recovery, independent user acceptance and signed production installer are not certified. The Release route remains disabled for unvalidated assessment engines. This is the complete **hardware review package**, not a signed or validated production release. Use synthetic data only.
