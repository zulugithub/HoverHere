@echo off
REM ##################################################################################
REM For the maintainer: publishes helicopter sources and packs on GitHub.
REM   step 1: create_repositories.py - GitHub repositories of HoverHere-data\HoverHere-Heli-* (commit + push master)
REM   step 2: create_releases.py     - releases with the pack zips and the download catalog catalog.xml
REM Every step shows a dry run first and asks before it changes anything. Needs a GitHub token
REM (GITHUB_TOKEN / GH_TOKEN or "gh auth login"). Export the packs first (5_Export_All_Helicopters.bat).
REM Usage: Publish_Helicopters.bat [<id> ...] [/public] [/reposonly] [/releasesonly] [/nopause]
REM   Publish_Helicopters.bat MyHeli /public   only MyHeli, a new repository becomes public
REM ##################################################################################
setlocal
set "NOPAUSE="
for %%A in (%*) do if /i "%%~A"=="/nopause" set "NOPAUSE=1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\publish_helicopters.ps1" %*
set "RC=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RC%
