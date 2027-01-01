# ##################################################################################
# 6_Build_Game.bat: builds the stand-alone Windows game (HoverHere.exe) with Unity in batch mode
# (Assets\Editor\HoverHereBuild.cs). Unity must be closed: a project can only be open once.
# Usage: 6_Build_Game.bat [output folder] [/run] [/development] [/nopause]
# Default output folder: HoverHere\Build\Win (used by the Inno Setup script HelperFiles\InnoSetup\InnoSetup.iss).
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$arguments = Get-HHArguments $args
$run = Test-HHSwitch $arguments '/run'
$development = Test-HHSwitch $arguments '/development'
$folders = @($arguments | Where-Object { $_ -notmatch '^/' })

Write-HHTitle 'HoverHere - build the game (HoverHere.exe)'

$project = Get-HHUnityProject
$uv = Get-HHUnityVersion
if ($folders.Count) { $output = [IO.Path]::GetFullPath([IO.Path]::Combine((Get-Location).Path, [string]$folders[0])) }
else { $output = Join-Path $project 'Build\Win' }
# a trailing backslash would escape the closing quote on the Unity command line
$output = $output.TrimEnd('\')
$exe = Join-Path $output 'HoverHere.exe'
Write-Host "Project:        $project"
Write-Host "Unity version:  $($uv.Version)"
Write-Host "Output:         $exe$(if ($development) { ' (development build)' })"


# ##################################################################################
Write-HHSection 'Checks'
# ##################################################################################
if (Test-HHUnityProjectOpen) {
    Write-HHError 'The project is open in Unity. A project can only be open once:'
    Write-HHInfo 'save your work and close Unity, then run this file again -'
    Write-HHInfo 'or build inside Unity: File > Build Profiles > Windows > Build.'
    exit 1
}
Write-HHOk 'the project is not open in Unity'

$editor = Find-HHUnityEditor $uv.Version
if (-not $editor) {
    Write-HHError "Unity $($uv.Version) is not installed - run 1_Open_Project_In_Unity.bat"
    exit 1
}
Write-HHOk "Unity $($uv.Version) ($editor)"
$il2cpp = Join-Path (Split-Path $editor -Parent) 'Data\PlaybackEngines\windowsstandalonesupport\Variations\win64_player_nondevelopment_il2cpp'
if (-not (Test-Path -LiteralPath $il2cpp)) {
    Write-HHError 'Unity module "Windows Build Support (IL2CPP)" - Unity Hub > Installs > gear icon > Add modules'
    exit 1
}
if (@(Get-HHVisualStudios).Count -eq 0) {
    Write-HHWarn 'Visual Studio with "Desktop development with C++" not found - the IL2CPP build needs it'
}
$dll = Join-Path $project 'Assets\Plugins\x86_64\hoverhere.dll'
if (-not (Test-Path -LiteralPath $dll)) { Write-HHWarn "physics library missing: $dll (7_Build_Physics_DLL.bat)" }

$assets = [IO.Path]::GetFullPath((Join-Path $project 'Assets')).TrimEnd('\') + '\'
if (($output + '\').StartsWith($assets, [StringComparison]::OrdinalIgnoreCase)) {
    Write-HHError 'The output folder must not be inside HoverHere\Assets (Unity would import the build).'
    exit 1
}
if ((Test-Path -LiteralPath $output) -and -not (Test-Path -LiteralPath $exe) -and @(Get-ChildItem -LiteralPath $output -Force).Count) {
    Write-HHError "$output is not empty and holds no HoverHere build - choose an empty or new folder."
    exit 1
}
if (Get-Process -Name HoverHere -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq $exe }) {
    Write-HHError "$exe is running - close the game first."
    exit 1
}

$helis = @(Get-ChildItem -LiteralPath (Get-HHStreamingHelicopters) -Directory -ErrorAction SilentlyContinue |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName "$($_.Name)_pack.xml") } | ForEach-Object { $_.Name })
Write-HHOk "$($helis.Count) built-in helicopter(s): $($helis -join ', ')"
Write-HHInfo 'Other helicopters can be downloaded in the game (4_Copy_Packs_To_Game.bat builds them in).'


# ##################################################################################
Write-HHSection 'Build'
# ##################################################################################
$logs = Join-Path $project 'Logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$log = Join-Path $logs ('build_game_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.log')
$unityArgs = "-batchmode -quit -projectPath `"$project`" -buildTarget Win64 -executeMethod HoverHereBuild.BuildWindows " +
    "-logFile `"$log`" -hhOutput `"$output`""
if ($development) { $unityArgs += ' -hhDevelopment' }
Write-HHInfo "Unity log: $log"
Write-HHInfo 'An IL2CPP build takes several minutes (the first one after opening the project in a new Unity version longer).'

