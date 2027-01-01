# ##################################################################################
# 2_Get_Or_Update_Helicopter_Sources.bat: clones or updates all helicopter source repositories
# github.com/<owner>/HoverHere-Heli-* into the HoverHere-data folder next to the game repository.
# New helicopter repositories on GitHub are found automatically (GitHub API).
#
# Arguments: [names ...]  only these helicopters, e.g. AH56_Cheyenne Bell222 (default: all)
#            /psd         also unpack the Photoshop archives (*.psd.7z) with unzip_psds.bat
# A folder with local changes is never touched. Private repositories need a token in
# GITHUB_TOKEN / GH_TOKEN or a login of the GitHub CLI ("gh auth login").
# ##################################################################################
. "$PSScriptRoot\hh_common.ps1"

$arguments = Get-HHArguments $args
$unpackPsd = Test-HHSwitch $arguments '/psd'
$only = @($arguments | Where-Object { $_ -notmatch '^/' } | ForEach-Object { ([string]$_) -replace '^HoverHere-Heli-', '' })

$owner = if ($env:HH_GITHUB_OWNER) { $env:HH_GITHUB_OWNER } else { 'zulugithub' }
$prefix = 'HoverHere-Heli-'
$data = Get-HHDataFolder

Write-HHTitle 'HoverHere - get or update the helicopter sources'
Write-Host "GitHub owner:  $owner"
Write-Host "Target folder: $data"

$git = Find-HHGit
if (-not $git) {
    Write-HHError 'Git is missing: https://git-scm.com/downloads/win'
    exit 1
}
if (-not (Test-Path -LiteralPath $data)) { New-Item -ItemType Directory -Path $data | Out-Null }


# ##################################################################################
# repositories on GitHub
# ##################################################################################
$token = Get-HHGitHubToken
$remote = $null
Initialize-HHWeb
try {
    $list = New-Object System.Collections.Generic.List[object]
    for ($page = 1; $page -le 20; $page++) {
        if ($token) { $url = "https://api.github.com/user/repos?affiliation=owner,collaborator,organization_member&per_page=100&page=$page" }
        else { $url = "https://api.github.com/users/$owner/repos?per_page=100&page=$page" }
        $result = @(Invoke-HHGitHubApi $url $token | ForEach-Object { $_ })
        foreach ($r in $result) { $list.Add($r) }
        if ($result.Count -lt 100) { break }
    }
    $remote = @($list | Where-Object { $_.owner.login -ieq $owner -and $_.name -like "$prefix*" })
    $visibility = if ($token) { 'public and private' } else { 'public only - set GITHUB_TOKEN for private ones' }
    Write-HHOk "$($remote.Count) helicopter repositories on GitHub ($visibility)"
} catch {
    Write-HHWarn "GitHub API not reachable ($($_.Exception.Message))"
    Write-HHInfo 'Only the existing clones are updated. Behind a proxy: set HTTPS_PROXY=http://host:port'
}

# work list: name -> clone URL; Common and TEMPLATE first
$items = New-Object System.Collections.Generic.List[object]
if ($remote) {
    foreach ($r in $remote) { $items.Add(@{ Name = $r.name; Url = $r.clone_url; Private = [bool]$r.private }) }
} else {
    foreach ($d in @(Get-ChildItem -LiteralPath $data -Directory -Filter "$prefix*" -ErrorAction SilentlyContinue)) {
        if (Test-Path -LiteralPath (Join-Path $d.FullName '.git')) { $items.Add(@{ Name = $d.Name; Url = $null; Private = $false }) }
    }
}
if ($only.Count) {
    $wanted = @($only | ForEach-Object { "$prefix$_" })
    foreach ($w in $wanted) {
        if (-not ($items | Where-Object { $_.Name -ieq $w })) { Write-HHWarn "$w not found on GitHub" }
    }
    $items = @($items | Where-Object { $wanted -icontains $_.Name })
}
$order = @{ "${prefix}Common" = 0; "${prefix}TEMPLATE" = 1 }
$items = @($items | Sort-Object @{ Expression = { if ($order.ContainsKey($_.Name)) { $order[$_.Name] } else { 2 } } }, @{ Expression = { $_.Name } })


