# ##################################################################################
# Publish_Helicopters.bat (maintainer): GitHub repositories (create_repositories.py) and releases with the download
# catalog (create_releases.py). Each step runs as a dry run first and asks before it changes anything.
#
# Arguments: <id> ...       only these helicopters (default: all, without TEMPLATE and RAH66_Comanche; named ids are
#                           always processed, e.g. RAH66_Comanche)
#            /public        new repositories become public (default private; existing ones keep their visibility)
#            /reposonly     only step 1 (repositories)
#            /releasesonly  only step 2 (releases and catalog)
#            /yes           no questions (answers yes)
# Environment: HH_DATA, HH_GITHUB_OWNER (default zulugithub), GITHUB_TOKEN / GH_TOKEN
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$arguments = @(Get-HHArguments $args)
$switches = @('/public', '/reposonly', '/releasesonly', '/yes')
$ids = @($arguments | Where-Object { $switches -notcontains ([string]$_).ToLower() })
$public = Test-HHSwitch $arguments '/public'
$yes = Test-HHSwitch $arguments '/yes'
$doRepos = -not (Test-HHSwitch $arguments '/releasesonly')
$doReleases = -not (Test-HHSwitch $arguments '/reposonly')
$excluded = @('TEMPLATE', 'RAH66_Comanche', 'Common')

Write-HHTitle 'HoverHere - publish helicopters on GitHub (maintainer)'

foreach ($id in $ids) {
    if ($id -notmatch '^[A-Za-z0-9_\-]+$') { Write-HHError "unknown argument $id"; exit 1 }
}
$data = Get-HHDataFolder
if (-not (Test-Path -LiteralPath $data)) {
    Write-HHError "no helicopter sources in $data"
    exit 1
}
$blender = @(Find-HHBlenders) | Select-Object -First 1
$python = Find-HHPython -AllowBlender -blender $blender
if (-not $python) { Write-HHError 'no Python found (https://www.python.org)'; exit 1 }
if (-not (Find-HHGit)) { Write-HHError 'git not found (https://git-scm.com)'; exit 1 }
if (-not (Get-HHGitHubToken)) {
    Write-HHError 'no GitHub token'
    Write-HHInfo 'Either install the GitHub CLI and run "gh auth login" once, or create a token on'
    Write-HHInfo 'https://github.com/settings/tokens (classic, scope "repo") and set it for this window:'
    Write-HHInfo '  set GITHUB_TOKEN=ghp_...   and start this file from the same window'
    exit 1
}
if ($doRepos -and -not (Find-HH7Zip)) { Write-HHWarn '7-Zip not found: repositories with .psd files fail (https://www.7-zip.org)' }

Write-Host "Sources:  $data"
Write-Host "Python:   $($python.Label)"
Write-Host "Select:   $(if ($ids) { $ids -join ', ' } else { 'all helicopters' })"
Write-Host ''

$common = @('--data', $data)
if ($env:HH_GITHUB_OWNER) { $common += @('--owner', $env:HH_GITHUB_OWNER) }
if ($ids) { $common += @('--only') + $ids }

function Confirm-HH([string]$question) {
    if ($yes) { Write-Host "$question [y/N] y (/yes)"; return $true }
    return ((Read-HHAnswer "$question [y/N]") -match '^(y|yes|j|ja)$')
}

function Invoke-HHStep([string]$title, [string]$script, [string[]]$extra) {
    Write-HHSection $title
    $path = Join-Path (Get-HHRepoRoot) "HelperFiles\HelicopterPack\$script"
    & $python.Exe @($python.Args + @($path) + $common + $extra) | Out-Host
    if ($LASTEXITCODE -ne 0) {
        Write-HHError "the dry run of $script reports errors - nothing was changed, fix them first"
        return $false
    }
    Write-Host ''
    if (-not (Confirm-HH 'Make these changes on GitHub now?')) {
        Write-HHInfo 'skipped, nothing changed'
        return $null
    }
    & $python.Exe @($python.Args + @($path) + $common + $extra + @('--execute')) | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-HHError "$script reported errors - see the messages above"; return $false }
    return $true
}

# packs older than their sources: the release would publish the old state
if ($doReleases) {
    Write-HHSection 'Check the exported packs'
    $stale = 0
    foreach ($folder in @(Get-ChildItem -LiteralPath $data -Directory -Filter 'HoverHere-Heli-*')) {
        $info = @(Get-ChildItem -LiteralPath (Join-Path $folder.FullName '005_Parameter') -Filter '*_information_file.xml' -ErrorAction SilentlyContinue)
        $id = if ($info.Count -eq 1) { $info[0].Name -replace '_information_file\.xml$', '' } else { $folder.Name.Substring(15) }
        if (($ids -and $id -ieq 'Common') -or (-not $ids -and $excluded -contains $id)) { continue }
        if ($ids -and -not ($ids | Where-Object { $_ -ieq $id })) { continue }
        $pack = Join-Path $folder.FullName "004_Pack\$id\${id}_pack.xml"
        if (-not (Test-Path -LiteralPath $pack)) {
            Write-HHWarn "${id}: not exported yet - 5_Export_All_Helicopters.bat --only $id"
            $stale++
            continue
        }
        $packTime = (Get-Item -LiteralPath $pack).LastWriteTime
        $newer = @('002_3D_Model', '003_Audio', '005_Parameter') | ForEach-Object {
            Get-ChildItem -LiteralPath (Join-Path $folder.FullName $_) -File -ErrorAction SilentlyContinue
        } | Where-Object { $_.Name -notmatch '\.(blend\d|blend@|psd|psd\.7z(\.\d+)?)$' -and $_.LastWriteTime -gt $packTime } |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($newer) {
            Write-HHWarn "${id}: $($newer.Name) is newer than the pack - export again: 5_Export_All_Helicopters.bat --only $id"
            $stale++
        }
    }
    if ($stale -eq 0) { Write-HHOk 'all packs are newer than their sources' }
}

if ($doRepos) {
    $extra = @()
    if ($public) { $extra = @('--public') + $(if ($ids) { $ids } else { @('all') }) }
    $r = Invoke-HHStep 'Step 1: repositories (create_repositories.py)' 'create_repositories.py' $extra
    if ($r -eq $false) { exit 1 }
}
if ($doReleases) {
    $r = Invoke-HHStep 'Step 2: releases and download catalog (create_releases.py)' 'create_releases.py' @()
    if ($r -eq $false) { exit 1 }
}

# catalog.xml is part of the game repository: the game reads it from GitHub after it is pushed
$root = Get-HHRepoRoot
$catalog = 'HoverHere/Assets/StreamingAssets/Helicopters/catalog.xml'
$changed = & git -C $root status --porcelain -- $catalog 2>$null
if ($changed) {
    Write-HHSection 'catalog.xml changed - commit and push it in the game repository:'
    & git -C $root --no-pager diff --stat -- $catalog
    Write-Host ''
    Write-Host "  cd /d `"$root`""
    Write-Host "  git add $catalog"
    Write-Host '  git commit -m "Update the helicopter download catalog"'
    Write-Host '  git push'
}
exit 0
