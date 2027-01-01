# ##################################################################################
# 8_Open_Game_Data_Folder.bat: opens the game's data folder (Application.persistentDataPath) in the
# Explorer: settings, saved parameter sets, downloaded helicopters (Helicopters\), log files.
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$folder = Get-HHPersistentDataPath
Write-HHTitle 'HoverHere - open the game data folder'
Write-Host "Folder: $folder"
if (-not (Test-Path -LiteralPath $folder)) {
    Write-HHWarn 'The folder does not exist yet: start the game once on this PC (editor or build).'
    exit 1
}
Write-HHInfo 'Helicopters\   downloaded helicopters'
Write-HHInfo 'Resources\SavedHelicopterAndTransmitterParametersets\   your saved settings'
Start-Process -FilePath 'explorer.exe' -ArgumentList "`"$folder`""
exit 0
