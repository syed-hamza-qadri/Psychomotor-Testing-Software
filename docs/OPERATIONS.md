# Operations notes

* Run the program only on the review PC. Use fictional candidate data until the client approves real data.
* Data folder: `%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor\AuthStaging-v1`. Do not move, copy, edit or delete it. The database and its key file belong together.
* Backup: Settings, Backup & restore, Create portable encrypted backup. Keep the recovery key apart from the backup file.
* Restore: start the program with `--restore-portable` (Debug and Release). It needs a new application data profile and the recovery key.
* Diagnostic log is in the same local data area. It holds error type and operation only, no personal data.
* A second copy of the program cannot start while the first runs.
* Interrupted sessions: a full assessment that was ended for a break, illness or technical issue, or that stopped because of a power cut or crash, is listed under Session setup, Interrupted sessions. Resume (after the console pre check) continues from the interrupted unit of the same module. It is possible within 24 hours and twice at most. Close as incomplete keeps the completed results and ends the session. Withdrawn, invalid and operator ended sessions cannot be resumed. The reasons and times are printed in the report.
* If the console is not detected, check the COM port in the pre check and that the board shows as a USB serial device.
