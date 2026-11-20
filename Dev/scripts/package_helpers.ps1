#Requires -Version 5.1
# @module: Dev/scripts/package_helpers.ps1
# @purpose: Shared packaging helpers for build_release.ps1 (cert lookup, code-only SLOC gate, binary/installer purity, Portable.zip, NTFS hardlinks, junctions).
# @depends-on: Dev/scripts/sanitize_release_docs.ps1, Foundation/tools/build_release_universal.py
# @exports: Resolve-EcosystemRoot, Remove-DesktopJunk, Resolve-7z, Resolve-CodeSigningCertificate, Invoke-AuthenticodeSign, Invoke-SevenZip, Assert-CodeOnlySlocGate, Assert-CleanRoomTree, Assert-NoStagedDebugArtifacts, Assert-CleanRoomRecompArchive, Assert-BinaryPurity, Assert-InstallerPurity, Build-EndUserDocMap, Prune-VersionDirectories, Ensure-ReleaseHubJunctions, Publish-ReleaseBundle

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Resolve-EcosystemRoot([string]$RepoRoot) {
    $grand = Split-Path -Parent (Split-Path -Parent $RepoRoot)
    if (-not [string]::IsNullOrWhiteSpace($grand) -and (Test-Path -LiteralPath (Join-Path $grand "SharedLibs"))) { return $grand }
    $probe = Join-Path ([string][char]'D' + ':\') 'Projects'
    if (Test-Path -LiteralPath (Join-Path $probe "SharedLibs")) { return $probe }
    return $grand
}

function Remove-DesktopJunk([string]$TargetDir) {
    if (-not (Test-Path -LiteralPath $TargetDir)) { return }
    Get-ChildItem -LiteralPath $TargetDir -Recurse -Force -File -ErrorAction SilentlyContinue |
        Where-Object { ($_.Name -in @("desktop.ini", "Thumbs.db", "ehthumbs.db", ".DS_Store")) -or ($_.Name.StartsWith("._")) } |
        Remove-Item -Force -ErrorAction SilentlyContinue
}

function Resolve-7z([string]$DevDir) {
    foreach ($p in @("7z.exe", (Join-Path $DevDir "assets\native\7z.exe"), "C:\Program Files\7-Zip\7z.exe")) {
        $cmd = Get-Command $p -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
        if (Test-Path -LiteralPath $p) { return $p }
    }
    throw "7z.exe not found."
}

function Resolve-CodeSigningCertificate([string]$ExplicitThumbprint = "") {
    $candidate = @($ExplicitThumbprint, $env:CODESIGN_CERT_THUMBPRINT) |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -First 1
    $stores = @("Cert:\CurrentUser\My", "Cert:\LocalMachine\My")
    if (-not [string]::IsNullOrWhiteSpace($candidate)) {
        $found = Get-ChildItem $stores -ErrorAction SilentlyContinue |
            Where-Object { $_.Thumbprint -ieq $candidate.Trim() } | Select-Object -First 1
        if (-not $found) { throw "Code-signing certificate '$candidate' not found in CurrentUser\My or LocalMachine\My." }
        return $found
    }
    $validCerts = @(Get-ChildItem $stores -ErrorAction SilentlyContinue | Where-Object {
        $_.HasPrivateKey -and ($_.NotAfter -gt (Get-Date)) -and
        ($_.EnhancedKeyUsageList | Where-Object { $_.ObjectId -eq "1.3.6.1.5.5.7.3.3" })
    })
    $trusted = @($validCerts | Where-Object {
        $chain = New-Object System.Security.Cryptography.X509Certificates.X509Chain
        $chain.Build($_)
    } | Sort-Object NotAfter -Descending)
    if ($trusted.Count -gt 0) { return $trusted[0] }
    $fallback = $validCerts | Sort-Object NotAfter -Descending | Select-Object -First 1
    if ($fallback) { return $fallback }
    return (New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=StreamItAll Dev Code Signing" -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(3))
}

function Invoke-AuthenticodeSign($Certificate, [string]$PathToSign, [switch]$AllowFallback) {
    try {
        $sig = Get-AuthenticodeSignature -LiteralPath $PathToSign
        if ($sig.Status -eq "Valid") { return }
        $signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -like "*\x64\signtool.exe" } | Select-Object -First 1
        if ($signtool) {
            & $signtool.FullName sign /fd SHA256 /sha1 $Certificate.Thumbprint $PathToSign | Out-Null
            if ($LASTEXITCODE -eq 0) { return }
        }
        $res = Set-AuthenticodeSignature -Certificate $Certificate -HashAlgorithm SHA256 -FilePath $PathToSign
        if ($res.Status -ne "Valid" -and (-not ($AllowFallback -and $res.Status -eq "UnknownError"))) {
            throw "Authenticode signing failed for ${PathToSign}: $($res.Status) - $($res.StatusMessage)"
        }
    } catch {
        if ($AllowFallback) { Write-Warning "Authenticode signing fallback: $($_.Exception.Message)" } else { throw }
    }
}

function Invoke-SevenZip([string]$SevenZipExe, [string[]]$SevenZipArgs) {
    & $SevenZipExe @SevenZipArgs | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "7z.exe exited with $LASTEXITCODE ($($SevenZipArgs -join ' '))" }
}

