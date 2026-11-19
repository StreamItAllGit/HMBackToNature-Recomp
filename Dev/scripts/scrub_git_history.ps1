#Requires -Version 5.1
# @module: Dev/scripts/scrub_git_history.ps1
# @purpose: Clean-room git-filter-repo history scrub removing legacy v0.1.1 *.g.cs / *.Generated.dll / generated source folders while preserving author identity.
# @depends-on: git, git-filter-repo
# @exports: Clean-room Git history scrub helper (defaults to DryRun/isolated target validation)

[CmdletBinding()]
param(
    [string]$TargetRepoPath = ".",
    [string]$BackupArchivePath = "",
    [switch]$ConfirmLiveRewrite,
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$resolvedRepo = (Resolve-Path -LiteralPath $TargetRepoPath).Path
$gitDir = Join-Path $resolvedRepo ".git"
if (-not (Test-Path -LiteralPath $gitDir)) { throw "TargetRepoPath is not a git repository: $resolvedRepo" }

$tempRoot = [System.IO.Path]::GetFullPath($env:TEMP).TrimEnd('\', '/') + "\"
$isIsolatedTemp = $resolvedRepo.StartsWith($tempRoot, [System.StringComparison]::OrdinalIgnoreCase)

if (-not $isIsolatedTemp -and (-not $DryRun)) {
    if (-not $ConfirmLiveRewrite) {
        throw "Refusing to rewrite live Git history without -ConfirmLiveRewrite (requireHumanReviewBeforePush: true)."
    }
    if ([string]::IsNullOrWhiteSpace($BackupArchivePath) -or (-not (Test-Path -LiteralPath $BackupArchivePath))) {
        throw "Live history rewrite requires an existing pre-scrub archive at -BackupArchivePath."
    }
}

$filterRepoCmd = Get-Command "git-filter-repo" -ErrorAction SilentlyContinue
if (-not $filterRepoCmd) { throw "git-filter-repo is required on PATH." }

Get-ChildItem -LiteralPath $resolvedRepo -Force -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { ($_.Name -in @("desktop.ini", "Thumbs.db", "ehthumbs.db", ".DS_Store")) -or ($_.Name.StartsWith("._")) } |
    Remove-Item -Force -ErrorAction SilentlyContinue

$filterArgs = @(
    "--force",
    "--invert-paths",
    "--path-glob", "*.g.cs",
    "--path-glob", "*Generated.dll",
    "--path", "Dev/src/HMBackToNatureRecomp.Generated",
    "--path", "Archive",
    "--path", "Builds",
    "--path", "Releases",
    "--path", "Installers"
)

if ($DryRun) {
    Write-Output "DRY-RUN: Would run inside '$resolvedRepo': git-filter-repo $($filterArgs -join ' ')"
    exit 0
}

Push-Location $resolvedRepo
try {
    & $filterRepoCmd.Source @filterArgs
    if ($LASTEXITCODE -ne 0) { throw "git-filter-repo failed with exit code $LASTEXITCODE." }

    $leakedGcs = @(& git log --all --name-only --pretty=format: | Where-Object { $_ -like "*.g.cs" -or $_ -like "*Generated.dll" } | Select-Object -Unique)
    if ($leakedGcs.Count -gt 0) {
        throw "Post-scrub verification failed; remaining clean-room violations: $($leakedGcs -join ', ')"
    }
    $authors = @(& git log --format="%an" | Select-Object -Unique)
    Write-Output ("SCRUB_OK repo={0} remainingViolations=0 authors={1}" -f $resolvedRepo, ($authors -join ","))
} finally {
    Pop-Location
}
