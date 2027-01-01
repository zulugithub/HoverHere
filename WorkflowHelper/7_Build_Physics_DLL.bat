@echo off
REM ##################################################################################
REM Rebuilds the physics library hoverhere.dll (HoverHerePhysics, C++), runs its unit tests and copies it
REM with the airfoil polars into the Unity project. Regenerates the parameter code if schema\*.yaml changed.
REM Close Unity first: it keeps the loaded DLL locked.
REM Usage: 7_Build_Physics_DLL.bat [/nopause]
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\build_physics_dll.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
