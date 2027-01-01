@echo off
REM ##################################################################################
REM Opens the game's data folder (%USERPROFILE%\AppData\LocalLow\<company>\<product>): settings,
REM saved parameter sets, downloaded helicopters, log files.
REM Usage: 8_Open_Game_Data_Folder.bat [/nopause]
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\open_game_data_folder.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE if not "%RC%"=="0" pause
exit /b %RC%
