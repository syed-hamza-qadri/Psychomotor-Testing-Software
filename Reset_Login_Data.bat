@echo off
setlocal
title Reset login data (fictional data only)
set "BASE=%LOCALAPPDATA%\EnduraLogics\ARSL-Psychomotor"
set "DATA=%BASE%\AuthStaging-v1"
echo.
echo This moves the old login data to a backup folder. Nothing is deleted.
echo After this, the software asks you to create the first administrator again.
echo.
if not exist "%DATA%" (
  echo No old login data found. Nothing to do.
  pause
  exit /b 0
)
tasklist /FI "IMAGENAME eq PsychomotorTesting.Desktop.exe" 2>nul | find /I "PsychomotorTesting.Desktop.exe" >nul
if not errorlevel 1 (
  echo The software is still open. Close it first, then run this again.
  pause
  exit /b 1
)
choice /M "Move the old login data to a backup now"
if errorlevel 2 (
  echo Cancelled. Nothing changed.
  pause
  exit /b 0
)
for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set "TS=%%i"
move "%DATA%" "%BASE%\AuthStaging-v1_old_%TS%"
if errorlevel 1 (
  echo Move failed. Nothing was deleted. Please send the message above to the project owner.
  pause
  exit /b 1
)
echo.
echo Done. Old data saved as: %BASE%\AuthStaging-v1_old_%TS%
echo Now start the software and use Create first administrator.
pause
