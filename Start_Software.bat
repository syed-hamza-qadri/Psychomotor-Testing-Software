@echo off
setlocal
title ARSL Psychomotor Testing
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET SDK was not found. Install the .NET 10 SDK and try again.
  pause
  exit /b 1
)
echo Building. The first time this can take a few minutes.
dotnet build src\PsychomotorTesting.Desktop -c Debug --nologo -v:q
if errorlevel 1 (
  echo.
  echo Build failed. Read the message above, then press any key to close.
  pause
  exit /b 1
)
echo Starting the application.
dotnet run --project src\PsychomotorTesting.Desktop -c Debug --no-build -- --auth-staging
if errorlevel 1 (
  echo.
  echo The application closed with an error. Press any key to close.
  pause
)
endlocal
