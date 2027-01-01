@echo off
REM ##################################################################################
REM Creates the sources of a new helicopter in HoverHere-data as a copy of an existing helicopter:
REM HoverHere-Heli-<NewId> with <NewId>.blend, renamed textures, sounds, parameters and a new information file.
REM Without arguments the file asks for the new id, the base helicopter, the name and the author.
REM Usage: 9_New_Helicopter.bat [<NewId> --base <BaseId> [--name "Shown name"] [--author "Author"]] [/nopause]
REM   9_New_Helicopter.bat MyHeli --base Logo600SE_V3 --name "My Heli 600"
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\new_helicopter.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
