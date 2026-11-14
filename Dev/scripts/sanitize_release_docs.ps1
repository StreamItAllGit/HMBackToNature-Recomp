[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$RepoRoot = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [Parameter(Mandatory = $false)]
    [string]$OutputDir,
    [Parameter(Mandatory = $false)]
    [string]$Version = '0.1.1',
    [Parameter(Mandatory = $false)]
    [string]$InstallerReleaseNotesDir
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $RepoRoot 'Releases\Latest'
}

function Remove-DevArtifacts {
    param([string]$Text)
    if ([string]::IsNullOrWhiteSpace($Text)) { return "`r`n" }

    $mojibakeSection = [string]::Concat([char]0x00C2, [char]0x00A7)
    $mojibakeEmDash = [string]::Concat([char]0x00E2, [char]0x20AC, [char]0x201D)
    $mojibakeEnDash = [string]::Concat([char]0x00E2, [char]0x20AC, [char]0x201C)

    $t = $Text.Replace($mojibakeSection, 'Sec. ').Replace($mojibakeEmDash, '--').Replace($mojibakeEnDash, '-')
    $t = [regex]::Replace($t, '\[([^\]]+)\]\([^)]+\)', '$1')
    $t = [regex]::Replace($t, '`[^`\r\n]+`', '')
    $t = [regex]::Replace($t, '[^\s`)\]]+', '')

    if (-not [string]::IsNullOrWhiteSpace($env:USERPROFILE)) {
        $t = [regex]::Replace($t, [regex]::Escape($env:USERPROFILE) + '[^\s\)\"`>]*', '<user-home>', 'IgnoreCase')
    }
    $t = [regex]::Replace($t, '[A-Za-z]:\\Users\\[^\\\s\)\"`>]+(?:\\[^\s\)\"`>]*)*', '<local-path>', 'IgnoreCase')
    $t = [regex]::Replace($t, '[A-Za-z]:\\Projects\\[^\s\)\"`>]+', '<workspace-path>', 'IgnoreCase')
    $t = [regex]::Replace($t, '[A-Za-z]:\\Games\\[^\s\)\"`>]+', '<local-media-path>', 'IgnoreCase')
    $t = [regex]::Replace($t, '@(?:coordinator|monitor|pland|dean|devv|inspecter|tessa|nora|milo|simon|julian)[a-z0-9-]*', 'maintainer', 'IgnoreCase')
    $t = [regex]::Replace($t, '`?(?:per\s+)?\bStandards?\s+\d+(?:\s*(?:\u2013|-)\s*\d+)?(?:\s*(?:\u00A7|Sec\.)[\d\.]+)?`?', 'project guidelines', 'IgnoreCase')
    $t = [regex]::Replace($t, '\bDev\s*Bible\b', 'project guidelines', 'IgnoreCase')
    $t = [regex]::Replace($t, 'collection://[0-9a-fA-F\-]+', '')
    $t = [regex]::Replace($t, '\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b', '')
    $t = [regex]::Replace($t, '\bNotion\b[^.\r\n]*', '', 'IgnoreCase')

    $dropLineRegex = '(?i)(?:Dev\\(?:src|tests|docs|scripts|lib|assets)|Sandbox\\|SharedLibs\\|--visible-test|--test-mode|--dump-ui-preview|audit_installer\.ps1|_DevBible)'
    $keptLines = New-Object System.Collections.Generic.List[string]
    foreach ($line in ($t -split "\r?\n")) {
        if ($line -match $dropLineRegex) { continue }
        $cleanLine = [regex]::Replace($line, '\s*\(\s*\)', '')
        $keptLines.Add($cleanLine.TrimEnd())
    }

    $joined = ($keptLines -join "`r`n")
    $joined = [regex]::Replace($joined, "(\r?\n){3,}", "`r`n`r`n")
    return $joined.Trim() + "`r`n"
}

function Assert-NoEndUserLeaks {
    param([string[]]$Paths)
    $userPart = if ([string]::IsNullOrWhiteSpace($env:USERNAME)) { '' } else { '|' + [regex]::Escape($env:USERNAME) }
    $leakPattern = "(?i)(?:|@(?:coordinator|monitor|pland|dean|devv|inspecter|tessa|nora|milo|simon|julian)[a-z0-9-]*|\bStandards?\s+\d+|Dev\\(?:src|tests|docs|scripts|lib|assets)|Sandbox\\|SharedLibs\\|--test-mode|--visible-test|audit_installer\.ps1|[CD]:[\\/](?:Projects|Users)|_DevBible|\bDev Bible\b$userPart)"
    foreach ($path in $Paths) {
        $text = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
        $m = [regex]::Match($text, $leakPattern)
        if ($m.Success) {
            throw "End-user release documentation leak in '$path': matched '$($m.Value)'"
        }
    }
}

