# ##################################################################################
# Shared helpers of the WorkflowHelper scripts (dot-sourced: . "$PSScriptRoot\hh_common.ps1").
# Windows PowerShell 5.1 compatible, ASCII only (5.1 reads files without BOM as ANSI).
#
# Folder layout (README chapter 7.2): <root>\<game repository>\WorkflowHelper\...
#                                     <root>\HoverHere-data\HoverHere-Heli-<Name>\...
# Environment overrides: HH_DATA (HoverHere-data folder), HH_BLENDER (blender.exe or its folder),
# HH_KTX (ktx.exe or its folder), HH_UNITY (Unity.exe), HH_GITHUB_OWNER (default zulugithub),
# HTTPS_PROXY (proxy for the GitHub API).
# ##################################################################################
Set-StrictMode -Version 2.0
# not 'Stop': Windows PowerShell 5.1 turns every stderr line of git/Blender into a terminating error then
$ErrorActionPreference = 'Continue'

$script:HHRepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$script:HHAddonModule = 'io_export_helicopter_pack'


# ##################################################################################
# output
# ##################################################################################
function Write-HHTitle([string]$text) {
    Write-Host ''
    Write-Host ('=' * 78) -ForegroundColor Cyan
    Write-Host $text -ForegroundColor Cyan
    Write-Host ('=' * 78) -ForegroundColor Cyan
}
function Write-HHSection([string]$text) { Write-Host ''; Write-Host $text -ForegroundColor White }
function Write-HHOk([string]$text)    { Write-Host '  [ OK ]   ' -ForegroundColor Green -NoNewline; Write-Host $text }
function Write-HHWarn([string]$text)  { Write-Host '  [WARN]   ' -ForegroundColor Yellow -NoNewline; Write-Host $text }
function Write-HHError([string]$text) { Write-Host '  [MISS]   ' -ForegroundColor Red -NoNewline; Write-Host $text }
function Write-HHInfo([string]$text)  { Write-Host "           $text" -ForegroundColor Gray }

# removes the launcher switches (/nopause) from the script arguments
function Get-HHArguments([object[]]$arguments) {
    return @($arguments | Where-Object { $_ -ne $null -and $_ -notmatch '^/nopause$' })
}
function Test-HHSwitch([object[]]$arguments, [string]$name) {
    return [bool](@($arguments | Where-Object { $_ -eq $name }).Count)
}
# Read-Host without surrounding blanks; stops the script at the end of the input (no endless question loops)
function Read-HHAnswer([string]$prompt) {
    $answer = Read-Host $prompt
    if ($null -eq $answer) { Write-HHError 'no input'; exit 1 }
    return $answer.Trim()
}


# ##################################################################################
# folders of the repository
# ##################################################################################
function Get-HHRepoRoot { return $script:HHRepoRoot }
function Get-HHUnityProject { return (Join-Path $script:HHRepoRoot 'HoverHere') }
function Get-HHDataFolder {
    if ($env:HH_DATA) { return [IO.Path]::GetFullPath($env:HH_DATA) }
    return [IO.Path]::GetFullPath((Join-Path (Split-Path $script:HHRepoRoot -Parent) 'HoverHere-data'))
}
function Get-HHStreamingHelicopters { return (Join-Path (Get-HHUnityProject) 'Assets\StreamingAssets\Helicopters') }
function Get-HHAddonSource { return (Join-Path $script:HHRepoRoot "HelperFiles\Blender\$script:HHAddonModule") }

# version of an add-on folder from "version": (0, 6, 2) in its __init__.py, $null if missing
function Get-HHAddonVersion([string]$folder) {
    $init = Join-Path $folder '__init__.py'
    if (-not (Test-Path -LiteralPath $init)) { return $null }
    $m = Select-String -LiteralPath $init -Pattern '"version"\s*:\s*\((\d+)\s*,\s*(\d+)\s*,\s*(\d+)\)' | Select-Object -First 1
    if (-not $m) { return $null }
    $g = $m.Matches[0].Groups
    return [version]("{0}.{1}.{2}" -f $g[1].Value, $g[2].Value, $g[3].Value)
}

