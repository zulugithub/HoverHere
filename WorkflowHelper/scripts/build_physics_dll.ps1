# ##################################################################################
# 7_Build_Physics_DLL.bat: rebuilds the physics library hoverhere.dll (HoverHerePhysics, C++) and copies it
# with the airfoil polars into the Unity project. Unity must be closed: it keeps the loaded DLL locked.
#  1. regenerates the parameter code if schema\*.yaml changed (Python 3.9+ with PyYAML)
#  2. configures build\msvc once (CMake preset "msvc", Visual Studio 2026 C++)
#  3. builds the Release configuration and runs the unit tests
#  4. copies hoverhere.dll to HoverHere\Assets\Plugins\x86_64\ and the polars to StreamingAssets\AirfoilPolars\
# Usage: 7_Build_Physics_DLL.bat [/nopause]
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

Write-HHTitle 'HoverHere - build the physics library (hoverhere.dll)'

$physics = Join-Path (Get-HHRepoRoot) 'HoverHerePhysics'
$project = Get-HHUnityProject
$build = Join-Path $physics 'build\msvc'
$dllTarget = Join-Path $project 'Assets\Plugins\x86_64\hoverhere.dll'
$polarsTarget = Join-Path $project 'Assets\StreamingAssets\AirfoilPolars'
Write-Host "Source:         $physics"
Write-Host "Target:         $dllTarget"


# ##################################################################################
Write-HHSection 'Checks'
# ##################################################################################
if (Test-HHUnityProjectOpen) {
    Write-HHError 'The project is open in Unity, which keeps hoverhere.dll locked. Save your work, close Unity'
    Write-HHInfo 'and run this file again.'
    exit 1
}
if (Test-Path -LiteralPath $dllTarget) {
    try { $s = [IO.File]::Open($dllTarget, 'Open', 'ReadWrite', 'None'); $s.Close() } catch {
        Write-HHError "$dllTarget is in use (a running game or Unity?) - close it and run this file again."
        exit 1
    }
}
Write-HHOk 'Unity is closed, hoverhere.dll can be replaced'

