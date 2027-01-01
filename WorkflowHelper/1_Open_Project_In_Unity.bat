@echo off
REM ##################################################################################
REM Opens the Unity project HoverHere\ with the Unity version it needs
REM (asks Unity Hub to install that version if it is missing).
REM Usage: 1_Open_Project_In_Unity.bat [/nopause]
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\open_project_in_unity.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE if not "%RC%"=="0" pause
exit /b %RC%
