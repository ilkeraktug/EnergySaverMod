@echo off
rem Builds the mod, starts RimWorld 1.7 with the test profile and opens a demo map:
rem powered work tables with bills, research benches with a multi-analyzer and colonists to use them.
rem The game stays open. Steam must be running. Your own saves and mod list are not touched.
setlocal
set "BASH=%ProgramFiles%\Git\bin\bash.exe"
if not exist "%BASH%" (
  echo Git Bash not found at "%BASH%".
  pause
  exit /b 1
)
"%BASH%" "%~dp0run-tests.sh" --keep-open demo.
echo.
echo The demo map is open in RimWorld. Close the game when you are done.
pause
