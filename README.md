# ARSL Psychomotor Testing

Windows desktop application (WPF, .NET 10) for the five psychomotor modules: DT, SIGNAL, 2HAND, ZBA and COG. It runs with a USB response console or with the keyboard. This is a hardware review build. Results are descriptive only and must not be used for fitness or employment decisions.

## Folders

| Folder | Content |
| --- | --- |
| `src\PsychomotorTesting.Desktop` | WPF application: sign in, workspace, five modules, console link, reports |
| `src\PsychomotorTesting.Infrastructure` | Encrypted database, accounts, candidates, assessment records, backup and recovery, native SQLCipher files |
| `src\PsychomotorTesting.Core` | Scoring maths (direct module scores, overall score, grade bands) and joystick direction text. No screen code |
| `src\PsychomotorTesting.Application` | Reserved layer, no code yet |
| `tests` | Nine self test programs for module rules, scoring and the console protocol |
| `installer` | Inno Setup script for the setup program, built by the release workflow (`docs\RELEASE.md`) |
| `firmware\black_pill_code` | Black Pill console firmware sketch (Arduino IDE with STM32duino) |
| `docs` | `PROJECT_DECISIONS.md` (decisions up to v14), `NATIVE_DEPENDENCIES.md`, and `history` with all version notes v11 to v20 and the workspace, candidate, sign in and preview notes. Decisions from v15 to v20 are recorded there |

## Build and run (Windows x64, .NET 10 SDK)

One click: double click `Start_Software.bat`. It builds and starts the application with `--auth-staging`. If the build fails the window stays open so the message can be read.

Login accounts are kept on each computer (in `%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor\AuthStaging-v1`), not in this folder. If you cannot sign in because the accounts belong to another computer or an older build, close the software and double click `Reset_Login_Data.bat`. It moves the old login data to a backup folder (nothing is deleted). Then start the software and use Create first administrator.

By hand:

Open PowerShell in this folder.

```powershell
dotnet restore --locked-mode
dotnet build -c Debug
dotnet run --project .\src\PsychomotorTesting.Desktop -c Debug -- --auth-staging
```

First start: choose Create first administrator. There is no default password. Use fictional records only.

## More documents

* `docs\ARCHITECTURE.md` layout and data flow
* `docs\FIRMWARE.md` board, pins and serial lines
* `docs\TESTING.md` what the self tests cover
* `docs\SCORING.md` module scores, grades and the report (scoring version EL-PILOT-3.0, no reference data)
* `docs\RELEASE.md` GitHub workflows, delivery package and how to release
* `docs\OPERATIONS.md` data folder, backup, restore, interrupted sessions
* `docs\PROJECT_DECISIONS.md`, `docs\history` decisions and version notes

## Self tests

```powershell
dotnet run --project .\tests\DtReview.SelfTest
dotnet run --project .\tests\SignalReview.SelfTest
dotnet run --project .\tests\TwoHandReview.SelfTest
dotnet run --project .\tests\ZbaReview.SelfTest
dotnet run --project .\tests\CogReview.SelfTest
dotnet run --project .\tests\ConsoleProtocol.SelfTest
dotnet run --project .\tests\ScoringSelfTest
dotnet run --project .\tests\ReportScoringSelfTest
dotnet run --project .\tests\ReportPdfSelfTest
```

## Debug options

Added after `--` on the run command. The verify options and `--ui-preview` exist in Debug builds only. A Release build opens the encrypted storage and signs in without any option, and `--restore-portable` works in Release too. In Debug, `--auth-staging` is needed to open the storage.

| Option | Purpose |
| --- | --- |
| `--auth-staging` | Normal start with the encrypted local database |
| `--verify-auth`, `--verify-candidates`, `--verify-assessment-review`, `--verify-workspace`, `--verify-storage` | Temporary database checks, nothing real is touched |
| `--restore-portable` | Restore a portable backup into a new empty profile |
| `--ui-preview` | Layout preview with fictional data |

## Data

Database and key are stored under `%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor\AuthStaging-v1`. The key is protected by Windows for the current user. Do not move, copy, edit or delete this folder. The program creates the key and database on the very first start only. If only one of the two exists it stops and does not create a replacement. In Settings, Backup & restore, choose Create portable encrypted backup to get a backup with a recovery key. Keep that key apart from the backup file.

## Version

Build version is 1.1.0 (`Directory.Build.props`). Version 1.0.0 was the first version delivered to the client. The same number is also typed separately in the About page, the report record and the splash screen; these are not linked to the build version yet.