# Unity version of the project: @{ Version = '6000.5.6f1'; Changeset = '0e0577a1a2ac' }
function Get-HHUnityVersion {
    $file = Join-Path (Get-HHUnityProject) 'ProjectSettings\ProjectVersion.txt'
    $text = Get-Content -LiteralPath $file -Raw
    $m = [regex]::Match($text, 'm_EditorVersionWithRevision:\s*(\S+)\s*\((\w+)\)')
    if ($m.Success) { return @{ Version = $m.Groups[1].Value; Changeset = $m.Groups[2].Value } }
    $m = [regex]::Match($text, 'm_EditorVersion:\s*(\S+)')
    return @{ Version = $m.Groups[1].Value; Changeset = '' }
}

# Application.persistentDataPath of the game (company and product name from ProjectSettings.asset)
function Get-HHPersistentDataPath {
    $file = Join-Path (Get-HHUnityProject) 'ProjectSettings\ProjectSettings.asset'
    $text = Get-Content -LiteralPath $file -Raw
    $company = [regex]::Match($text, '(?m)^\s*companyName:\s*(.+?)\s*$').Groups[1].Value
    $product = [regex]::Match($text, '(?m)^\s*productName:\s*(.+?)\s*$').Groups[1].Value
    return (Join-Path $env:USERPROFILE "AppData\LocalLow\$company\$product")
}


# ##################################################################################
# programs
# ##################################################################################
function Get-HHCommandPath([string]$name) {
    $c = Get-Command $name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($c) { return $c.Source }
    return $null
}

# a path from an environment variable: the file itself or <folder>\<exe>
function Resolve-HHEnvTool([string]$value, [string]$exe) {
    if (-not $value) { return $null }
    if (Test-Path -LiteralPath $value -PathType Leaf) { return (Resolve-Path -LiteralPath $value).Path }
    $p = Join-Path $value $exe
    if (Test-Path -LiteralPath $p -PathType Leaf) { return (Resolve-Path -LiteralPath $p).Path }
    return $null
}

function Find-HHGit { return (Get-HHCommandPath 'git.exe') }

function Find-HH7Zip {
    foreach ($c in @((Get-HHCommandPath '7z.exe'), "$env:ProgramFiles\7-Zip\7z.exe", "${env:ProgramFiles(x86)}\7-Zip\7z.exe")) {
        if ($c -and (Test-Path -LiteralPath $c)) { return $c }
    }
    return $null
}

function Find-HHKtx {
    foreach ($c in @((Resolve-HHEnvTool $env:HH_KTX 'ktx.exe'), (Get-HHCommandPath 'ktx.exe'), "$env:ProgramFiles\KTX-Software\bin\ktx.exe")) {
        if ($c -and (Test-Path -LiteralPath $c)) { return $c }
    }
    return $null
}

function Find-HHUnityHub {
    foreach ($c in @("$env:ProgramFiles\Unity Hub\Unity Hub.exe", "${env:ProgramFiles(x86)}\Unity Hub\Unity Hub.exe")) {
        if (Test-Path -LiteralPath $c) { return $c }
    }
    return $null
}

# Unity.exe of the given version: HH_UNITY, the Hub's default and secondary install folder
function Find-HHUnityEditor([string]$version) {
    if ($env:HH_UNITY -and (Test-Path -LiteralPath $env:HH_UNITY)) { return $env:HH_UNITY }
    $roots = @("$env:ProgramFiles\Unity\Hub\Editor")
    $secondary = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
    if (Test-Path -LiteralPath $secondary) {
        try { $s = (Get-Content -LiteralPath $secondary -Raw | ConvertFrom-Json); if ($s) { $roots += [string]$s } } catch { }
    }
    foreach ($r in $roots) {
        $c = Join-Path $r "$version\Editor\Unity.exe"
        if (Test-Path -LiteralPath $c) { return $c }
    }
    return $null
}

# true while a Unity editor has the project open (it keeps Temp\UnityLockfile locked)
function Test-HHUnityProjectOpen {
    $lock = Join-Path (Get-HHUnityProject) 'Temp\UnityLockfile'
    if (-not (Test-Path -LiteralPath $lock)) { return $false }
    try { $s = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $s.Close(); return $false } catch { return $true }
}

