@echo off
REM ##################################################################################
REM Copies the exported helicopter packs HoverHere-data\HoverHere-Heli-<repo>\004_Pack\<id>\ into the game's built-in pack
REM folder HoverHere\Assets\StreamingAssets\Helicopters\<id>\ (git-ignored), HELICOPTER_PACK_SPEC.md chapters 3 and 10.
REM Every pack folder is mirrored: files of an older export that the new export no longer has (renamed setup textures,
REM sounds, ...) are deleted. Unity's .meta files in the destination are kept.
REM
REM Usage: copy_packed_from_HoverHere_data.bat [HoverHere-data folder] [/nopause]
REM        default: the environment variable HH_DATA, else HoverHere-data next to the repository folder
REM ##################################################################################
setlocal EnableExtensions

REM pack ids that are not copied (unfinished helicopters), separated by spaces, e.g. set "EXCLUDE_IDS=MyHeli_500"
set "EXCLUDE_IDS="

for %%I in ("%~dp0..\..") do set "REPO=%%~fI"
set "SOURCE=%REPO%\..\HoverHere-data"
if defined HH_DATA set "SOURCE=%HH_DATA%"
set "DEST=%REPO%\HoverHere\Assets\StreamingAssets\Helicopters"
set "PAUSE_AT_END=1"

:parse_arguments
if "%~1"=="" goto arguments_done
if /i "%~1"=="/nopause" (
    set "PAUSE_AT_END=0"
) else (
    set "SOURCE=%~1"
)
shift
goto parse_arguments
:arguments_done
for %%I in ("%SOURCE%") do set "SOURCE=%%~fI"

echo ==========================================
echo Copying helicopter packs from HoverHere-data
echo ==========================================
echo Source:      %SOURCE%
echo Destination: %DEST%
echo Excluded:    %EXCLUDE_IDS%
echo.

if not exist "%SOURCE%\" (
    echo ERROR: source folder not found
    set "FAILED=1"
    goto finish
)
if not exist "%REPO%\HoverHere\Assets\StreamingAssets\" (
    echo ERROR: %REPO%\HoverHere\Assets\StreamingAssets not found
    set "FAILED=1"
    goto finish
)
if not exist "%DEST%\" mkdir "%DEST%"

set /a COPIED=0
set /a FAILED=0
for /d %%H in ("%SOURCE%\HoverHere-Heli-*") do (
    if /i not "%%~nxH"=="HoverHere-Heli-Common" if /i not "%%~nxH"=="HoverHere-Heli-TEMPLATE" (
        if exist "%%~fH\004_Pack\" (
            for /d %%P in ("%%~fH\004_Pack\*") do call :copy_pack "%%~fP" "%%~nxP"
        )
    )
)

echo.
echo ==========================================
echo %COPIED% packs copied, %FAILED% failed
echo ==========================================

:finish
if "%PAUSE_AT_END%"=="1" pause
if not "%FAILED%"=="0" exit /b 1
exit /b 0


REM ##################################################################################
REM %1 pack folder, %2 pack id
REM ##################################################################################
:copy_pack
for %%X in (%EXCLUDE_IDS%) do (
    if /i "%~2"=="%%X" (
        echo Skipped %~2: excluded
        exit /b 0
    )
)
if not exist "%~1\%~2_pack.xml" (
    echo Skipped %~1: no %~2_pack.xml
    exit /b 0
)
echo.
echo Copying %~2 ...
robocopy "%~1" "%DEST%\%~2" /MIR /XF *.meta /COPY:DAT /DCOPY:DAT /R:2 /W:2 /NJH /NJS /NDL /NP
if errorlevel 8 (
    echo ERROR copying %~2
    set /a FAILED+=1
) else (
    set /a COPIED+=1
)
exit /b 0