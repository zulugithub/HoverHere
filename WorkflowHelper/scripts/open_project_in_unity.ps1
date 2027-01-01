# ##################################################################################
# 1_Open_Project_In_Unity.bat: opens the Unity project HoverHere\ with the right Unity version.
# If that version is missing, Unity Hub is asked to install it (or the download page opens).
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

Write-HHTitle 'HoverHere - open the project in Unity'

$project = Get-HHUnityProject
$uv = Get-HHUnityVersion
Write-Host "Project:        $project"
Write-Host "Unity version:  $($uv.Version)"

# Unity keeps Temp\UnityLockfile locked while the project is open
$lock = Join-Path $project 'Temp\UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    $open = $false
    try { $s = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $s.Close() } catch { $open = $true }
    if ($open) {
        Write-HHWarn 'The project is already open in Unity - switch to the Unity window.'
        exit 0
    }
}

$editor = Find-HHUnityEditor $uv.Version
if ($editor) {
    Write-HHOk "starting $editor"
    Write-HHInfo 'The first start imports all assets and takes a while (10 minutes or more).'
    Start-Process -FilePath $editor -ArgumentList @('-projectPath', "`"$project`"")
    exit 0
}

Write-HHError "Unity $($uv.Version) is not installed."
if ((Find-HHUnityHub) -and $uv.Changeset) {
    Write-HHInfo "Unity Hub opens the installation of $($uv.Version) now. Select the module"
    Write-HHInfo '"Windows Build Support (IL2CPP)", install, then run this file again.'
    Start-Process "unityhub://$($uv.Version)/$($uv.Changeset)"
} else {
    Write-HHInfo 'Install Unity Hub, then run this file again: it asks Unity Hub to install the right version.'
    Start-Process 'https://unity.com/download'
}
exit 1