# Visual Studio installations with the C++ workload (vswhere); callers wrap the result in @()
function Get-HHVisualStudios {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (-not (Test-Path -LiteralPath $vswhere)) { return @() }
    try {
        # ConvertFrom-Json of Windows PowerShell 5.1 returns a JSON array as one object: unroll it
        return @(& $vswhere -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -format json 2>$null |
            Out-String | ConvertFrom-Json | ForEach-Object { $_ })
    } catch { return @() }
}

# cmake.exe: HH_CMAKE, PATH, the CMake bundled with Visual Studio (newest first)
function Find-HHCMake {
    $c = Resolve-HHEnvTool $env:HH_CMAKE 'cmake.exe'
    if ($c) { return $c }
    $c = Get-HHCommandPath 'cmake.exe'
    if ($c) { return $c }
    $vs = @(Get-HHVisualStudios) | Sort-Object { [version]$_.installationVersion } -Descending
    foreach ($v in $vs) {
        $c = Join-Path $v.installationPath 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
        if (Test-Path -LiteralPath $c) { return $c }
    }
    return $null
}

# Blender version of a blender.exe: the "<major>.<minor>" folder next to it
function Get-HHBlenderVersion([string]$exe) {
    if (-not $exe) { return $null }
    $dir = Split-Path $exe -Parent
    $v = Get-ChildItem -LiteralPath $dir -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^\d+\.\d+$' } | ForEach-Object { [version]$_.Name } |
        Sort-Object -Descending | Select-Object -First 1
    return $v
}

# blender.exe of the program that opens .blend files (double-click in the Explorer)
function Get-HHBlenderFromFileAssociation {
    foreach ($root in @('HKCU:\Software\Classes', 'Registry::HKEY_CLASSES_ROOT')) {
        try {
            $progid = (Get-ItemProperty -LiteralPath "$root\.blend" -ErrorAction Stop).'(default)'
            if (-not $progid) { continue }
            $cmd = (Get-ItemProperty -LiteralPath "$root\$progid\shell\open\command" -ErrorAction Stop).'(default)'
            $m = [regex]::Match([string]$cmd, '^\s*"([^"]+\.exe)"|^\s*(\S+\.exe)')
            $exe = if ($m.Groups[1].Success) { $m.Groups[1].Value } else { $m.Groups[2].Value }
            if ($exe -and (Test-Path -LiteralPath $exe)) { return $exe }
        } catch { }
    }
    return $null
}

# blender.exe for a Blender program path: blender-launcher.exe (the file association of the installer version) starts
# blender.exe detached and returns at once without output, so command line runs need blender.exe next to it
function Resolve-HHBlenderExe([string]$path) {
    if (-not $path) { return $null }
    if ((Split-Path $path -Leaf) -ine 'blender.exe') {
        $exe = Join-Path (Split-Path $path -Parent) 'blender.exe'
        if (Test-Path -LiteralPath $exe -PathType Leaf) { return $exe }
    }
    return $path
}

# all Blender installations found, the preferred one first:
# HH_BLENDER, the .blend file association, PATH, the newest in "Program Files\Blender Foundation", Steam
function Find-HHBlenders {
    $found = New-Object System.Collections.Generic.List[string]
    $add = {
        param($p)
        $p = Resolve-HHBlenderExe $p
        if ($p -and (Test-Path -LiteralPath $p -PathType Leaf)) {
            $full = (Resolve-Path -LiteralPath $p).Path
            if (-not ($found | Where-Object { $_ -ieq $full })) { $found.Add($full) }
        }
    }
    & $add (Resolve-HHEnvTool $env:HH_BLENDER 'blender.exe')
    & $add (Get-HHBlenderFromFileAssociation)
    & $add (Get-HHCommandPath 'blender.exe')
    $pf = Get-ChildItem -LiteralPath "$env:ProgramFiles\Blender Foundation" -Directory -ErrorAction SilentlyContinue |
        ForEach-Object { Join-Path $_.FullName 'blender.exe' } | Where-Object { Test-Path -LiteralPath $_ } |
        Sort-Object { Get-HHBlenderVersion $_ } -Descending
    foreach ($p in @($pf)) { & $add $p }
    & $add "${env:ProgramFiles(x86)}\Steam\steamapps\common\Blender\blender.exe"
    # a running (e.g. portable) Blender
    foreach ($p in @(Get-Process blender -ErrorAction SilentlyContinue)) {
        try { & $add $p.Path } catch { }
    }
    # callers wrap the result in @()
    return $found.ToArray()
}