function Write-Utf8NoBom {
    param([string]$Path, [string]$Content)
    $parent = Split-Path -Parent $Path
    if (-not (Test-Path $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
    [System.IO.File]::WriteAllText($Path, $Content, [System.Text.UTF8Encoding]::new($false))
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

# 1. Compile end-user README.md from Dev\docs\USER_GUIDE.md + Dev\docs\user_guide\*.md spokes
$readmeParts = New-Object System.Collections.Generic.List[string]
$userGuide = Join-Path $RepoRoot 'Dev\docs\USER_GUIDE.md'
if (Test-Path $userGuide) {
    $readmeParts.Add((Get-Content -Raw -Encoding UTF8 $userGuide))
}
$spokesDir = Join-Path $RepoRoot 'Dev\docs\user_guide'
if (Test-Path $spokesDir) {
    Get-ChildItem -Path $spokesDir -Filter '*.md' | Sort-Object Name | ForEach-Object {
        $readmeParts.Add((Get-Content -Raw -Encoding UTF8 $_.FullName))
    }
}
if ($readmeParts.Count -eq 0) {
    $rootReadme = Join-Path $RepoRoot 'README.md'
    if (-not (Test-Path $rootReadme)) { throw "Missing USER_GUIDE.md and README.md under $RepoRoot" }
    $readmeParts.Add((Get-Content -Raw -Encoding UTF8 $rootReadme))
}

$readmeOut = Join-Path $OutputDir 'README.md'
Write-Utf8NoBom -Path $readmeOut -Content (Remove-DevArtifacts ($readmeParts -join "`r`n`r`n---`r`n`r`n"))

# 2. Sanitize FEATURES.md and CHANGELOG.md
$featuresOut = Join-Path $OutputDir 'FEATURES.md'
$changelogOut = Join-Path $OutputDir 'CHANGELOG.md'
Write-Utf8NoBom -Path $featuresOut -Content (Remove-DevArtifacts (Get-Content -Raw -Encoding UTF8 (Join-Path $RepoRoot 'FEATURES.md')))
Write-Utf8NoBom -Path $changelogOut -Content (Remove-DevArtifacts (Get-Content -Raw -Encoding UTF8 (Join-Path $RepoRoot 'CHANGELOG.md')))

# 3. Build concise end-user RELEASE_NOTES.md
$rawNotes = @"
# Harvest Moon: Back to Nature (SLUS-01115) -- Release v$Version

Clean-room static recompilation module packaged for reEngine / reStation v0.1.5+ (`0.1.x`).

## Highlights
- Bring-Your-Own-Media (BYO) workflow: place your legally dumped SLUS-01115 disc image in ``data\rom\`` or pass ``--disc <path>``. Zero retail assets or copyrighted files are included.
- Full launcher CLI support (``--disc``, ``--preload-media``, ``--module``, ``--data-dir``, ``--config``, ``--log-dir``, ``--input-script``, ``--headless``, ``--verify``) with standard exit codes ``{0, 1, 2, 3, 4, 130}``.
- Single-EXE signed Windows installer (``HMBackToNatureRecomp-Setup-v$Version-win-x64.exe``) with zero background daemons (auto-start disabled) and clean uninstaller preserving ``data\rom\`` and ``saves\``.
"@
$releaseNotesClean = Remove-DevArtifacts $rawNotes
$releaseNotesOut = Join-Path $OutputDir 'RELEASE_NOTES.md'
Write-Utf8NoBom -Path $releaseNotesOut -Content $releaseNotesClean

if (-not [string]::IsNullOrWhiteSpace($InstallerReleaseNotesDir)) {
    $instNotes = Join-Path $InstallerReleaseNotesDir 'RELEASE_NOTES.md'
    Write-Utf8NoBom -Path $instNotes -Content $releaseNotesClean
    Assert-NoEndUserLeaks @($instNotes)
}

Assert-NoEndUserLeaks @($readmeOut, $featuresOut, $changelogOut, $releaseNotesOut)
Write-Host "[OK] Sanitized release docs written to: $OutputDir"
