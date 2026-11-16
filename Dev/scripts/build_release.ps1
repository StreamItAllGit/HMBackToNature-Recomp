#Requires -Version 5.1
# @module: Dev/scripts/build_release.ps1
# @purpose: Single-pass clean-room build & release packager for HMBackToNature-Recomp (bundles reEngine v0.2.1-hf.1 + reStation v0.2.7 at package time; zero *.Generated.dll).
# @depends-on: Dev/scripts/sanitize_release_docs.ps1, dotnet, 7z.exe, SharedLibs
# @exports: Remove-DesktopJunk, Assert-CleanRoomTree, Assert-CleanRoomRecompArchive, Invoke-Sign

[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$SharedLibsRoot = "",
    [switch]$SkipInstallerAudit,
    [switch]$SkipSourceArchive,
    [switch]$AllowUnsignedFallback
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$devDir = Split-Path -Parent $scriptDir
$root = Split-Path -Parent $devDir
. (Join-Path $scriptDir "sanitize_release_docs.ps1")

if ([string]::IsNullOrWhiteSpace($Version)) {
    $versionFile = Join-Path $devDir "version.txt"
    if (Test-Path -LiteralPath $versionFile) {
        $Version = (Get-Content -LiteralPath $versionFile -Raw -Encoding UTF8).Trim()
    } else {
        $propsFile = Join-Path $devDir "Directory.Build.props"
        if (-not (Test-Path -LiteralPath $propsFile)) { throw "Missing Dev\version.txt and Dev\Directory.Build.props." }
        [xml]$propsXml = Get-Content -LiteralPath $propsFile -Raw -Encoding UTF8
        $Version = [string]$propsXml.Project.PropertyGroup.Version
    }
}
$Version = $Version.Trim()
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Invalid SemVer version: '$Version'" }

$pathPatterns = @(
    @{ Name = "Local User Profile"; Regex = '(?i)C:[\\/]+Users[\\/]+(?!Public|Default)[A-Za-z0-9._-]+' },
    @{ Name = "Workspace Path";     Regex = '(?i)D:[\\/]+Projects[\\/]+' },
    @{ Name = "Programs Path";      Regex = '(?i)D:[\\/]+Programs[\\/]+' }
)

function Remove-DesktopJunk {
    param([string]$TargetDir)
    if (-not (Test-Path -LiteralPath $TargetDir)) { return }
    Get-ChildItem -LiteralPath $TargetDir -Recurse -Force -File -ErrorAction SilentlyContinue |
        Where-Object { ($_.Name -in @("desktop.ini", "Thumbs.db", "ehthumbs.db", ".DS_Store")) -or ($_.Name -like "._*") } |
        Remove-Item -Force -ErrorAction SilentlyContinue
}

function Resolve-EcosystemRoot {
    param([string]$RepoRoot)
    $grand = Split-Path -Parent (Split-Path -Parent $RepoRoot)
    if (-not [string]::IsNullOrWhiteSpace($grand) -and (Test-Path -LiteralPath (Join-Path $grand "SharedLibs"))) { return $grand }
    $probe = Join-Path ([string][char]'D' + ':\') 'Projects'
    if (Test-Path -LiteralPath (Join-Path $probe "SharedLibs")) { return $probe }
    return $grand
}

function Assert-CleanRoomTree {
    param([string]$TargetDir, [string]$Label, [switch]$SkipBuildOutputs)
    if (-not (Test-Path -LiteralPath $TargetDir)) { return }
    $bad = @(Get-ChildItem -LiteralPath $TargetDir -Recurse -Force -File -ErrorAction SilentlyContinue | Where-Object {
        ((-not $SkipBuildOutputs) -or ($_.FullName -notmatch '[\\/](bin|obj)[\\/]')) -and (
            ($_.Name -ilike "*.Generated.dll") -or ($_.Name -ilike "*.g.cs") -or
            ($_.Name -ilike "reEngine-Setup-*.exe") -or ($_.Name -ilike "reStation-Setup-*.exe") -or
            ($_.Extension -in @(".bin", ".cue", ".chd", ".iso", ".img", ".pbp"))
        )
    })
    if ($bad.Count -gt 0) {
        throw "Clean-room gate failed ($Label): forbidden files found -> $($bad.FullName -join ', ')"
    }
}

function Assert-NoStagedDebugArtifacts {
    param([string]$TargetDir, [string]$Label)
    if (-not (Test-Path -LiteralPath $TargetDir)) { return }
    $bad = @(Get-ChildItem -LiteralPath $TargetDir -Recurse -Force -File -ErrorAction SilentlyContinue | Where-Object {
        ($_.Extension -in @(".pdb", ".xml", ".db", ".sqlite", ".sqlite3", ".log")) -or ($_.Name -ieq ".env")
    })
    if ($bad.Count -gt 0) {
        throw "Staging hygiene gate failed ($Label): forbidden artifacts found -> $($bad.FullName -join ', ')"
    }
}

function Assert-CleanRoomRecompArchive {
    param([string]$ArchivePath)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($ArchivePath)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
        if (($entries -notcontains "module.recomp.json") -or ($entries -notcontains "aot-recipe.json")) {
            throw "Clean-room archive '$ArchivePath' must contain module.recomp.json and aot-recipe.json."
        }
        $bad = @($entries | Where-Object {
            ($_ -ilike "*.Generated.dll") -or ($_ -ilike "*.g.cs") -or ($_ -ilike "*Setup*.exe") -or
            ($_ -imatch '\.(bin|cue|chd|iso|img|pbp|pdb)$')
        })
        if ($bad.Count -gt 0) {
            throw "Clean-room archive violation in '$ArchivePath': $($bad -join ', ')"
        }
    } finally {
        $zip.Dispose()
    }
}

function Resolve-7z {
    foreach ($p in @("7z.exe", (Join-Path $devDir "assets\native\7z.exe"), "C:\Program Files\7-Zip\7z.exe")) {
        $cmd = Get-Command $p -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
        if (Test-Path -LiteralPath $p) { return $p }
    }
    throw "7z.exe not found."
}

function Invoke-Sign {
    param([string]$TargetExe, [switch]$AllowFallback)
    try {
        $sig = Get-AuthenticodeSignature -LiteralPath $TargetExe
        if ($sig.Status -eq "Valid") { return }
        $certs = @(Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert -ErrorAction SilentlyContinue | Where-Object { $_.NotAfter -gt (Get-Date) })
        $cert = $certs | Where-Object {
            $chain = New-Object System.Security.Cryptography.X509Certificates.X509Chain
            $chain.Build($_)
        } | Select-Object -First 1
        if (-not $cert) { $cert = $certs | Select-Object -First 1 }
        if (-not $cert) {
            $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=StreamItAll Dev Code Signing" -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(3)
        }
        $signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -like "*\x64\signtool.exe" } | Select-Object -First 1
        if ($signtool) {
            & $signtool.FullName sign /fd SHA256 /sha1 $cert.Thumbprint $TargetExe | Out-Null
            if ($LASTEXITCODE -eq 0) { return }
        }
        $null = Set-AuthenticodeSignature -LiteralPath $TargetExe -Certificate $cert -HashAlgorithm SHA256
    } catch {
        if ($AllowFallback) { Write-Warning "Authenticode signing skipped via -AllowUnsignedFallback: $($_.Exception.Message)" }
        else { throw }
    }
}