# Python for the helper scripts: @{ Exe = ...; Args = @(...); Label = ... } or $null.
# -AllowBlender: Blender's own Python (no extra packages) if no other Python exists.
function Find-HHPython([switch]$AllowBlender, [string]$blender) {
    $candidates = @()
    $py = Get-HHCommandPath 'py.exe'
    if ($py) { $candidates += , @($py, @('-3')) }
    $python = Get-HHCommandPath 'python.exe'
    if ($python -and $python -notmatch '\\WindowsApps\\') { $candidates += , @($python, @()) }
    foreach ($c in $candidates) {
        try {
            # no double quotes in arguments of native programs: Windows PowerShell 5.1 drops them
            $out = & $c[0] @($c[1] + @('-c', "import sys; print('%d.%d.%d' % sys.version_info[:3])")) 2>$null
            $text = ([string]($out | Select-Object -Last 1)).Trim()
            if ($LASTEXITCODE -eq 0 -and $text -match '^\d+\.\d+\.\d+$') {
                return @{ Exe = $c[0]; Args = $c[1]; Version = [version]$text; Label = "Python $text" }
            }
        } catch { }
    }
    if ($AllowBlender -and $blender) {
        $v = Get-HHBlenderVersion $blender
        if ($v) {
            $bp = Join-Path (Split-Path $blender -Parent) "$($v.Major).$($v.Minor)\python\bin\python.exe"
            if (Test-Path -LiteralPath $bp) { return @{ Exe = $bp; Args = @(); Version = $null; Label = "Python of Blender $v" } }
        }
    }
    return $null
}

# folder of the user add-ons of a Blender version (the Blender default, BLENDER_USER_RESOURCES if set)
function Get-HHBlenderUserAddonFolder([version]$version) {
    if ($env:BLENDER_USER_RESOURCES) { return (Join-Path $env:BLENDER_USER_RESOURCES 'scripts\addons') }
    return (Join-Path $env:APPDATA "Blender Foundation\Blender\$($version.Major).$($version.Minor)\scripts\addons")
}


# ##################################################################################
# web (GitHub API): TLS 1.2, system proxy with the Windows login, HTTPS_PROXY
# ##################################################################################
function Initialize-HHWeb {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    if ([Net.WebRequest]::DefaultWebProxy) {
        [Net.WebRequest]::DefaultWebProxy.Credentials = [Net.CredentialCache]::DefaultNetworkCredentials
    }
}

function Invoke-HHGitHubApi([string]$url, [string]$token) {
    $p = @{ Uri = $url; Headers = @{ 'User-Agent' = 'HoverHere-WorkflowHelper'; 'Accept' = 'application/vnd.github+json' }; UseBasicParsing = $true }
    if ($token) { $p.Headers['Authorization'] = "Bearer $token" }
    $proxy = if ($env:HTTPS_PROXY) { $env:HTTPS_PROXY } elseif ($env:https_proxy) { $env:https_proxy } else { $null }
    if ($proxy) { $p.Proxy = $proxy; $p.ProxyUseDefaultCredentials = $true }
    return Invoke-RestMethod @p
}

# GitHub token of the user, if any: GITHUB_TOKEN, GH_TOKEN, "gh auth token"
function Get-HHGitHubToken {
    if ($env:GITHUB_TOKEN) { return $env:GITHUB_TOKEN }
    if ($env:GH_TOKEN) { return $env:GH_TOKEN }
    $gh = Get-HHCommandPath 'gh.exe'
    if ($gh) {
        try { $t = & $gh auth token 2>$null; if ($LASTEXITCODE -eq 0 -and $t) { return ([string]$t).Trim() } } catch { }
    }
    return $null
}