function Get-CodeOnlySloc([string]$FilePath) {
    $isPs1 = [System.IO.Path]::GetExtension($FilePath) -ieq ".ps1"
    $inBlock = $false; $sloc = 0
    foreach ($ln in [System.IO.File]::ReadAllLines($FilePath)) {
        $t = $ln.Trim()
        if ($t.Length -eq 0) { continue }
        if ($isPs1) {
            if ($inBlock) { if ($t -match '#>') { $inBlock = $false }; continue }
            if ($t.StartsWith("#")) { continue }
            if ($t.StartsWith("<#")) { if ($t -notmatch '#>') { $inBlock = $true }; continue }
        } else {
            if ($inBlock) { if ($t -match '\*/') { $inBlock = $false }; continue }
            if ($t.StartsWith("//")) { continue }
            if ($t.StartsWith("/*")) { if ($t -notmatch '\*/') { $inBlock = $true }; continue }
        }
        $sloc++
    }
    return $sloc
}

function Assert-CodeOnlySlocGate([string]$DevDir, [int]$MaxCodeSloc = 400) {
    $violations = @()
    $csFiles = @(Get-ChildItem (Join-Path $DevDir "src") -Filter *.cs -Recurse -File | Where-Object { $_.FullName -notmatch '\\(?:obj|bin)\\' })
    $psFiles = @(Get-ChildItem (Join-Path $DevDir "scripts") -Filter *.ps1 -Recurse -File)
    foreach ($f in ($csFiles + $psFiles)) {
        $rawLines = [System.IO.File]::ReadAllLines($f.FullName).Length
        $sloc = Get-CodeOnlySloc $f.FullName
        $norm = $f.FullName.Replace('\', '/')
        if ($norm -match '/HMBackToNatureRecomp\.Launcher/Program\.cs$' -and $rawLines -gt 220) { $violations += "$($f.FullName) ($rawLines total > 220)" }
        elseif ($norm -match '/HMBackToNatureRecomp\.Launcher/[^/]+\.cs$' -and $rawLines -gt 180) { $violations += "$($f.FullName) ($rawLines total > 180)" }
        elseif ($norm -match '/scripts/sanitize_release_docs\.ps1$' -and $rawLines -gt 200) { $violations += "$($f.FullName) ($rawLines total > 200)" }
        elseif ($sloc -gt $MaxCodeSloc) { $violations += "$($f.FullName) ($sloc code SLOC > $MaxCodeSloc)" }
    }
    if ($violations.Count -gt 0) { throw "Standard 32 line/SLOC gate violated:`n$($violations -join "`n")" }
}

function Assert-CleanRoomTree([string]$TargetDir, [string]$Label, [switch]$SkipBuildOutputs, [switch]$AllowSetupInstaller) {
    if (-not (Test-Path -LiteralPath $TargetDir)) { return }
    $bad = @(Get-ChildItem -LiteralPath $TargetDir -Recurse -Force -File -ErrorAction SilentlyContinue | Where-Object {
        ((-not $SkipBuildOutputs) -or ($_.FullName -notmatch '[\\/](bin|obj)[\\/]')) -and (
            ($_.Name -ilike "*.Generated.dll") -or ($_.Name -ilike "*.g.cs") -or
            ((-not $AllowSetupInstaller) -and ($_.Name -ilike "*Setup*.exe")) -or
            ($_.Extension -in @(".bin", ".cue", ".chd", ".iso", ".img", ".pbp"))
        )
    })
    if ($bad.Count -gt 0) { throw "Clean-room gate failed ($Label): $($bad.FullName -join ', ')" }
}

function Assert-NoStagedDebugArtifacts([string]$TargetDir, [string]$Label) {
    if (-not (Test-Path -LiteralPath $TargetDir)) { return }
    $bad = @(Get-ChildItem -LiteralPath $TargetDir -Recurse -Force -File -ErrorAction SilentlyContinue | Where-Object {
        ($_.Extension -in @(".pdb", ".xml", ".db", ".sqlite", ".sqlite3", ".log")) -or ($_.Name -ieq ".env") -or ($_.Name -ieq "AGENTS.md")
    })
    if ($bad.Count -gt 0) { throw "Staging hygiene gate failed ($Label): $($bad.FullName -join ', ')" }
}

function Assert-CleanRoomRecompArchive([string]$ArchivePath) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($ArchivePath)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
        if (($entries -notcontains "module.recomp.json") -or ($entries -notcontains "aot-recipe.json")) {
            throw "Clean-room archive '$ArchivePath' must contain module.recomp.json and aot-recipe.json."
        }
        $bad = @($entries | Where-Object { ($_ -ilike "*.Generated.dll") -or ($_ -ilike "*.g.cs") -or ($_ -ilike "*Setup*.exe") -or ($_ -imatch '\.(bin|cue|chd|iso|img|pbp|pdb)$') })
        if ($bad.Count -gt 0) { throw "Clean-room archive violation in '$ArchivePath': $($bad -join ', ')" }
    } finally { $zip.Dispose() }
}

function Assert-BinaryPurity([string]$LauncherExe, [string]$ModuleDll, [string]$LauncherDeps = "") {
    $forbidden = @("Foundation.Automation", "System.Windows.Forms")
    foreach ($binPath in @($LauncherExe, $ModuleDll)) {
        if (-not (Test-Path -LiteralPath $binPath)) { throw "Binary missing for purity check: $binPath" }
        $raw = [System.IO.File]::ReadAllBytes($binPath)
        $ascii = [System.Text.Encoding]::ASCII.GetString($raw)
        $utf16 = [System.Text.Encoding]::Unicode.GetString($raw, 0, $raw.Length - ($raw.Length % 2))
        foreach ($tok in $forbidden) {
            if ($ascii.IndexOf($tok, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 -or
                $utf16.IndexOf($tok, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
                throw "Release binary purity violation in '$binPath': found '$tok'."
            }
        }
    }
    foreach ($depsPath in @($LauncherDeps, [System.IO.Path]::ChangeExtension($ModuleDll, ".deps.json"))) {
        if (-not [string]::IsNullOrWhiteSpace($depsPath) -and (Test-Path -LiteralPath $depsPath)) {
            $depsText = Read-Utf8Text $depsPath
            foreach ($tok in $forbidden) {
                if ($depsText.IndexOf($tok, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
                    throw "Release deps.json purity violation in '$depsPath': found '$tok'."
                }
            }
        }
    }
    $probeRoot = Join-Path $env:TEMP ("hmbtn_purity_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
    $prevIso = $env:APP_ISOLATED_TEST
    $env:APP_ISOLATED_TEST = "1"
    try {
        New-Item -ItemType Directory -Force (Join-Path $probeRoot "data"), (Join-Path $probeRoot "logs") | Out-Null
        $p = Start-Process -FilePath $LauncherExe -WindowStyle Hidden -Wait -PassThru -ArgumentList @(
            "--automation-port", "5199", "--data-dir", (Join-Path $probeRoot "data"), "--log-dir", (Join-Path $probeRoot "logs"))
        if ($p.ExitCode -ne 2) { throw "Release launcher purity gate failed: expected ExitCode=2 for --automation-port, got $($p.ExitCode)." }
    } finally {
        if ($null -eq $prevIso) { Remove-Item Env:APP_ISOLATED_TEST -ErrorAction SilentlyContinue } else { $env:APP_ISOLATED_TEST = $prevIso }
        Remove-Item -LiteralPath $probeRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function Assert-InstallerPurity([string]$InstallerExe) {
    if (-not (Test-Path -LiteralPath $InstallerExe)) { throw "Installer missing for purity check: $InstallerExe" }
    $raw = [System.IO.File]::ReadAllBytes($InstallerExe)
    $ascii = [System.Text.Encoding]::ASCII.GetString($raw)
    $utf16 = [System.Text.Encoding]::Unicode.GetString($raw, 0, $raw.Length - ($raw.Length % 2))
    foreach ($tok in @("Foundation.Automation", "InstallerAutomationHook")) {
        if ($ascii.IndexOf($tok, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 -or
            $utf16.IndexOf($tok, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
            throw "Release installer purity violation in '$InstallerExe': found '$tok'."
        }
    }
    $prevIso = $env:APP_ISOLATED_TEST
    $env:APP_ISOLATED_TEST = "1"
    try {
        $p = Start-Process -FilePath $InstallerExe -WindowStyle Hidden -Wait -PassThru -ArgumentList @("--automation-port", "5199")
        if ($p.ExitCode -ne 2) { throw "Release installer purity gate failed: expected ExitCode=2 for --automation-port, got $($p.ExitCode)." }
    } finally {
        if ($null -eq $prevIso) { Remove-Item Env:APP_ISOLATED_TEST -ErrorAction SilentlyContinue } else { $env:APP_ISOLATED_TEST = $prevIso }
    }
}

function Build-EndUserDocMap([string]$RootDir, [string]$DevDir, [string]$Version) {
    $docsDir = Join-Path $DevDir "docs"
    $guideSections = @((Read-Utf8Text (Join-Path $docsDir "USER_GUIDE.md")))
    Get-ChildItem $docsDir -Filter "USER_GUIDE.*.md" -File -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object {
        $guideSections += (Read-Utf8Text $_.FullName)
    }
    $rawNotes = (@'
# MeadowValley BackToEarth (SlateOne) 04 Recomp - Release v__VER__

Clean-room SLUS-01115 PS1 static recompilation module on `reEngine v0.3.0` + `reSlate v0.3.0-hf.3` (`AllowAutoStart = false`, zero retail assets).

## Highlights
- Bundled `reSlate v0.3.0-hf.3` engine upgrade: splits `CdlGetlocL` (`0x10`) vs `CdlGetlocP` (`0x11`) subchannel layout to fix opening-cutscene XA minute-rollover loops, adds owner-thread OpenGL `_vramFbo` readback + `PsxGpu.SyncBackendToVramMirror()` before QuickSave capture and live backend hot-swaps so restored frames are never black, aligns `Call()`/`ResumeMidStack()`/`Slus01115VSyncHelper` `Pc` prior to snapshots, scopes overlay SHA-256 verification to immutable `.text` (`ITextScopedOverlayRecompModule`) with `MipsLifter` loop/call `MidEntries` for smooth post-QuickLoad AOT recovery, and builds atop `v0.3.0-hf.2` (VBlank clamp fix, KB/M + controller rebinding, `30–240+ / Max` presentation pacing).
- Suite-first Setup installation path resolution, interactive folder auto-sorting, automatic misnested self-healing & `LastInstallBaseDir` recovery, and `-hf.<n>` launcher SemVer precedence.
- Declarative Standard setup wizard (`Lightweight` vs. `Full` offline `reEngine v0.3.0` + `reSlate v0.3.0-hf.3` bundle) and canonical `data\config\settings.json`.
- `.decomp` AOT seed alignment including `0x8002C5B8`, `.text`-scoped overlay SHA-256 verification (`Part 11` / `Part 27`), and automatic non-destructive legacy `.mcr` / `.rst` save migration into `data\memcards\` & `data\saves\`.
- Gameplay `ControlOptions` (`controllerDpadMode`, `isometricMoveMode`) exposed in `F1 -> Controls`, `Esc` pause separation, and analog stick preservation.
'@).Replace('__VER__', $Version)
    return [ordered]@{
        "README.md"        = Ensure-HmbnLicenseAndLegalSection (Sanitize-MarkdownForEndUser ($guideSections -join "`r`n`r`n"))
        "FEATURES.md"      = Format-EndUserFeaturesMarkdown (Read-Utf8Text (Join-Path $RootDir "FEATURES.md"))
        "RELEASE_NOTES.md" = Sanitize-MarkdownForEndUser $rawNotes
        "CHANGELOG.md"     = Sanitize-MarkdownForEndUser (Read-Utf8Text (Join-Path $RootDir "CHANGELOG.md"))
    }
}

function Prune-VersionDirectories([string]$ParentDir, [string]$KeepVersionName, [switch]$PruneLegacyV011) {
    if (-not (Test-Path -LiteralPath $ParentDir)) { return }
    Get-ChildItem -LiteralPath $ParentDir -Directory -ErrorAction SilentlyContinue | Where-Object {
        ($_.Name -ne "Latest") -and ($_.Name -ne $KeepVersionName) -and (
            ($_.Name -match '-hf\.') -or ($PruneLegacyV011 -and ($_.Name -ieq "v0.1.1"))
        )
    } | ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }

    $minorDirs = @(Get-ChildItem -LiteralPath $ParentDir -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -ne "Latest" -and $_.Name -match '^v(\d+\.\d+)\.' } |
        Sort-Object Name -Descending)
    $seenMinors = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($d in $minorDirs) {
        if ($d.Name -eq $KeepVersionName) { $null = $seenMinors.Add($Matches[1]); continue }
        $m = [regex]::Match($d.Name, '^v(\d+\.\d+)\.')
        if ($seenMinors.Count -ge 3 -or $seenMinors.Contains($m.Groups[1].Value)) {
            Remove-Item -LiteralPath $d.FullName -Recurse -Force -ErrorAction SilentlyContinue
        } else { $null = $seenMinors.Add($m.Groups[1].Value) }
    }
}

function Ensure-ReleaseHubJunctions([string]$RootDir, [string]$ReleasesDir) {
    $groupDir = Split-Path -Parent $RootDir
    $projectsRoot = Resolve-EcosystemRoot $RootDir
    $hubParent = Join-Path (Join-Path $projectsRoot "Releases") (Split-Path -Leaf $groupDir)
    New-Item -ItemType Directory -Force $hubParent | Out-Null
    foreach ($name in @((Split-Path -Leaf $RootDir), "MeadowValley-BackToEarth-SlateOne-04-Recomp")) {
        $jPath = Join-Path $hubParent $name
        if (Test-Path -LiteralPath $jPath) {
            $jItem = Get-Item -LiteralPath $jPath -Force
            $isReparse = ($jItem.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0
            $target = ($jItem.Target | Select-Object -First 1)
            if ($isReparse -and $target -and ($target.TrimEnd('\') -ieq $ReleasesDir.TrimEnd('\'))) { continue }
            if ($isReparse) { cmd /c rmdir "`"$jPath`"" | Out-Null } else { Remove-Item -LiteralPath $jPath -Recurse -Force }
        }
        & cmd /c mklink /J "`"$jPath`"" "`"$ReleasesDir`"" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Failed creating hub junction '$jPath' -> '$ReleasesDir'" }
    }
}

