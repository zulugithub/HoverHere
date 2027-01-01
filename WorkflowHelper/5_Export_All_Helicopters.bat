@echo off
REM ##################################################################################
REM Exports the pack of every helicopter in HoverHere-data with Blender (no Blender window needed)
REM and copies the packs into the game (HoverHere\Assets\StreamingAssets\Helicopters\).
REM Usage: 5_Export_All_Helicopters.bat [--only <id> ...] [--report] [--textures original] [--allow-png] [/nocopy] [/nopause]
REM   --only Bell222 BO105  only these helicopters
REM   --report              only check the Blender scenes, export nothing
REM   /nocopy               do not copy the packs into the game
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\export_all_helicopters.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