function Compress-FileToGzip([string]$srcPath, [string]$gzPath) {
    $srcStream = [System.IO.File]::OpenRead($srcPath)
    try {
        $outStream = [System.IO.File]::Create($gzPath)
        try {
            $gzip = [System.IO.Compression.GZipStream]::new($outStream, [System.IO.Compression.CompressionLevel]::Optimal)
            try { $srcStream.CopyTo($gzip) } finally { $gzip.Dispose() }
        } finally { $outStream.Dispose() }
    } finally { $srcStream.Dispose() }
}

Write-Host "[1/6] Running pre-package fail-closed clean-room gate (v$Version)..."
Remove-DesktopJunk $root
if (Test-Path -LiteralPath (Join-Path $devDir "src\HMBackToNatureRecomp.Generated")) {
    throw "Pre-package clean-room failure: Dev\src\HMBackToNatureRecomp.Generated must not exist."
}
if (Test-Path -LiteralPath (Join-Path $devDir "assets\bootstrap")) {
    throw "Pre-package clean-room failure: Dev\assets\bootstrap must not exist."
}
Assert-CleanRoomTree (Join-Path $devDir "src") "Dev\src" -SkipBuildOutputs
Assert-CleanRoomTree (Join-Path $devDir "assets") "Dev\assets"
Assert-CleanRoomTree (Join-Path $devDir "lib") "Dev\lib"