function Publish-ReleaseBundle([string]$RootDir, [string]$DevDir, [string]$ReleasesDir, [string]$Version, [string]$BuiltInstallerPath, [string]$StageDir, [string]$WorkTemp, $DocMap, [string]$SevenZipExe, $Cert, [switch]$AllowUnsignedFallback) {
    $relVerDir = Join-Path $ReleasesDir "v$Version"; $relLatestDir = Join-Path $ReleasesDir "Latest"
    foreach ($d in @($relVerDir, $relLatestDir)) {
        if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
        New-Item -ItemType Directory -Force $d | Out-Null
    }
    $installerName = "MeadowValley-BackToEarth-SlateOne-04-Setup-v$Version-win-x64.exe"
    $installerPath = Join-Path $relVerDir $installerName
    Copy-Item -LiteralPath $BuiltInstallerPath -Destination $installerPath -Force
    Invoke-AuthenticodeSign -Certificate $Cert -PathToSign $installerPath -AllowFallback:$AllowUnsignedFallback
    foreach ($kv in $DocMap.GetEnumerator()) {
        $outDoc = Join-Path $relVerDir $kv.Key; Write-Utf8Text $outDoc $kv.Value; Assert-EndUserMarkdownClean @($outDoc)
    }
    $portableZipName = "MeadowValley-BackToEarth-SlateOne-04-v$Version-win-x64-Portable.zip"
    $portableZipPath = Join-Path $relVerDir $portableZipName
    $portableStage = Join-Path $WorkTemp "portable_stage"
    if (Test-Path -LiteralPath $portableStage) { Remove-Item -LiteralPath $portableStage -Recurse -Force }
    New-Item -ItemType Directory -Force $portableStage | Out-Null
    Copy-Item -Path (Join-Path $StageDir "*") -Destination $portableStage -Recurse -Force
    foreach ($kv in $DocMap.GetEnumerator()) { Write-Utf8Text (Join-Path $portableStage $kv.Key) $kv.Value }
    $badPortable = @(Get-ChildItem -Path $portableStage -Recurse -File | Where-Object { $_.Name -ilike "*-Setup-*.exe" -or $_.Name -ieq "AGENTS.md" })
    if ($badPortable.Count -gt 0) { throw "Portable staging violation: $($badPortable.FullName -join ', ')" }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($portableStage, $portableZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $payloadNames = @($installerName, $portableZipName, "README.md", "FEATURES.md", "RELEASE_NOTES.md", "CHANGELOG.md")
    $sumLines = foreach ($fn in $payloadNames) {
        "$((Get-FileHash -LiteralPath (Join-Path $relVerDir $fn) -Algorithm SHA256).Hash.ToLowerInvariant())  $fn"
    }
    [System.IO.File]::WriteAllText((Join-Path $relVerDir "SHA256SUMS.txt"), ($sumLines -join "`r`n") + "`r`n", [System.Text.Encoding]::ASCII)
    $allNames = @($payloadNames + @("SHA256SUMS.txt"))
    $actualCount = @(Get-ChildItem -LiteralPath $relVerDir -File).Count
    if ($actualCount -ne 7) { throw "Standard 28 §2 violation: expected strictly 7 files in '$relVerDir', found $actualCount." }
    foreach ($fn in $allNames) {
        $src = Join-Path $relVerDir $fn; $dst = Join-Path $relLatestDir $fn
        try { New-Item -ItemType HardLink -Path $dst -Target $src | Out-Null } catch { Copy-Item -LiteralPath $src -Destination $dst -Force }
    }
    foreach ($pair in @(@{ Zip = "v$Version.7z"; Dir = $relVerDir }, @{ Zip = "Latest.7z"; Dir = $relLatestDir })) {
        $arch = Join-Path $ReleasesDir $pair.Zip
        if (Test-Path -LiteralPath $arch) { Remove-Item -LiteralPath $arch -Force }
        Invoke-SevenZip $SevenZipExe @("a", "-t7z", "-mx=9", "-mmt=on", $arch, (Join-Path $pair.Dir "*"))
    }
    Prune-VersionDirectories -ParentDir $ReleasesDir -KeepVersionName "v$Version"
    Ensure-ReleaseHubJunctions -RootDir $RootDir -ReleasesDir $ReleasesDir
    return @{ RelVerDir = $relVerDir; InstallerPath = $installerPath; PortableZipPath = $portableZipPath }
}