# ##################################################################################
# clone / update
# ##################################################################################
# the token goes to git as an HTTP header in environment variables, never into a URL or a config file
function Set-GitToken([bool]$on) {
    if ($on -and $token) {
        $basic = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("x-access-token:$token"))
        $env:GIT_CONFIG_COUNT = '1'
        $env:GIT_CONFIG_KEY_0 = 'http.https://github.com/.extraheader'
        $env:GIT_CONFIG_VALUE_0 = "AUTHORIZATION: basic $basic"
    } else {
        Remove-Item Env:GIT_CONFIG_COUNT, Env:GIT_CONFIG_KEY_0, Env:GIT_CONFIG_VALUE_0 -ErrorAction SilentlyContinue
    }
}

function Invoke-UnzipPsds([string]$folder) {
    $bat = Join-Path $folder 'unzip_psds.bat'
    if (Test-Path -LiteralPath $bat) {
        Write-HHInfo 'unpacking Photoshop archives ...'
        & cmd /c "`"$bat`" /nopause"
    }
}

$count = @{ cloned = 0; updated = 0; current = 0; skipped = 0; failed = 0 }
$hasPsd = $false

foreach ($it in $items) {
    $name = $it.Name
    $folder = Join-Path $data $name
    Write-HHSection $name

    if (-not (Test-Path -LiteralPath $folder)) {
        Set-GitToken $it.Private
        & $git clone $it.Url $folder
        $rc = $LASTEXITCODE
        Set-GitToken $false
        if ($rc -ne 0) { Write-HHError 'clone failed'; $count.failed++; continue }
        Write-HHOk "cloned to $folder"
        $count.cloned++
    } elseif (-not (Test-Path -LiteralPath (Join-Path $folder '.git'))) {
        Write-HHWarn 'skipped: the folder exists but is no git clone (a copy?).'
        Write-HHInfo 'Rename or move it, then run this file again to get a clone.'
        $count.skipped++
        continue
    } else {
        $origin = (& $git -C $folder remote get-url origin 2>$null | Out-String).Trim()
        if ($origin -notmatch "[:/]$([regex]::Escape($owner))/$([regex]::Escape($name))(\.git)?$") {
            Write-HHWarn "skipped: origin is '$origin', not $owner/$name"
            $count.skipped++
            continue
        }
        $dirty = (& $git -C $folder status --porcelain --untracked-files=no | Out-String).Trim()
        if ($dirty) {
            Write-HHWarn 'skipped: local changes (commit or stash them first):'
            foreach ($l in ($dirty -split "`n" | Select-Object -First 8)) { Write-HHInfo $l.TrimEnd() }
            $count.skipped++
            continue
        }
        $before = (& $git -C $folder rev-parse HEAD 2>$null | Out-String).Trim()
        Set-GitToken $it.Private
        & $git -C $folder pull --ff-only
        $rc = $LASTEXITCODE
        Set-GitToken $false
        if ($rc -ne 0) {
            Write-HHError 'update failed (local commits that are not on GitHub? then "git pull --rebase" in that folder)'
            $count.failed++
            continue
        }
        $after = (& $git -C $folder rev-parse HEAD 2>$null | Out-String).Trim()
        if ($before -eq $after) { Write-HHOk 'up to date'; $count.current++ }
        else { Write-HHOk "updated $($before.Substring(0, 7)) -> $($after.Substring(0, 7))"; $count.updated++ }
    }

    if (@(Get-ChildItem -LiteralPath $folder -Recurse -Filter '*.psd.7z' -File -ErrorAction SilentlyContinue).Count) {
        if ($unpackPsd) { Invoke-UnzipPsds $folder } else { $hasPsd = $true }
    }
}

# local helicopter folders that are not (or no longer) on GitHub
if ($remote -and -not $only.Count) {
    $names = @($remote | ForEach-Object { $_.name })
    $extra = @(Get-ChildItem -LiteralPath $data -Directory -Filter "$prefix*" -ErrorAction SilentlyContinue | Where-Object { $names -inotcontains $_.Name })
    if ($extra.Count) {
        Write-HHSection 'Local folders that are not on GitHub (left untouched)'
        foreach ($e in $extra) { Write-HHInfo $e.Name }
    }
}

Write-HHSection 'Summary'
Write-Host ("  cloned {0}, updated {1}, up to date {2}, skipped {3}, failed {4}" -f $count.cloned, $count.updated, $count.current, $count.skipped, $count.failed)
if ($hasPsd) {
    Write-HHInfo 'Photoshop sources are packed as *.psd.7z. To edit them: run this file with /psd,'
    Write-HHInfo 'or unzip_psds.bat in the helicopter folder (needs 7-Zip).'
}
if ($count.failed) { exit 1 }
exit 0
