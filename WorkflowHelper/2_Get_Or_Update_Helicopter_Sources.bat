@echo off
REM ##################################################################################
REM Clones or updates all helicopter source repositories (HoverHere-Heli-*) from GitHub into the
REM folder HoverHere-data next to this repository (or HH_DATA). New helicopters are found automatically.
REM Usage: 2_Get_Or_Update_Helicopter_Sources.bat [names ...] [/psd] [/nopause]
REM   names  only these helicopters, e.g. AH56_Cheyenne Bell222
REM   /psd   also unpack the Photoshop archives *.psd.7z (needs 7-Zip)
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\get_helicopter_sources.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
