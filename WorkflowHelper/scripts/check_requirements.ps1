# ##################################################################################
# 0_Check_Requirements.bat: checks the software needed for HoverHere (README chapters 2 and 3).
# Exit code 1 if something of the first group (open, play and build the game) is missing.
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$missingGame = 0

function Get-FirstLine($exe, [string[]]$arguments) {
    try {
        # no "Select-Object -First 1" in the pipeline: it stops the program and loses the exit code
        $out = @(& $exe @arguments 2>$null)
        if ($LASTEXITCODE -eq 0 -and $out.Count) { return ([string]$out[0]).Trim() }
    } catch { }
    return $null
}

Write-HHTitle 'HoverHere - check requirements'
Write-Host "Game repository:  $(Get-HHRepoRoot)"
Write-Host "Helicopter data:  $(Get-HHDataFolder)"


# ##################################################################################
Write-HHSection '1) Open, play and build the game'
# ##################################################################################
$git = Find-HHGit
if ($git) {
    Write-HHOk "$(Get-FirstLine $git @('--version'))"
    if ((& $git config --global --get core.longpaths) -ne 'true') {
        Write-HHInfo 'tip: "git config --global core.longpaths true" avoids errors with long paths'
    }
} else {
    Write-HHError 'Git - needed for the code and by Unity for two packages: https://git-scm.com/downloads/win'
    $missingGame++
}

$uv = Get-HHUnityVersion
$editor = Find-HHUnityEditor $uv.Version
$hub = Find-HHUnityHub
if ($hub) { Write-HHOk "Unity Hub ($hub)" }
elseif ($editor) { Write-HHWarn 'Unity Hub not found (not needed while the Unity editor below is installed): https://unity.com/download' }
else {
    Write-HHError 'Unity Hub: https://unity.com/download'
    $missingGame++
}
if ($editor) {
    Write-HHOk "Unity $($uv.Version) ($editor)"
    $il2cpp = Join-Path (Split-Path $editor -Parent) 'Data\PlaybackEngines\windowsstandalonesupport\Variations\win64_player_nondevelopment_il2cpp'
    if (Test-Path -LiteralPath $il2cpp) { Write-HHOk 'Unity module "Windows Build Support (IL2CPP)"' } else {
        Write-HHError 'Unity module "Windows Build Support (IL2CPP)" - Unity Hub > Installs > gear icon > Add modules'
        $missingGame++
    }
} else {
    Write-HHError "Unity $($uv.Version) - run 1_Open_Project_In_Unity.bat, it opens the installation in Unity Hub"
    $missingGame++
}

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vsCpp = @()
if (Test-Path -LiteralPath $vswhere) {
    try {
        # ConvertFrom-Json of Windows PowerShell 5.1 returns a JSON array as one object: unroll it
        $vsCpp = @(& $vswhere -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -format json 2>$null |
            Out-String | ConvertFrom-Json | ForEach-Object { $_ })
    } catch { $vsCpp = @() }
}
if ($vsCpp.Count) {
    foreach ($vs in $vsCpp) { Write-HHOk "$($vs.displayName) $($vs.installationVersion) with C++ (needed by IL2CPP builds)" }
} else {
    Write-HHError 'Visual Studio with the workload "Desktop development with C++" (needed to build the .exe with IL2CPP):'
    Write-HHInfo 'https://visualstudio.microsoft.com/downloads/'
    $missingGame++
}

$kits = $null
try { $kits = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -ErrorAction Stop).KitsRoot10 } catch { }
if ($kits -and (Test-Path -LiteralPath (Join-Path $kits 'Include'))) { Write-HHOk "Windows SDK ($kits)" } else {
    Write-HHError 'Windows SDK - part of the Visual Studio workload "Desktop development with C++"'
    $missingGame++
}

$dll = Join-Path (Get-HHUnityProject) 'Assets\Plugins\x86_64\hoverhere.dll'
if (Test-Path -LiteralPath $dll) { Write-HHOk 'physics library hoverhere.dll' } else {
    Write-HHError "physics library missing: $dll (git pull, or build it: README chapter 9)"
    $missingGame++
}


