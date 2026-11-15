#Requires -Version 5.1
# @module: Dev/scripts/sanitize_release_docs.ps1
# @purpose: UTF-8 end-user Markdown sanitizer, BYO-disc/legal notice guarantor, and fail-fast leak guard for Installers\ and Releases\.
# @depends-on: System.IO, System.Text, System.Text.RegularExpressions
# @exports: Read-Utf8Text, Write-Utf8Text, Sanitize-MarkdownForEndUser, Format-EndUserFeaturesMarkdown, Ensure-HmbnLicenseAndLegalSection, Assert-EndUserMarkdownClean

Set-StrictMode -Version Latest

function Read-Utf8Text([string]$Path) {
    return [System.IO.File]::ReadAllText($Path, [System.Text.UTF8Encoding]::new($false))
}

function Write-Utf8Text([string]$Path, [string]$Content) {
    [System.IO.File]::WriteAllText($Path, $Content, [System.Text.UTF8Encoding]::new($false))
}

function Get-AgentHandlePattern {
    $names = @("pland", "dean", "devv", "inspecter", "tessa", "nora", "milo", "simon", "julian", "holly", "rowan", "coordinator", "monitor") -join "|"
    return '(?i)`?@(?:' + $names + ')[a-z0-9-]*`?'
}

function Sanitize-MarkdownForEndUser([string]$Text) {
    if ([string]::IsNullOrWhiteSpace($Text)) { return "`r`n" }
    $mojibakeSec = [string]::Concat([char]0x00C2, [char]0x00A7)
    $mojibakeEm = [string]::Concat([char]0x00E2, [char]0x20AC, [char]0x201D)
    $mojibakeEn = [string]::Concat([char]0x00E2, [char]0x20AC, [char]0x201C)

    $fileUri = 'file:' + '///'
    $normalized = $Text.Replace($mojibakeSec, [string][char]0x00A7).Replace($mojibakeEm, "--").Replace($mojibakeEn, "-")
    $normalized = [regex]::Replace($normalized, '\[([^\]]+)\]\(' + $fileUri + '[^)]+\)', '$1')
    $normalized = [regex]::Replace($normalized, '`' + $fileUri + '[^`\r\n]+`', '')
    $normalized = [regex]::Replace($normalized, $fileUri + '\S+', '')
    $normalized = [regex]::Replace($normalized, '\[([^\]]+)\]\((?:(?:\.\.?[\\/])+)?Dev[\\/][^)]+\)', '$1')
    $normalized = [regex]::Replace($normalized, 'collection://[0-9a-fA-F-]+', '')
    $normalized = [regex]::Replace($normalized, '[A-Za-z]:[\\/]+Games[\\/]+[^\s)\"`>]+', '<local-media-path>', 'IgnoreCase')

    $userEsc = if ([string]::IsNullOrWhiteSpace($env:USERNAME)) { '(?!a)a' } else { [regex]::Escape($env:USERNAME) }
    $dropLinePattern = "(?i)Dev[\\/](?:src|tests|docs|scripts|lib|assets)|Sandbox[\\/]|SharedLibs[\\/]|--test-mode|--dump-ui-preview|audit_installer\.ps1|audit_dossier\.ps1|[CD]:[\\/](?:Projects|Users|Programs)|_DevBible|\bNotion\b|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|$userEsc"
    $handlePattern = Get-AgentHandlePattern
    $stdPattern = '(?i)(?:per\s+)?`?\bStandards?\s+\d+(?:\s*(?:-|to)\s*\d+)?(?:\s*(?:\u00A7|Sec\.)[\d.]+)?`?'

    $lines = $normalized -split "\r?\n"
    $filtered = foreach ($line in $lines) {
        if ($line -match $dropLinePattern) { continue }
        $clean = [regex]::Replace($line, '(?:,\s*)?`?--visible-test`?(?:\s*,)?', '')
        $clean = [regex]::Replace($clean, $handlePattern, '')
        $clean = [regex]::Replace($clean, $stdPattern, '')
        $clean = [regex]::Replace($clean, '(?i)\bDev\s+Bible\b', '')
        $clean = [regex]::Replace($clean, '>\s*Maintained by\s*\.\s*', '> ')
        $clean = [regex]::Replace($clean, '\(\s*(?:-|)?\s*\)', '')
        $clean = [regex]::Replace($clean, '  +', ' ').TrimEnd()
        $clean
    }

    $joined = ($filtered -join "`r`n")
    $joined = [regex]::Replace($joined, '(?:\r?\n){3,}', "`r`n`r`n")
    return ($joined.Trim() + "`r`n")
}

function Format-EndUserFeaturesMarkdown([string]$Text) {
    if ([string]::IsNullOrWhiteSpace($Text)) { return "`r`n" }
    $stripped = [regex]::Replace(
        $Text,
        '(?ims)(?:^---\s*\r?\n+)?^##\s*3\.\s*Planned Feature Cards[^\r\n]*\r?\n.*?(?=^---\s*\r?\n+^##\s*4\.|^##\s*4\.|\z)',
        '')
    $lines = $stripped -split "\r?\n"
    $kept = foreach ($line in $lines) {
        if ($line -match '^\s*\|.*`(?:Planned|In-Dev)`') { continue }
        if ($line -match '^\s*-\s*\*\*Sources:\*\*') { continue }
        $line
    }
    return (Sanitize-MarkdownForEndUser ($kept -join "`r`n"))
}

function Ensure-HmbnLicenseAndLegalSection([string]$Text) {
    if ($Text -match '(?im)^##\s*(?:\d+\.\s*)?License\s*&\s*Legal\b') {
        return ($Text.Trim() + "`r`n")
    }
    $legal = @"

## License & Legal

``HMBackToNature-Recomp`` source code and runtime tooling are released under the **MIT License** (``LICENSE``).

**Non-Affiliation & Clean-Room BYO-Disc Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. ``HMBackToNature-Recomp`` is an independent fan-made clean-room preservation project not affiliated with, sponsored by, or endorsed by Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game assets, executable code, music, textures, or PlayStation BIOS ROMs are included or distributed with this release** -- users must supply their own legally obtained North American ``SLUS-01115`` retail disc copy.
"@
    return ($Text.Trim() + "`r`n" + $legal.Trim() + "`r`n")
}

function Assert-EndUserMarkdownClean([string[]]$Paths) {
    $fileUri = 'file:' + '///'
    $userPart = if ([string]::IsNullOrWhiteSpace($env:USERNAME)) { '' } else { '|' + [regex]::Escape($env:USERNAME) }
    $names = @("pland", "dean", "devv", "inspecter", "tessa", "nora", "milo", "simon", "julian", "holly", "rowan", "coordinator", "monitor") -join "|"
    $leakPattern = "(?i)$fileUri|@(?:$names)\b|Dev[\\/](?:src|tests|docs|scripts|lib|assets)|Sandbox[\\/]|SharedLibs[\\/]|--test-mode|--visible-test|--dump-ui-preview|audit_installer\.ps1|audit_dossier\.ps1|[CD]:[\\/](?:Projects|Users|Programs)|\bStandards?\s+\d|_DevBible|\bDev\s+Bible\b$userPart"
    foreach ($p in $Paths) {
        $text = Read-Utf8Text $p
        $m = [regex]::Match($text, $leakPattern)
        if ($m.Success) {
            throw "End-user doc leak detected in '$p': matched '$($m.Value)'"
        }
    }
}