$start = Get-Date
$p = Start-Process -FilePath $editor -ArgumentList $unityArgs -WindowStyle Hidden -PassThru
# Windows PowerShell 5.1 only keeps the exit code when the process handle was read
$null = $p.Handle
$width = 100
try { $width = [Math]::Max(40, [Console]::WindowWidth - 1) } catch { }
# log lines that say nothing about the progress
$noise = '^\s*(WorkingDir:|stderr:|stdout:|ExitCode:|Duration:|##utp:|0x[0-9a-f]+ |\[Licensing::)'
$last = ''
while (-not $p.HasExited) {
    Start-Sleep -Seconds 2
    try {
        $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
        try {
            $fs.Seek([Math]::Max(0, $fs.Length - 4096), 'Begin') | Out-Null
            $tail = (New-Object IO.StreamReader($fs)).ReadToEnd()
            $c = @($tail -split "`r?`n" | Where-Object { $_.Trim() -and $_ -notmatch $noise }) | Select-Object -Last 1
            if ($c) { $last = $c }
        } finally { $fs.Close() }
    } catch { }
    $line = ('  {0:mm\:ss}  {1}' -f ((Get-Date) - $start), ([string]$last).Trim())
    if ($line.Length -gt $width) { $line = $line.Substring(0, $width) }
    Write-Host ("`r" + $line.PadRight($width)) -NoNewline -ForegroundColor DarkGray
}
$p.WaitForExit()
Write-Host ("`r" + ''.PadRight($width)) -NoNewline
Write-Host "`r" -NoNewline
$elapsed = (Get-Date) - $start

$text = ''
if (Test-Path -LiteralPath $log) { $text = Get-Content -LiteralPath $log -Raw }
$result = [regex]::Match($text, '\[HoverHereBuild\] RESULT (\w+)')
if ($p.ExitCode -eq 0 -and $result.Success -and $result.Groups[1].Value -eq 'Succeeded' -and (Test-Path -LiteralPath $exe)) {
    $size = (Get-ChildItem -LiteralPath $output -Recurse -File | Measure-Object Length -Sum).Sum
    Write-HHOk ('built in {0:mm\:ss} min: {1} ({2:N0} MB folder)' -f $elapsed, $exe, ($size / 1MB))
    # a build into an older build folder keeps files deleted from StreamingAssets since then (e.g. helicopters).
    # Only inside the folders of Assets\StreamingAssets: Unity adds own files (UnityServicesProjectConfiguration.json).
    $source = Join-Path $project 'Assets\StreamingAssets'
    $built = Join-Path $output 'HoverHere_Data\StreamingAssets'
    $stale = @()
    $roots = @()
    foreach ($dir in @(Get-ChildItem -LiteralPath $source -Directory -ErrorAction SilentlyContinue)) {
        $b = Join-Path $built $dir.Name
        if (-not (Test-Path -LiteralPath $b)) { continue }
        $roots += $b
        $stale += @(Get-ChildItem -LiteralPath $b -Recurse -File -Force | Where-Object {
            -not (Test-Path -LiteralPath (Join-Path $dir.FullName $_.FullName.Substring($b.Length).TrimStart('\'))) })
    }
    if ($stale.Count) {
        foreach ($s in $stale) { Remove-Item -LiteralPath $s.FullName -Force -ErrorAction SilentlyContinue }
        foreach ($b in $roots) {
            Get-ChildItem -LiteralPath $b -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending |
                Where-Object { -not @(Get-ChildItem -LiteralPath $_.FullName -Force).Count } |
                ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue }
        }
        Write-HHOk "removed $($stale.Count) old file(s) of the previous build from StreamingAssets"
    }
    Write-HHInfo 'To give the game to someone, copy the whole folder (or build an installer with HelperFiles\InnoSetup).'
    if ($run) {
        Write-HHOk 'starting the game'
        Start-Process -FilePath $exe -WorkingDirectory $output
    }
    exit 0
}

Write-HHError ('the build failed after {0:mm\:ss} min (Unity exit code {1})' -f $elapsed, $p.ExitCode)
$patterns = 'error CS\d+|\[HoverHereBuild\] ERROR|Error building Player|BuildFailedException|executeMethod class|' +
    'Aborting batchmode|No valid Unity Editor licen[sc]e|[Ll]icen[sc]e\w*\s.*\b(error|failed|invalid|expired)\b|' +
    'another Unity instance|It looks like another Unity'
$errors = @($text -split "`r?`n" | Where-Object { $_ -match $patterns } | ForEach-Object { $_.Trim() } | Select-Object -Unique)
foreach ($e in @($errors | Select-Object -First 20)) { Write-HHInfo $e }
if ($errors.Count -gt 20) { Write-HHInfo "... $($errors.Count - 20) more" }
if ($result.Success) { Write-HHInfo "build result: $($result.Groups[1].Value)" }
Write-HHInfo "Details: $log"
Write-HHInfo 'Tip: open the project with 1_Open_Project_In_Unity.bat and fix the red errors in the Console first.'
exit 1
