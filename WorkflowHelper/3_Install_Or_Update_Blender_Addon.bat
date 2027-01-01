@echo off
REM ##################################################################################
REM Installs or updates the Blender add-on "HoverHere Pack" (the helicopter exporter) from
REM HelperFiles\Blender\io_export_helicopter_pack. Run it again after every "git pull".
REM Usage: 3_Install_Or_Update_Blender_Addon.bat ["path\to\blender.exe"] [/all] [/nopause]
REM   /all  install into every Blender found on this PC
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\install_blender_addon.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