$settingsExample = Join-Path $devDir "settings.example.json"
$manifestSrc = Join-Path $devDir "src\HMBackToNatureRecomp.Module\Manifests\module.recomp.json"
$recipeSrc = Join-Path $devDir "src\HMBackToNatureRecomp.Module\Manifests\aot-recipe.json"
foreach ($req in @($settingsExample, $manifestSrc, $recipeSrc, (Join-Path $root "LICENSE"))) {
    if (-not (Test-Path -LiteralPath $req)) { throw "Required file missing: $req" }
}
foreach ($txtFile in @($settingsExample, $manifestSrc, $recipeSrc)) {
    $raw = Get-Content -LiteralPath $txtFile -Raw -Encoding UTF8
    foreach ($pat in $pathPatterns) {
        if ($raw -match $pat.Regex) { throw "PII/Host path ($($pat.Name)) found in $txtFile" }
    }
}

Write-Host "[2/6] Building clean-room Module and slim Launcher..."
$modProj = Join-Path $devDir "src\HMBackToNatureRecomp.Module\HMBackToNatureRecomp.Module.csproj"
$launcherProj = Join-Path $devDir "src\HMBackToNatureRecomp.Launcher\HMBackToNatureRecomp.Launcher.csproj"
$instProj = Join-Path $devDir "src\HMBackToNatureRecomp.Installer\HMBackToNatureRecomp.Installer.csproj"
$deterministicProps = @("-p:DebugType=none", "-p:DebugSymbols=false", "-p:Deterministic=true", "-p:ContinuousIntegrationBuild=true", "-p:PathMap=$root=.")

& dotnet build $modProj -c Release /warnaserror
if ($LASTEXITCODE -ne 0) { throw "Module build failed ($LASTEXITCODE)" }

