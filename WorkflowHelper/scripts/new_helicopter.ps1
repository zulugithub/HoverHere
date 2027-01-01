# ##################################################################################
# 9_New_Helicopter.bat: creates the sources of a new helicopter as a copy of an existing one
# (HelperFiles\HelicopterPack\new_helicopter.py), then optionally exports it into the game and opens it in Blender.
#
# Arguments: [<NewId> --base <BaseId> [--name <shown name>] [--author <author>] [--info <text>]]
#            without arguments the script asks for them
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$arguments = @(Get-HHArguments $args)
$noPause = [bool](@($args | Where-Object { $_ -eq '/nopause' }).Count)

Write-HHTitle 'HoverHere - create a new helicopter'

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

# helicopters that can be copied: HoverHere-Heli-<x>\002_3D_Model\<id>.blend
$bases = @()
foreach ($folder in @(Get-ChildItem -LiteralPath $data -Directory -Filter 'HoverHere-Heli-*')) {
    $info = @(Get-ChildItem -LiteralPath (Join-Path $folder.FullName '005_Parameter') -Filter '*_information_file.xml' -ErrorAction SilentlyContinue)
    $id = if ($info.Count -eq 1) { $info[0].Name -replace '_information_file\.xml$', '' } else { $folder.Name.Substring(15) }
    if ($id -in @('Common', 'TEMPLATE')) { continue }
    if (Test-Path -LiteralPath (Join-Path $folder.FullName "002_3D_Model\$id.blend")) { $bases += $id }
}
if (-not $bases) {
    Write-HHError "no helicopter with a .blend file in $data - run 2_Get_Or_Update_Helicopter_Sources.bat first"
    exit 1
}

$newId = $null
for ($i = 0; $i -lt $arguments.Count; $i++) {
    if ($arguments[$i] -in @('--base', '--name', '--author', '--info', '--data', '--blender', '--game-data')) { $i++ }
    elseif (-not ([string]$arguments[$i]).StartsWith('-')) { $newId = [string]$arguments[$i]; break }
}

function Read-HHBase {
    $default = if ($bases -contains 'Logo600SE_V3') { 'Logo600SE_V3' } else { $bases[0] }
    while ($true) {
        $base = Read-HHAnswer "Copy of which helicopter [$default]"
        if (-not $base) { $base = $default }
        $match = @($bases | Where-Object { $_ -ieq $base })
        if ($match) { return $match[0] }
        Write-HHWarn "$base is not in the list"
    }
}

if (-not $newId -or -not (Test-HHSwitch $arguments '--base')) {
    Write-Host "Sources: $data"
    Write-Host ''
    Write-Host 'The new helicopter starts as a copy of an existing one. Available:'
    Write-Host ('  ' + ($bases -join ', '))
    Write-Host ''
}
if (-not $newId) {
    Write-Host 'The id is used for the file and folder names (letters, digits, _ and -, no spaces), e.g. Align_T-Rex_700X.'
    while ($true) {
        $newId = Read-HHAnswer 'Id of the new helicopter'
        if ($newId -match '^[A-Za-z0-9_\-]+$') { break }
        Write-HHWarn 'only letters A-Z a-z, digits, _ and - please'
    }
    $base = Read-HHBase
    $name = Read-HHAnswer "Name shown in the game [$newId]"
    $author = Read-HHAnswer 'Author [the author of the base helicopter]'
    $arguments = @($newId, '--base', $base)
    if ($name) { $arguments += @('--name', $name) }
    if ($author) { $arguments += @('--author', $author) }
    Write-Host ''
}
elseif (-not (Test-HHSwitch $arguments '--base')) {
    $arguments += @('--base', (Read-HHBase))
    Write-Host ''
}

Write-Host "Blender:  $blender"
Write-Host "Python:   $($python.Label)"
Write-Host ''

$script = Join-Path (Get-HHRepoRoot) 'HelperFiles\HelicopterPack\new_helicopter.py'
& $python.Exe @($python.Args + @($script) + $arguments + @('--data', $data, '--blender', $blender, '--game-data', (Get-HHPersistentDataPath)))
$rc = $LASTEXITCODE
if ($rc -ne 0 -or $noPause -or (Test-HHSwitch $arguments '--dry-run')) { exit $rc }

Write-Host ''
$answer = Read-HHAnswer 'Export the pack now and copy it into the game (takes about a minute)? [y/N]'
if ($answer -match '^(y|yes|j|ja)$') {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'export_all_helicopters.ps1') --only $newId
    if ($LASTEXITCODE -ne 0) { Write-HHWarn 'the export failed - see the messages above' }
}
$blend = Join-Path $data "HoverHere-Heli-$newId\002_3D_Model\$newId.blend"
$answer = Read-HHAnswer 'Open the new .blend file in Blender? [Y/n]'
if ($answer -notmatch '^(n|no|nein)$') {
    Start-Process -FilePath $blender -ArgumentList @("`"$blend`"")
}
exit 0
