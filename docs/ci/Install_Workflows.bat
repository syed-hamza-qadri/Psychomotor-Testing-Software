@echo off
setlocal
cd /d "%~dp0\..\.."
if not exist ".github\workflows" mkdir ".github\workflows"
copy /y "docs\ci\build-and-test.yml" ".github\workflows\build-and-test.yml" >nul
copy /y "docs\ci\release.yml" ".github\workflows\release.yml" >nul
echo The two workflow files are now in .github\workflows. Commit and push them.
pause
endlocal
