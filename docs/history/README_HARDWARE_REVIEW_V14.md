# ARSL Psychomotor Testing — Hardware Review v14

Incremental engineering review build, not a production or occupational fitness release. No validated norms or approved overall grade are installed. Do not use real candidate data or employment decisions until acceptance.

## Build from the Software folder on Windows PowerShell

Close v13. Back up the existing encrypted database and key envelope before attempting this build. Do not delete or replace the existing database.

```powershell
dotnet restore --locked-mode
dotnet build -c Debug --no-restore
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-auth
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-candidates
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-assessment-review
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --verify-workspace
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
```

The verification modes use isolated temporary fictional data. Workspace verification seeds 10,000 synthetic candidates in one transaction, tests 50-row paging and lookup, wrong recovery key rejection, restoration and existing-profile overwrite refusal. Run each verification separately. Existing module self-tests remain in ModuleTests.

## Changes in this build
- No timed sign-out. Session/assessment grants remain in memory only, revoked at sign-out, account disable, role mismatch, subsequent sign-in or close. Password attempt lockout remains.
- End-session reason shown only on an end confirmation, with predefined reasons and Other. Practice Esc returns to instructions after confirmation. Scored Esc confirms ending the complete assessment; prior module data is retained. On cancellation, most active modules are on a safe paused/restart screen. DT repeats the interrupted exposure and records the interruption. DT is still strict about focus loss/timing faults outside the deliberate confirmation path. Do not interpret interrupted trials as validated fitness data.
- Practice skip is present in full assessment practice stages; opens scored instructions and records the skip. Standalone practice does not show a skip button. Scored stimuli have no practice-skip controls.
- Instruction spacing and text sizing improved; final per-module reference screenshot approval is pending. No scoring model, plan, wave, raw hardware firmware, or rules JSON was changed.
- About details are selectable read-only text and both cards have Copy information actions. Administrator-only modification stays unchanged; manufacturer information remains immutable.
- Candidate/session queries are bounded to 50 records with a 300 ms search debounce; dashboard loads six recent records. Search uses parameterized database queries and indexes for sorting/filtering; contains searches can still scan indexes/tables. Session payloads are loaded on opening a report, not listing sessions.
- Background database reads, assessment writes and backups; password hashing outside global lock with credential recheck. Keyed connections remain short-lived and non-pooled for security and safe backup. SQLCipher connection throughput needs measured Windows profiling.
- New additive index migration history, no destructive schema migration. Original legacy migration code and backup copies retained.
- Bounded diagnostics log under local application data: exception type, operation, HResult, UTC time only; no logged PII, exception messages, secrets, or raw payloads. Unhandled faults are logged, not silently resumed.
- Portable encrypted backup with random 256-bit recovery key; exported DB remains SQLCipher encrypted, the DB key is encrypted with AES-GCM and authenticated against its SHA-256 file digest. No existing profile overwrite. Record recovery key separately. This path needs Windows verification and independent security review.
- Signal scheduling uses absolute 0.5-second deadlines; long lateness pauses and restarts the affected interval, not skipped/shortened stimuli. DT audio preloaded from unchanged WAVs; console fresh/neutral checks no longer allocate full snapshots. USB timing/stimulus onset not physically validated.
- Searchable vector PDF for supported ASCII/English text; non-ASCII/Unicode names or details use existing WPF image page fallback (preserves text appearance but not selectable). Logo embedded; chart for comparable scored two-hand runs. Fictional sample remains isolated. Aggregate CSV exports counts only; no candidate identities, individual scores, dates or raw payloads.
- SDK roll-forward configuration, shared build settings, .gitignore and native binary SHA-256 inventory added. No new third-party dependencies. Actual Git repository/remote not configured.

## Recovery on replacement Windows profile
On the original machine open Settings > Backup & restore > Create portable encrypted backup. Choose new file, record the separately displayed recovery key, then save. Store both separately and securely. Do not send secrets via chat. On a new Windows profile before opening the app normally:
```powershell
dotnet run --project .\PsychomotorTesting.Desktop -c Debug --no-build -- --restore-portable
```
Choose the portable ZIP and enter the recovery key in the dialog. Existing DB/key/sidecars cause a refusal; no live overwrite. After restoration, start with --auth-staging and sign in with restored credentials. Test the recovery on fictional data first. Keep the original backup.

## Windows acceptance checklist
1. Build and run all verification commands; do not use production records.
2. Review About copy and read-only roles; confirm sign-in survives 15+ minutes, logout revokes access, 5 failed passwords still lock the account.
3. For each module in both keyboard and console modes: practice instructions, skip immediately, skip during practice, practice Esc/cancel, exit back to instructions, scored Esc/cancel, scored end with reason, ensure completed prior modules saved. Review practical screen spacing and button positioning.
4. Complete each assessment with known input; verify counts, timings, grades and interruption flags. Measure physical onset, audio and console latency. Confirm 405 DT stimuli (135 per phase, 2/1/2 s), Signal 480 intervals / 40 targets / 20 minutes, 10 two-hand runs, 48 scored ZBA trials and 200 Cognitrone items (80 match / 120 non-match). No model change.
5. Search/paginate candidates and sessions, open a candidate from page 2+, select candidate in Testing, verify report group and count. Save sample PDF and open it, select text and review page breaks. Check non-ASCII name fallback. Check CSV and no overwrite.
6. Create portable backup and test restoration in a separate Windows profile. Verify wrong key and corrupt archive fail, existing profile refused. Verify old same-account backup still works.
7. Disconnect/reconnect console and verify safety; test performance with 10,000 candidates and representative historical assessment payloads; verify no UI freeze while saving, backup or searching.

## Explicit remaining release gates
Linux source/archive checks only: no Windows SDK/WPF runtime here. Compilation and every runtime test above remain unexecuted. Final instruction UI design acceptance, real hardware testing, independent timing and psychometric validation, operational norms/overall grade/re-scoring, full migration of old schema to EF migrations, comprehensive automated GUI/console/load tests, true Unicode searchable PDF, decommissioning standalone/debug code, final security audit, native DLL provenance and vulnerability scan, formal Git release workflow, licensing, Release gate, installer and manuals/client acceptance are not complete. No claim of production readiness. Do not remove existing debug/review protections until authorized.
