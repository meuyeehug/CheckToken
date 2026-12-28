@echo off
setlocal
cd /d "%~dp0"
echo Build CheckToken with BAZE credits fix...
powershell.exe -NoLogo -NoProfile -File "%~dp0build.ps1" -Test
if errorlevel 1 (
  echo Build or smoke tests failed. Check the messages above.
  pause
  exit /b 1
)
if not exist "%~dp0dist\CheckToken.exe" (
  echo Build output was not found.
  pause
  exit /b 1
)
echo.
echo Build succeeded. Close the previous CheckToken widget before launching the new version.
echo Open dist\CheckToken.exe to launch the updated widget.
explorer.exe "%~dp0dist"
pause
