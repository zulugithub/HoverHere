# ##################################################################################
# 5_Export_All_Helicopters.bat: exports the pack of every helicopter in HoverHere-data with
# headless Blender (HelperFiles\HelicopterPack\export_all_packs.py) and copies the packs into the game.
#
# Arguments (passed to export_all_packs.py): --only <id> ... | --report | --textures original | --allow-png
#            /nocopy  do not copy the packs into the game afterwards
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$arguments = Get-HHArguments $args
$noCopy = Test-HHSwitch $arguments '/nocopy'
$passOn = @($arguments | Where-Object { $_ -ne '/nocopy' })
$report = Test-HHSwitch $passOn '--report'

Write-HHTitle 'HoverHere - export all helicopters'

$data = Get-HHDataFolder
if (-not (Test-Path -LiteralPath $data)) {
    Write-HHError "no helicopter sources in $data - run 2_Get_Or_Update_Helicopter_Sources.bat first"
    exit 1
}
$blender = @(Find-HHBlenders) | Select-Object -First 1
if (-not $blender) {
    Write-HHError 'Blender not found (https://www.blender.org/download/ or set HH_BLENDER to blender.exe)'
    exit 1
}
$python = Find-HHPython -AllowBlender -blender $blender
if (-not $python) {
    Write-HHError 'no Python found (neither Python 3 nor the Python of Blender)'
    exit 1
}
$ktx = Find-HHKtx
if ($ktx) { $env:HH_KTX = $ktx }
elseif (-not $report -and -not (Test-HHSwitch $passOn '--allow-png') -and -not ($passOn -contains 'original')) {
    Write-HHWarn 'KTX-Software not found: the export fails (https://github.com/KhronosGroup/KTX-Software/releases),'
    Write-HHInfo 'or start this file with --allow-png (bigger packs, PNG/JPEG textures).'
}

Write-Host "Sources:  $data"
Write-Host "Blender:  $blender"
Write-Host "Python:   $($python.Label)"
Write-Host "KTX:      $(if ($ktx) { $ktx } else { '-' })"
Write-Host ''

$script = Join-Path (Get-HHRepoRoot) 'HelperFiles\HelicopterPack\export_all_packs.py'
& $python.Exe @($python.Args + @($script, '--data', $data, '--blender', $blender) + $passOn)
$rc = $LASTEXITCODE

if ($report) { exit $rc }
if ($noCopy) {
    Write-HHInfo 'not copied into the game (/nocopy) - run 4_Copy_Packs_To_Game.bat later'
    exit $rc
}
if ($rc -ne 0) {
    Write-HHWarn 'some exports failed - the successful ones are copied into the game anyway'
}
Write-Host ''
& cmd /c "`"$(Join-Path (Get-HHRepoRoot) 'HelperFiles\HelicopterPack\copy_packed_from_HoverHere_data.bat')`" `"$data`" /nopause"
if ($LASTEXITCODE -ne 0) { exit 1 }
exit $rc
