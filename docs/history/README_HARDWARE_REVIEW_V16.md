# ARSL Psychomotor Testing — Hardware Review v16

Incremental revision of v15 after operator-reported hardware testing. Continue to use fictional data; this remains an engineering review, not a validated occupational fitness release.

## Changes
- Two-Hand Coordination red cursor diameter reduced from 30 to 25.84 design units (about 14% smaller, 76% of the 34-unit path). Both practice and scored runs use the same display size. Track width, movement speed, error measurement, scoring and run count are unchanged. Previous results retain their original version metadata.
- First physical-console practice for a candidate requires a fresh complete pre-check: press and release all nine controls, verify both joystick ranges, return controls to neutral, acknowledge.
- Subsequent standalone practice for the same candidate in the same authenticated workspace and uninterrupted console connection shows **Start practice** and **Re-check console**. Starting still checks connection freshness, protocol validity, previous control-check evidence, and currently released/centred controls. Re-check is optional and opens fresh diagnostics.
- A different candidate, new full assessment, manual re-check, logout/restart, stale stream, reconnect/port change or protocol error requires new verification. No practice permit is saved in the database. A full assessment always starts with fresh manual diagnostics, even after practice. Keyboard review remains available with its own acknowledgment. During a full assessment each module retains existing console capture/generation checks and no duplicate manual pre-check is imposed between modules.
- Fresh manual checks now clear cumulative pressed/released check evidence, preserving actual held-button state. A stale stream increments the verification generation when it recovers, and a capture fault invalidates previous diagnostics.
- PDF review: sample calculation fields are consistent; the exported sample had a sparse third page. Chart row spacing and interpretation pagination were adjusted in the vector PDF renderer. No report data or grading changed. Test the actual new PDF export on Windows; the Unicode fallback is unchanged. Both attached aggregate CSV files contain only session/module counts; the values are different snapshots, not individual scored results.

## Windows build (PowerShell inside Software)
Back up the encrypted database and key using the existing safe backup procedure before replacing source. Do not erase the existing database.

```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\ModuleTests\ConsoleProtocol.SelfTest
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

## Acceptance checklist
1. Choose candidate A, standalone practice. Complete all controls and joystick pre-check; finish or end a practice module.
2. Return to Testing, choose another practice module with candidate A. Check the console is verified, select Start practice without repeating manual checks. Hold a button or move a joystick before starting: release prompt must prevent start until neutral.
3. Choose optional Re-check console, verify all nine labels reset; completion requires all buttons/pedals and joystick travel again.
4. Select candidate B: fresh pre-check required. Select full assessment for either candidate: fresh pre-check always required, including resetting previously observed controls. Keyboard acknowledgment still available.
5. Disconnect/reconnect or interrupt stream between practices; prior verification is invalidated. Repeat check. Log out and sign back in; no prior practice permit remains.
6. Confirm two-hand cursor size looks correct, and scoring/run results work as before. Re-export sample PDF and check interpretation placement/any page overflow. Review CSV export.
7. Run v15 verification modes, module self-tests and the full existing acceptance checklist before release.

## Verification limits
User reports v15 hardware works. v16 source/XML/JSON/ZIP checks and exported v15 PDF/CSV review were performed in Linux. No Windows .NET SDK, WPF or physical console is available here. The compiled v16 and revised PDF pagination require Windows testing. No changes to scoring calculations, stimulus plans, database schema/security, firmware or keyboard mapping.
