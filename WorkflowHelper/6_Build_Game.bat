@echo off
REM ##################################################################################
REM Builds the stand-alone game HoverHere.exe with Unity in batch mode (no Unity window).
REM Close Unity first: a project can only be open once.
REM Usage: 6_Build_Game.bat [output folder] [/run] [/development] [/nopause]
REM   output folder   default HoverHere\Build\Win
REM   /run            start the game after a successful build
REM   /development    development build (profiler, script debugging)
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\build_game.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
