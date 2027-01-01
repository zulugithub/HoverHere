@echo off
REM ##################################################################################
REM Copies the exported helicopter packs (HoverHere-data\HoverHere-Heli-*\004_Pack\<id>\) into the game:
REM HoverHere\Assets\StreamingAssets\Helicopters\<id>\. Unity and the next build then use them.
REM Usage: 4_Copy_Packs_To_Game.bat [HoverHere-data folder] [/nopause]
REM ##################################################################################
call "%~dp0..\HelperFiles\HelicopterPack\copy_packed_from_HoverHere_data.bat" %*
exit /b %ERRORLEVEL%