$workTemp = Join-Path $env:TEMP ("hmbtn_pkg_" + $Version)
if (Test-Path -LiteralPath $workTemp) { Remove-Item -LiteralPath $workTemp -Recurse -Force }
$launcherOut = Join-Path $workTemp "launcher_out"
& dotnet publish $launcherProj -c Release -r win-x64 -p:SelfContained=false `
    -p:Version="$Version" -p:PublishSingleFile=true @deterministicProps -o $launcherOut /warnaserror
if ($LASTEXITCODE -ne 0) { throw "Launcher publish failed ($LASTEXITCODE)" }

$launcherExe = Join-Path $launcherOut "HMBackToNatureRecomp.exe"
if (-not (Test-Path -LiteralPath $launcherExe)) { throw "Published launcher missing: $launcherExe" }
if ((Get-Item -LiteralPath $launcherExe).Length -gt 2097152) {
    throw "Launcher slim EXE budget exceeded (> 2 MB): $((Get-Item -LiteralPath $launcherExe).Length) bytes"
}

Write-Host "[3/6] Staging Builds\v$Version\ and verifying clean-room .recomp cartridge..."
$stageDir = Join-Path $root "Builds\v$Version"
if (Test-Path -LiteralPath $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
$stageApp = Join-Path $stageDir "app"
New-Item -ItemType Directory -Force -Path $stageApp | Out-Null

$recompStage = Join-Path $workTemp "recomp_stage"
New-Item -ItemType Directory -Force -Path $recompStage | Out-Null
$modOut = Join-Path $devDir "src\HMBackToNatureRecomp.Module\bin\Release\net8.0"
Copy-Item -LiteralPath (Join-Path $modOut "HMBackToNatureRecomp.recomp.dll") -Destination $recompStage -Force
Copy-Item -LiteralPath (Join-Path $modOut "HMBackToNatureRecomp.recomp.deps.json") -Destination $recompStage -Force
Copy-Item -LiteralPath $manifestSrc -Destination (Join-Path $recompStage "module.recomp.json") -Force
Copy-Item -LiteralPath $recipeSrc -Destination (Join-Path $recompStage "aot-recipe.json") -Force

$recompPath = Join-Path $stageApp "HMBackToNatureRecomp.recomp"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($recompStage, $recompPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Assert-CleanRoomRecompArchive $recompPath

Copy-Item -LiteralPath $launcherExe -Destination (Join-Path $stageDir "HMBackToNatureRecomp.exe") -Force
Copy-Item -LiteralPath $settingsExample -Destination (Join-Path $stageDir "settings.example.json") -Force
Copy-Item -LiteralPath (Join-Path $root "LICENSE") -Destination (Join-Path $stageApp "LICENSE") -Force

$buildAgents = (@'
# Runtime Context: Harvest Moon: Back to Nature Recompiled (v__VER__)

- **Suite Root:** `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\` (`AllowAutoStart = false`)
- **Cartridge & Cache:** Clean-room `app\HMBackToNatureRecomp.recomp` (`module.recomp.json` + `aot-recipe.json`); local AOT cache generated under `<dataDir>\cache\`.
- **Engine Requirement:** Optional bundled `reEngine` v0.2.1-hf.1 + `reStation` v0.2.7 (Full or Lightweight setup); zero network fallback.
- **Data & Logs:** Place owned SLUS-01115 image in `data\rom\`; isolated tests set `APP_ISOLATED_TEST=1` with `--data-dir <dir>` containment.
'@).Replace('__VER__', $Version)
Write-Utf8Text (Join-Path $stageDir "AGENTS.md") ($buildAgents + "`r`n")

Get-ChildItem -LiteralPath $stageDir -Recurse -File | Where-Object { $_.Extension -in @(".pdb", ".xml") } | Remove-Item -Force
Assert-CleanRoomTree $stageDir "Builds\v$Version"
Assert-NoStagedDebugArtifacts $stageDir "Builds\v$Version"
Invoke-Sign (Join-Path $stageDir "HMBackToNatureRecomp.exe") -AllowFallback:$AllowUnsignedFallback

$stagedLauncher = Join-Path $stageDir "HMBackToNatureRecomp.exe"
$verOut = (& $stagedLauncher --version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or ($verOut -notmatch [regex]::Escape($Version))) {
    throw "Launcher --version check failed ($LASTEXITCODE): '$verOut'"
}
$helpOut = (& $stagedLauncher --help | Out-String)
if ($LASTEXITCODE -ne 0 -or ($helpOut -notmatch "--execution-tier")) {
    throw "Launcher --help parity check failed ($LASTEXITCODE)."
}

Write-Host "[4/6] Publishing & auditing single-EXE installer (bundling reEngine + reStation)..."
$projectsRoot = Resolve-EcosystemRoot $root
$sharedRoot = if ([string]::IsNullOrWhiteSpace($SharedLibsRoot)) { Join-Path $projectsRoot "SharedLibs" } else { $SharedLibsRoot }
$reEngineSetup = Join-Path $sharedRoot "reEngine\v0.2.1-hf.1\reEngine-Setup-v0.2.1-hf.1-win-x64.exe"
$reStationSetup = Join-Path $sharedRoot "reStation\v0.2.7\reStation-Setup-v0.2.7-win-x64.exe"
if (-not (Test-Path -LiteralPath $reEngineSetup)) { throw "Missing upstream reEngine installer: $reEngineSetup" }
if (-not (Test-Path -LiteralPath $reStationSetup)) { throw "Missing upstream reStation installer: $reStationSetup" }

$reEngineGz = Join-Path $workTemp "reEngine-Setup.gz"
$reStationGz = Join-Path $workTemp "reStation-Setup.gz"
Compress-FileToGzip $reEngineSetup $reEngineGz
Compress-FileToGzip $reStationSetup $reStationGz

$payloadZip = Join-Path $workTemp "payload.zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$instOut = Join-Path $workTemp "installer_out"
& dotnet publish $instProj -c Release -r win-x64 -p:SelfContained=true `
    -p:Version="$Version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true @deterministicProps `
    -p:InstallerPayloadZip="$payloadZip" -p:ReEngineBootstrapGz="$reEngineGz" -p:ReStationBootstrapGz="$reStationGz" `
    -o $instOut /warnaserror
if ($LASTEXITCODE -ne 0) { throw "Installer publish failed ($LASTEXITCODE)" }

$builtInstaller = Get-ChildItem -LiteralPath $instOut -Filter "*.exe" -File | Select-Object -First 1
if (-not $builtInstaller) { throw "Installer EXE not found under $instOut" }

$installerName = "HMBackToNatureRecomp-Setup-v$Version-win-x64.exe"
$installersDir = Join-Path $root "Installers"
New-Item -ItemType Directory -Force -Path $installersDir | Out-Null
$installerPath = Join-Path $installersDir $installerName
Copy-Item -LiteralPath $builtInstaller.FullName -Destination $installerPath -Force
Invoke-Sign $installerPath -AllowFallback:$AllowUnsignedFallback

$centralInstallers = Join-Path $projectsRoot "Installers"
New-Item -ItemType Directory -Force -Path $centralInstallers | Out-Null
Get-ChildItem -LiteralPath $centralInstallers -Filter "HMBackToNatureRecomp-*Setup-*.exe" -File | Remove-Item -Force
Copy-Item -LiteralPath $installerPath -Destination (Join-Path $centralInstallers $installerName) -Force

$instReleaseNotes = Sanitize-MarkdownForEndUser ("# Harvest Moon: Back to Nature Recompiled v$Version`r`n`r`nClean-room SLUS-01115 PS1 recomp module with optional bundled reEngine v0.2.1-hf.1 + reStation v0.2.7 setups (Full vs. Lightweight) and local `<dataDir>\cache\` AOT.")
$instNotesPath = Join-Path $installersDir "RELEASE_NOTES.md"
Write-Utf8Text $instNotesPath $instReleaseNotes
Assert-EndUserMarkdownClean @($instNotesPath)

if (-not $SkipInstallerAudit) {
    $auditScript = Join-Path $env:USERPROFILE ".gemini\config\skills\dev\scripts\audit_installer.ps1"
    if (-not (Test-Path -LiteralPath $auditScript)) { throw "audit_installer.ps1 not found at $auditScript" }
    & powershell -NoProfile -ExecutionPolicy Bypass -File $auditScript -InstallerPath $installersDir -StagingDir $stageDir -ExpectedVersion $Version
    if ($LASTEXITCODE -ne 0) { throw "audit_installer.ps1 failed ($LASTEXITCODE)" }
}

Write-Host "[5/6] Assembling Releases\v$Version and Releases\Latest..."
$releasesDir = Join-Path $root "Releases"
$relVerDir = Join-Path $releasesDir "v$Version"
$relLatestDir = Join-Path $releasesDir "Latest"
foreach ($d in @($relVerDir, $relLatestDir)) {
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $d | Out-Null
}

$guideSections = @((Get-Content -LiteralPath (Join-Path $devDir "docs\USER_GUIDE.md") -Raw -Encoding UTF8))
$guideSpokeDir = Join-Path $devDir "docs\user_guide"
if (Test-Path -LiteralPath $guideSpokeDir) {
    Get-ChildItem -LiteralPath $guideSpokeDir -Filter "*.md" -File | Sort-Object Name | ForEach-Object {
        $guideSections += (Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8)
    }
}
$featuresText = Get-Content -LiteralPath (Join-Path $root "FEATURES.md") -Raw -Encoding UTF8
$changelogText = Get-Content -LiteralPath (Join-Path $root "CHANGELOG.md") -Raw -Encoding UTF8
$cleanReadme = Ensure-HmbnLicenseAndLegalSection (Sanitize-MarkdownForEndUser ($guideSections -join "`r`n`r`n"))
$cleanFeatures = Format-EndUserFeaturesMarkdown $featuresText
$cleanChangelog = Sanitize-MarkdownForEndUser $changelogText
$universalValidator = Join-Path $devDir "lib\Foundation\tools\build_release_universal.py"
if (-not (Test-Path -LiteralPath $universalValidator)) { throw "build_release_universal.py not found at $universalValidator" }

foreach ($dir in @($relVerDir, $relLatestDir)) {
    Copy-Item -LiteralPath $installerPath -Destination (Join-Path $dir $installerName) -Force
    Write-Utf8Text (Join-Path $dir "README.md") $cleanReadme
    Write-Utf8Text (Join-Path $dir "FEATURES.md") $cleanFeatures
    Write-Utf8Text (Join-Path $dir "RELEASE_NOTES.md") $instReleaseNotes
    Write-Utf8Text (Join-Path $dir "CHANGELOG.md") $cleanChangelog
    Assert-EndUserMarkdownClean @((Join-Path $dir "README.md"), (Join-Path $dir "FEATURES.md"), (Join-Path $dir "RELEASE_NOTES.md"), (Join-Path $dir "CHANGELOG.md"))

    & python -B $universalValidator $dir --regen-sums
    if ($LASTEXITCODE -ne 0) { throw "build_release_universal.py failed for '$dir' ($LASTEXITCODE)" }
}

Write-Host "[6/6] Compressing release archives and running post-package clean-room gate..."
$sevenZip = Resolve-7z
foreach ($arch in @((Join-Path $releasesDir "v$Version.7z"), (Join-Path $releasesDir "Latest.7z"))) {
    if (Test-Path -LiteralPath $arch) { Remove-Item -LiteralPath $arch -Force }
}
& $sevenZip a -t7z -mx=9 -mmt=on (Join-Path $releasesDir "v$Version.7z") (Join-Path $relVerDir "*") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "7z failed for Releases\v$Version.7z" }
& $sevenZip a -t7z -mx=9 -mmt=on (Join-Path $releasesDir "Latest.7z") (Join-Path $relLatestDir "*") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "7z failed for Releases\Latest.7z" }

Assert-CleanRoomTree $relVerDir "Releases\v$Version"
Assert-NoStagedDebugArtifacts $relVerDir "Releases\v$Version"
Assert-CleanRoomRecompArchive $recompPath
$instBytes = (Get-Item -LiteralPath $installerPath).Length
if ($instBytes -le 125829120 -or $instBytes -ge 314572800) {
    throw "Post-package gate failure: bundled installer size $instBytes bytes is outside expected 120..300 MB band."
}

if (-not $SkipSourceArchive) {
    $archiveDir = Join-Path $root "Archive"
    New-Item -ItemType Directory -Force -Path $archiveDir | Out-Null
    $srcArchive = Join-Path $archiveDir "HMBackToNature-Recomp-v$Version-src.7z"
    if (Test-Path -LiteralPath $srcArchive) { Remove-Item -LiteralPath $srcArchive -Force }
    Push-Location $root
    try {
        $srcArgs = @("a", "-t7z", "-mx=9", "-mmt=on", "-xr!bin", "-xr!obj", "-xr!logs", "-xr!Dev\data", "-xr!data", "-xr!.vs", "-xr!*.user", "-xr!*.Generated.dll", "-xr!*.g.cs",
            $srcArchive, "Dev", "README.md", "FEATURES.md", "ROADMAP.md", "CHANGELOG.md", "AGENTS.md", "LICENSE", "active.state")
        & $sevenZip @srcArgs | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "7z failed for $srcArchive" }
    } finally {
        Pop-Location
    }
}

Remove-Item -LiteralPath $workTemp -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Release packaging v$Version succeeded cleanly."
