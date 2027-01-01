@echo off
REM ##################################################################################
REM Checks the software needed for HoverHere: Git, Unity and its IL2CPP module, Visual Studio C++,
REM Blender and the exporter add-on, KTX-Software, 7-Zip, Python, CMake (README chapters 2 and 3).
REM Usage: 0_Check_Requirements.bat [/nopause]
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\check_requirements.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
