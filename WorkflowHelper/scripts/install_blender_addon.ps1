# ##################################################################################
# 3_Install_Or_Update_Blender_Addon.bat: installs or updates the exporter add-on "HoverHere Pack"
# (HelperFiles\Blender\io_export_helicopter_pack) in Blender - no zip, no preferences dialog.
#
# Arguments: [path of blender.exe]  this Blender (default: HH_BLENDER, the program that opens
#                                   .blend files, or the newest installed Blender)
#            /all                   every Blender found on this PC
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$interactive = -not (Test-HHSwitch $args '/nopause')
$arguments = Get-HHArguments $args
$all = Test-HHSwitch $arguments '/all'
$explicit = @($arguments | Where-Object { $_ -notmatch '^/' })

Write-HHTitle 'HoverHere - install or update the Blender add-on "HoverHere Pack"'

$source = Get-HHAddonSource
$version = Get-HHAddonVersion $source
Write-Host "Add-on source:  $source (version $version)"

if ($explicit.Count) {
    $blenders = @($explicit | ForEach-Object { Resolve-HHBlenderExe (Resolve-HHEnvTool $_ 'blender.exe') } | Where-Object { $_ })
    if (-not $blenders.Count) { Write-HHError "blender.exe not found: $($explicit -join ' ')"; exit 1 }
} else {
    $blenders = @(Find-HHBlenders)
    if (-not $blenders.Count) {
        Write-HHError 'Blender not found. Install it (https://www.blender.org/download/) or start this file'
        Write-HHInfo 'with the path of blender.exe, or set HH_BLENDER to it.'
        exit 1
    }
    if (-not $all) { $blenders = @($blenders[0]) }
}

# a running Blender saves its preferences when it quits and would forget the update
$running = @(Get-Process blender -ErrorAction SilentlyContinue)
if ($running.Count) {
    Write-HHWarn 'Blender is running. Close it first, otherwise it may undo the update when it quits.'
    if ($interactive) {
        Read-Host '           Close Blender and press Enter (or just press Enter to continue anyway)' | Out-Null
    }
}

$installer = Join-Path $PSScriptRoot 'install_blender_addon.py'
$failed = 0
foreach ($b in $blenders) {
    $bv = Get-HHBlenderVersion $b
    Write-HHSection "Blender $bv ($b)"
    if ($bv -and $bv -lt [version]'4.2') { Write-HHError 'too old: the add-on needs Blender 4.2 or newer'; $failed++; continue }

    $out = @(& $b -b --python-exit-code 1 -P $installer -- $source (Get-HHRepoRoot) 2>&1 | ForEach-Object { [string]$_ })
    $rc = $LASTEXITCODE
    $result = $out | Where-Object { $_ -like 'HH_ADDON_RESULT:*' } | Select-Object -Last 1
    if ($rc -eq 0 -and $result) {
        Write-HHOk ($result -replace '^HH_ADDON_RESULT:\s*', 'add-on ')
        foreach ($l in ($out | Where-Object { $_ -like 'HH_ADDON_GAME:*' })) { Write-HHInfo ($l -replace '^HH_ADDON_GAME:\s*', '"Copy to Game" uses ') }
        foreach ($l in ($out | Where-Object { $_ -like 'HH_ADDON_WARNING:*' })) { Write-HHWarn ($l -replace '^HH_ADDON_WARNING:\s*', '') }
    } else {
        Write-HHError "installation failed (exit code $rc):"
        if (-not $out.Count) { Write-HHInfo "Blender printed nothing - start this file with the path of blender.exe, or set HH_BLENDER to it." }
        foreach ($l in ($out | Select-Object -Last 25)) { Write-HHInfo $l }
        $failed++
    }
}

if ($failed) { exit 1 }
Write-Host ''
Write-Host 'Done. In Blender: 3D view > N > tab "HoverHere", or File > Export > HoverHere Pack.' -ForegroundColor Green
exit 0