# ##################################################################################
Write-HHSection '2) Make or change helicopters (optional)'
# ##################################################################################
$blenders = @(Find-HHBlenders)
if ($blenders.Count) {
    $b = $blenders[0]
    $bv = Get-HHBlenderVersion $b
    if ($bv -and $bv -lt [version]'4.2') { Write-HHError "Blender $bv is too old (4.2 or newer, tested 5.3): $b" }
    else { Write-HHOk "Blender $bv ($b)" }
    foreach ($other in ($blenders | Select-Object -Skip 1)) { Write-HHInfo "also found: Blender $(Get-HHBlenderVersion $other) ($other)" }

    $repoAddon = Get-HHAddonVersion (Get-HHAddonSource)
    if ($bv) {
        $installed = Get-HHAddonVersion (Join-Path (Get-HHBlenderUserAddonFolder $bv) $script:HHAddonModule)
        if (-not $installed) { Write-HHWarn "exporter add-on not installed in Blender $bv - run 3_Install_Or_Update_Blender_Addon.bat" }
        elseif ($installed -lt $repoAddon) { Write-HHWarn "exporter add-on $installed is older than the repository's $repoAddon - run 3_Install_Or_Update_Blender_Addon.bat" }
        else { Write-HHOk "exporter add-on $installed" }
    }
} else {
    Write-HHWarn 'Blender (5.3 recommended): https://www.blender.org/download/ (or set HH_BLENDER to blender.exe)'
}

$ktx = Find-HHKtx
if ($ktx) { Write-HHOk "KTX-Software: $(Get-FirstLine $ktx @('--version')) ($ktx)" } else {
    Write-HHWarn 'KTX-Software 4.3+ (compressed textures): https://github.com/KhronosGroup/KTX-Software/releases'
}

$sevenZip = Find-HH7Zip
if ($sevenZip) { Write-HHOk "7-Zip ($sevenZip)" } else {
    Write-HHWarn '7-Zip (only to unpack the Photoshop files *.psd.7z): https://www.7-zip.org/'
}

$data = Get-HHDataFolder
if (Test-Path -LiteralPath $data) {
    $heli = @(Get-ChildItem -LiteralPath $data -Directory -Filter 'HoverHere-Heli-*')
    $clones = @($heli | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName '.git') })
    Write-HHOk "helicopter sources: $($heli.Count) folders in $data ($($clones.Count) git clones)"
    if (-not ($heli | Where-Object { $_.Name -eq 'HoverHere-Heli-Common' })) {
        Write-HHWarn 'HoverHere-Heli-Common is missing (shared parts) - run 2_Get_Or_Update_Helicopter_Sources.bat'
    }
} else {
    Write-HHWarn "no helicopter sources in $data - run 2_Get_Or_Update_Helicopter_Sources.bat"
}


# ##################################################################################
Write-HHSection '3) Helper scripts and physics library (optional)'
# ##################################################################################
$python = Find-HHPython
if ($python) {
    if ($python.Version -lt [version]'3.9') { Write-HHWarn "$($python.Label) is older than 3.9 ($($python.Exe))" }
    else { Write-HHOk "$($python.Label) ($($python.Exe))" }
    & $python.Exe @($python.Args + @('-c', 'import yaml')) 2>$null
    if ($LASTEXITCODE -eq 0) { Write-HHOk 'PyYAML' } else {
        Write-HHWarn "PyYAML (only for changes of the physics parameter schema): $($python.Exe) $($python.Args -join ' ') -m pip install pyyaml"
    }
} else {
    Write-HHWarn 'Python 3.9+ (helper scripts; 5_Export_All_Helicopters.bat can use the Python of Blender): https://www.python.org/downloads/'
}

$vs18 = @($vsCpp | Where-Object { ([version]$_.installationVersion).Major -ge 18 })
if ($vs18.Count) { Write-HHOk 'Visual Studio 2026 (18) with C++ for the physics library presets' } else {
    Write-HHWarn 'Visual Studio 2026 (18) with C++ (only to rebuild the physics library)'
}

$cmake = Get-HHCommandPath 'cmake.exe'
if (-not $cmake) {
    foreach ($vs in $vsCpp) {
        $c = Join-Path $vs.installationPath 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
        if (Test-Path -LiteralPath $c) { $cmake = $c; break }
    }
}
if ($cmake) {
    $cv = [regex]::Match([string](Get-FirstLine $cmake @('--version')), '(\d+\.\d+(\.\d+)?)').Value
    if ($cv -and [version]$cv -lt [version]'3.25') { Write-HHWarn "CMake $cv is older than 3.25 ($cmake)" }
    else { Write-HHOk "CMake $cv ($cmake)" }
} else {
    Write-HHWarn 'CMake 3.25+ (only to rebuild the physics library; part of the Visual Studio C++ workload)'
}


Write-Host ''
if ($missingGame -eq 0) {
    Write-Host 'Everything needed to open, play and build the game is installed.' -ForegroundColor Green
    exit 0
}
Write-Host "$missingGame item(s) needed to open, play or build the game are missing (red [MISS] lines above)." -ForegroundColor Red
exit 1
