# Release and delivery

## What the workflows do

| File in `docs\ci` (copied to `.github\workflows`) | Starts when | Result |
| --- | --- | --- |
| `build-and-test.yml` | every push to main, every pull request, or by hand | Windows build (Debug and Release) and all nine self test programs |
| `release.yml` | a tag like `v1.1.0` is pushed, or by hand from the Actions tab | The same build and tests, then the delivery package |

## Switch the workflows on (once)

A tool cannot write into the `.github` folder, so the two files are in `docs\ci`. Run `docs\ci\Install_Workflows.bat` once. It copies them to `.github\workflows`. Commit and push that folder with the rest.

## The delivery package

The release run makes two files for Windows x64. Both are self contained: the client does not install .NET.

* `ARSL_Psychomotor_Testing_Setup_v<version>.exe`, the setup program (Inno Setup, script `installer\ARSL_Psychomotor.iss`). It installs for the current Windows user without administrator rights, adds a Start menu entry, an optional desktop shortcut and an uninstaller, and offers to start the program. The uninstaller removes the program only. The data folder `%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor` is not touched.
* `ARSL_Psychomotor_Testing_v<version>_win-x64.zip`, the same program as a folder to unzip. Start `PsychomotorTesting.Desktop.exe`.

A Release build opens the encrypted storage and the sign in without any option. `SHA256.txt` holds the hash of both files, so the client can compare it with the downloaded files.

The package check stops the release when the program, `sqlcipher.dll`, `libcrypto-3-x64.dll`, `review-rules.json` or the two audio files are missing, or when a database or key file is inside.

## How to deliver

1. Make the repository private first (Settings, General, Danger Zone, Change visibility). A release of a private repository is visible only to people who have access.
2. Push the commits to main. Open the Actions tab and wait for Build and test to finish green.
3. Check that `Version` in `Directory.Build.props` is the version to deliver. The tag must be `v` plus that version, for example `v1.1.0`. The release run stops when they differ.
4. Create and push the tag: `git tag v1.1.0` then `git push origin v1.1.0`.
5. The Release package run makes a draft release with the setup program, the zip and the hash file. Open Releases, check the files, then publish the draft or download the zip and send it.
6. For a test build without a tag, start Release package by hand from the Actions tab and download the artifact from the finished run.

## Not done

* Code signing (needs a paid certificate). Without it Windows SmartScreen may say unknown publisher when the setup or the program starts. The user can choose More info, then Run anyway.
* The data folder is still named `AuthStaging-v1`. Renaming it would hide the data of existing installations. The screens and reports carry no test or development wording in a Release build.