$cmake = $null
$cache = Join-Path $build 'CMakeCache.txt'
if (-not $env:HH_CMAKE -and (Test-Path -LiteralPath $cache)) {
    # the CMake that configured build\msvc (another one on PATH, e.g. of MSYS2, would reconfigure or fail)
    $m = Select-String -LiteralPath $cache -Pattern '^CMAKE_COMMAND:INTERNAL=(.+)$' | Select-Object -First 1
    if ($m) {
        $c = $m.Matches[0].Groups[1].Value.Trim().Replace('/', '\')
        if (Test-Path -LiteralPath $c -PathType Leaf) { $cmake = $c }
    }
}
if (-not $cmake) { $cmake = Find-HHCMake }
if (-not $cmake) {
    Write-HHError 'CMake 3.25+ not found: install the Visual Studio workload "Desktop development with C++" (it contains'
    Write-HHInfo 'CMake) or https://cmake.org/download/ - then run 0_Check_Requirements.bat'
    exit 1
}
$ctest = Join-Path (Split-Path $cmake -Parent) 'ctest.exe'
Write-HHOk "CMake ($cmake)"
$vs18 = @(@(Get-HHVisualStudios) | Where-Object { ([version]$_.installationVersion).Major -ge 18 })
if (-not (Test-Path -LiteralPath (Join-Path $build 'CMakeCache.txt')) -and -not $vs18.Count) {
    Write-HHError 'Visual Studio 2026 (18) with "Desktop development with C++" is needed for the CMake preset "msvc":'
    Write-HHInfo 'https://visualstudio.microsoft.com/downloads/ (the free Build Tools are enough)'
    exit 1
}


# ##################################################################################
Write-HHSection '1) Generated parameter code (schema\*.yaml)'
# ##################################################################################
Push-Location -LiteralPath $physics
try {
    $python = Find-HHPython
    $generator = 'schema\tools\generate_params.py'
    $hasYaml = $false
    if ($python) {
        & $python.Exe @($python.Args + @('-c', 'import yaml')) 2>$null
        $hasYaml = ($LASTEXITCODE -eq 0)
    }
    if (-not $hasYaml) {
        Write-HHWarn 'skipped: Python 3.9+ with PyYAML is missing (only needed after changes of schema\*.yaml)'
        if ($python) { Write-HHInfo "install it: $($python.Exe) $($python.Args -join ' ') -m pip install pyyaml" }
    } else {
        $out = @(& $python.Exe @($python.Args + @($generator, 'check')) 2>&1 | ForEach-Object { [string]$_ })
        if ($LASTEXITCODE -eq 0) {
            Write-HHOk 'up to date'
        } elseif (@($out | Where-Object { $_ -match '^stale: ' }).Count) {
            foreach ($l in @($out | Where-Object { $_ -match '^stale: ' })) { Write-HHInfo $l }
            Write-HHInfo 'regenerating ...'
            $gen = @(& $python.Exe @($python.Args + @($generator, 'generate')) 2>&1 | ForEach-Object { [string]$_ })
            if ($LASTEXITCODE -ne 0) {
                foreach ($l in $gen) { Write-HHInfo $l }
                Write-HHError 'the generator failed (see above)'
                exit 1
            }
            Write-HHOk 'regenerated the C++ and C# parameter code'
        } else {
            foreach ($l in $out) { Write-HHInfo $l }
            Write-HHError 'the schema has errors (see above) - fix schema\*.yaml first'
            exit 1
        }
    }


    # ##################################################################################
    Write-HHSection '2) Configure (only the first time)'
    # ##################################################################################
    if (Test-Path -LiteralPath (Join-Path $build 'CMakeCache.txt')) {
        Write-HHOk "already configured ($build)"
    } else {
        & $cmake --preset msvc
        if ($LASTEXITCODE -ne 0) { Write-HHError 'cmake --preset msvc failed (see above)'; exit 1 }
        Write-HHOk 'configured'
    }


    # ##################################################################################
    Write-HHSection '3) Build Release and run the unit tests'
    # ##################################################################################
    & $cmake --build build/msvc --config Release
    if ($LASTEXITCODE -ne 0) { Write-HHError 'the build failed (see the compiler errors above)'; exit 1 }
    Write-HHOk 'built'
    & $ctest --test-dir build/msvc -C Release --output-on-failure
    if ($LASTEXITCODE -ne 0) { Write-HHError 'at least one unit test failed (see above) - the DLL was not copied'; exit 1 }
    Write-HHOk 'all unit tests passed'


    # ##################################################################################
    Write-HHSection '4) Copy into the Unity project'
    # ##################################################################################
    $dll = Join-Path $build 'bin\Release\hoverhere.dll'
    try { Copy-Item -LiteralPath $dll -Destination $dllTarget -Force -ErrorAction Stop } catch {
        Write-HHError "copying $dll failed: $($_.Exception.Message)"
        exit 1
    }
    Write-HHOk $dllTarget
    New-Item -ItemType Directory -Force -Path $polarsTarget | Out-Null
    $polars = @(Get-ChildItem -LiteralPath (Join-Path $physics 'data\airfoil_polars') -Filter '*.xml' -File)
    try { foreach ($f in $polars) { Copy-Item -LiteralPath $f.FullName -Destination $polarsTarget -Force -ErrorAction Stop } } catch {
        Write-HHError "copying the airfoil polars failed: $($_.Exception.Message)"
        exit 1
    }
    Write-HHOk "$($polars.Count) airfoil polar(s) to $polarsTarget"
} finally {
    Pop-Location
}

$git = Find-HHGit
if ($git) {
    $changed = @(& $git -C (Get-HHRepoRoot) status --porcelain -- HoverHerePhysics HoverHere/Assets/Plugins/x86_64 `
        HoverHere/Assets/Scripting/Native HoverHere/Assets/StreamingAssets/AirfoilPolars 2>$null)
    if ($changed.Count) {
        Write-HHSection 'Changed files - commit them together (the DLL must match the generated *.g.cs files):'
        foreach ($c in $changed) { Write-HHInfo $c }
    }
}
Write-Host ''
Write-Host 'Done. Open the project in Unity (1_Open_Project_In_Unity.bat) to use the new hoverhere.dll.' -ForegroundColor Green
exit 0
