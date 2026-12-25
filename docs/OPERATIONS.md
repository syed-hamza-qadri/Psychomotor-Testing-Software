# Operations notes

* Run the program only on the review PC. Use fictional candidate data until the client approves real data.
* Data folder: `%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor\AuthStaging-v1`. Do not move, copy, edit or delete it. The database and its key file belong together.
* Backup: Settings, Backup & restore, Create portable encrypted backup. Keep the recovery key apart from the backup file.
* Restore today is a Debug option only: `--restore-portable`.
* Diagnostic log is in the same local data area. It holds error type and operation only, no personal data.
* A second copy of the program cannot start while the first runs.
* If the console is not detected, check the COM port in the pre check and that the board shows as a USB serial device.
