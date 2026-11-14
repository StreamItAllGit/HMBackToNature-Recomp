[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$Version,
    [Parameter(Mandatory = $false)]
    [string]$CertThumbprint = 'A5414BDD36F7F113C7B2356F189B7A43F69C35E6',
    [switch]$SkipBuild,
    [switch]$SkipAudit,
    [switch]$SkipSign,
    [switch]$DeployCanonical,
    [switch]$ConfirmCanonicalDeploy,
    [Parameter(Mandatory = $false)]
    [string]$CanonicalTargetDir
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$DevDir = Join-Path $RepoRoot 'Dev'
$PsHost = if ($PSVersionTable.PSEdition -eq 'Core') { 'pwsh' } else { 'powershell' }

function Resolve-ProjectsRoot {
    param([string]$Root)
    $grandParent = Split-Path -Parent (Split-Path -Parent $Root)
    if (-not [string]::IsNullOrWhiteSpace($grandParent) -and (Test-Path (Join-Path $grandParent 'SharedLibs'))) {
        return $grandParent
    }
    $driveRoot = [System.IO.Path]::GetPathRoot($Root)
    if (-not [string]::IsNullOrWhiteSpace($driveRoot)) {
        $probe = Join-Path $driveRoot 'Projects'
        if (Test-Path $probe) { return $probe }
    }
    $fallback = Join-Path 'D:\' 'Projects'
    if (Test-Path $fallback) { return $fallback }
    return $grandParent
}

function Resolve-ToolPath {
    param([string[]]$Candidates)
    foreach ($candidate in $Candidates) {
        if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path $candidate)) {
            return (Resolve-Path $candidate).Path
        }
    }
    return $null
}

function Invoke-CodeSign {
    param([string]$FilePath, [string]$Thumbprint)
    $cert = Get-Item "Cert:\CurrentUser\My\$Thumbprint" -ErrorAction SilentlyContinue
    if (-not $cert) {
        $cert = Get-ChildItem 'Cert:\CurrentUser\My' -CodeSigningCert -ErrorAction SilentlyContinue |
            Sort-Object NotAfter -Descending | Select-Object -First 1
    }
    if (-not $cert) {
        throw "No Authenticode code-signing certificate found in Cert:\CurrentUser\My (looked for $Thumbprint)."
    }
    $sig = Set-AuthenticodeSignature -Certificate $cert -HashAlgorithm SHA256 -FilePath $FilePath
    if ($sig.Status -eq 'HashMismatch') {
        throw "Authenticode signing failed for ${FilePath}: $($sig.Status) - $($sig.StatusMessage)"
    }
}

function Assert-ZeroRetailLeaks {
    param([string[]]$Directories)
    $forbiddenExts = @('.bin', '.cue', '.iso', '.chd', '.xa', '.mcr', '.rss', '.rst')
    $forbiddenNames = @(
        'SLUS_011.15', 'A_FILE.BIN', 'A_FILE.HDT', 'SYSTEM.CNF',
        'LICENSE_DATA.DAT', '01.XA', '02.XA', '03.XA', '04.XA'
    )
    $leaks = New-Object System.Collections.Generic.List[string]
    foreach ($dir in $Directories) {
        if (-not (Test-Path $dir)) { continue }
        Get-ChildItem -Path $dir -Recurse -File | ForEach-Object {
            if (($forbiddenExts -contains $_.Extension.ToLowerInvariant()) -or
                ($forbiddenNames -contains $_.Name.ToUpperInvariant())) {
                $leaks.Add($_.FullName)
            }
        }
    }
    if ($leaks.Count -gt 0) {
        throw "RETAIL_LEAK_COUNT=$($leaks.Count): forbidden retail files detected:`n$($leaks -join "`n")"
    }
    Write-Host '[OK] RETAIL_LEAK_COUNT = 0'
}

# 1. Resolve version and enforce fail-closed canonical deployment gate
[xml]$propsXml = Get-Content -Raw -Encoding UTF8 (Join-Path $DevDir 'Directory.Build.props')
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = ([string]$propsXml.Project.PropertyGroup.Version).Trim()
}
if ($DeployCanonical -and -not $ConfirmCanonicalDeploy) {
    throw 'Refusing canonical deployment without explicit -ConfirmCanonicalDeploy confirmation.'
}
if ($DeployCanonical -and ($Version -match '-(nightly|test)')) {
    throw "Refusing canonical deployment for non-production version tag '$Version'."
}

$manifestPath = Join-Path $DevDir 'module.recomp.json'
$manifestObj = Get-Content -Raw -Encoding UTF8 $manifestPath | ConvertFrom-Json
if ($manifestObj.version -ne $Version.Split('-')[0] -and $manifestObj.version -ne $Version) {
    throw "Version mismatch: Directory.Build.props='$Version' vs module.recomp.json='$($manifestObj.version)'."
}

$ProjectsRoot = Resolve-ProjectsRoot -Root $RepoRoot
$SetupExeName = "HMBackToNatureRecomp-Setup-v$Version-win-x64.exe"
$BuildOutDir = Join-Path $RepoRoot "Builds\v$Version"
$InstallersDir = Join-Path $RepoRoot 'Installers'
$ReleasesDir = Join-Path $RepoRoot 'Releases'
$ReleasesVersionDir = Join-Path $ReleasesDir "v$Version"
$ReleasesLatest = Join-Path $ReleasesDir 'Latest'

# 2. Resolve external tooling, bootstraps, and audit script
$SevenZipExe = Resolve-ToolPath @(
    (Join-Path $DevDir 'assets\native\7z.exe'),
    (Join-Path $ProjectsRoot 'SharedLibs\Tools\7zip\7z.exe'),
    (Join-Path $env:ProgramFiles '7-Zip\7z.exe')
)
$SevenZipDll = Resolve-ToolPath @(
    (Join-Path $DevDir 'assets\native\7z.dll'),
    (Join-Path $ProjectsRoot 'SharedLibs\Tools\7zip\7z.dll')
)
$SevenZipLicense = Resolve-ToolPath @( (Join-Path $DevDir 'assets\native\LICENSE-7ZIP.txt') )

$ReEngineBootstrap = Resolve-ToolPath @(
    (Join-Path $DevDir 'assets\bootstrap\reEngine-Setup-v0.1.3-win-x64.exe'),
    (Join-Path $ProjectsRoot 'SharedLibs\reEngine\v0.1.3\reEngine-Setup-v0.1.3-win-x64.exe')
)
$ReStationBootstrap = Resolve-ToolPath @(
    (Join-Path $DevDir 'assets\bootstrap\reStation-Setup-v0.1.5-win-x64.exe'),
    (Join-Path $ProjectsRoot 'SharedLibs\reStation\v0.1.5\reStation-Setup-v0.1.5-win-x64.exe')
)
$AuditScript = Resolve-ToolPath @(
    (Join-Path $ProjectsRoot 'Personal\Foundation\Dev\scripts\audit_installer.ps1'),
    (Join-Path $DevDir 'lib\Foundation\tools\audit_installer.ps1'),
    (Join-Path $env:USERPROFILE '.gemini\config\skills\release-packaging\scripts\audit_installer.ps1')
)
if (-not $SkipAudit -and -not $AuditScript) {
    throw 'Unable to locate audit_installer.ps1 in Foundation or release-packaging skill.'
}

# 3. Build solution and stage portable Builds\v<Version>\
if (-not $SkipBuild) {
    & dotnet build (Join-Path $DevDir 'HMBackToNatureRecomp.slnx') -c Release /warnaserror
    if ($LASTEXITCODE -ne 0) { throw "Solution build failed with exit code $LASTEXITCODE." }
}

if (Test-Path $BuildOutDir) { Remove-Item -Path $BuildOutDir -Recurse -Force }
$AppOutDir = Join-Path $BuildOutDir 'app'
$DataRomDir = Join-Path $BuildOutDir 'data\rom'
$ToolsOutDir = Join-Path $AppOutDir 'tools'
$AssetsOutDir = Join-Path $AppOutDir 'assets'
foreach ($d in @($BuildOutDir, $AppOutDir, $DataRomDir, $ToolsOutDir, $AssetsOutDir)) {
    New-Item -ItemType Directory -Path $d -Force | Out-Null
}
New-Item -ItemType File -Path (Join-Path $DataRomDir '.keep') -Force | Out-Null

$tempPublishRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("hmbtn-pub-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
$payloadZipPath = Join-Path $tempPublishRoot 'payload.zip'

try {
    New-Item -ItemType Directory -Path $tempPublishRoot -Force | Out-Null
    $launcherPub = Join-Path $tempPublishRoot 'launcher'
    & dotnet publish (Join-Path $DevDir 'src\HMBackToNatureRecomp.Launcher\HMBackToNatureRecomp.Launcher.csproj') `
        -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:Version=$Version -p:DebugType=none -p:DebugSymbols=false -o $launcherPub /warnaserror
    if ($LASTEXITCODE -ne 0) { throw "Launcher publish failed with exit code $LASTEXITCODE." }

    $modulePub = Join-Path $tempPublishRoot 'module'
    & dotnet build (Join-Path $DevDir 'src\HMBackToNatureRecomp.Module\HMBackToNatureRecomp.Module.csproj') `
        -c Release -p:Version=$Version -p:DebugType=none -p:DebugSymbols=false -o $modulePub /warnaserror
    if ($LASTEXITCODE -ne 0) { throw "Module build failed with exit code $LASTEXITCODE." }

    $launcherExe = Join-Path $launcherPub 'HMBackToNatureRecomp.exe'
    if (-not (Test-Path $launcherExe)) { throw "Published launcher binary missing: $launcherExe" }
    $launcherBytes = (Get-Item $launcherExe).Length
    if ($launcherBytes -ge 2MB) { throw "Slim launcher exceeded 2 MB limit ($launcherBytes bytes): $launcherExe" }
    if (-not $SkipSign) { Invoke-CodeSign -FilePath $launcherExe -Thumbprint $CertThumbprint }

    Copy-Item -Path $launcherExe -Destination (Join-Path $BuildOutDir 'HMBackToNatureRecomp.exe') -Force
    Copy-Item -Path $launcherExe -Destination (Join-Path $AppOutDir 'HMBackToNatureRecomp.exe') -Force

    Get-ChildItem -Path $modulePub -File | Where-Object {
        $_.Extension -in @('.dll', '.json') -and $_.Name -like 'HMBackToNatureRecomp*'
    } | ForEach-Object { Copy-Item -Path $_.FullName -Destination (Join-Path $AppOutDir $_.Name) -Force }

    Copy-Item -Path (Join-Path $RepoRoot 'AGENTS.md') -Destination (Join-Path $BuildOutDir 'AGENTS.md') -Force
    Copy-Item -Path (Join-Path $RepoRoot 'LICENSE') -Destination (Join-Path $AppOutDir 'LICENSE') -Force
    Copy-Item -Path $manifestPath -Destination (Join-Path $AppOutDir 'module.recomp.json') -Force

    $byoSha = Join-Path $DevDir 'assets\byo_media_sha256.json'
    if (Test-Path $byoSha) { Copy-Item -Path $byoSha -Destination (Join-Path $AppOutDir 'byo_media_sha256.json') -Force }
    foreach ($assetName in @('HMBackToNature-Recomp.ico', 'HMBackToNature-Recomp.png', 'HMBackToNature-Recomp.svg')) {
        $srcAsset = Join-Path $DevDir "assets\$assetName"
        if (Test-Path $srcAsset) { Copy-Item -Path $srcAsset -Destination (Join-Path $AssetsOutDir $assetName) -Force }
    }
    if ($SevenZipExe) { Copy-Item -Path $SevenZipExe -Destination (Join-Path $ToolsOutDir '7z.exe') -Force }
    if ($SevenZipDll) { Copy-Item -Path $SevenZipDll -Destination (Join-Path $ToolsOutDir '7z.dll') -Force }
    if ($SevenZipLicense) { Copy-Item -Path $SevenZipLicense -Destination (Join-Path $ToolsOutDir 'LICENSE-7ZIP.txt') -Force }

    Assert-ZeroRetailLeaks -Directories @($BuildOutDir)

    # 4. Pack payload.zip under temp staging and publish self-contained single-file Installer EXE
    if (Test-Path $payloadZipPath) { Remove-Item -Path $payloadZipPath -Force }
    Compress-Archive -Path (Join-Path $BuildOutDir '*') -DestinationPath $payloadZipPath -CompressionLevel Optimal

    $installerPub = Join-Path $tempPublishRoot 'installer'
    $pubArgs = @(
        'publish', (Join-Path $DevDir 'src\HMBackToNatureRecomp.Installer\HMBackToNatureRecomp.Installer.csproj'),
        '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true', "-p:Version=$Version",
        "-p:InstallerPayloadArchive=$payloadZipPath",
        '-p:DebugType=none', '-p:DebugSymbols=false', '-o', $installerPub, '/warnaserror'
    )
    if ($ReEngineBootstrap) { $pubArgs += "-p:ReEngineBootstrapExe=$ReEngineBootstrap" }
    if ($ReStationBootstrap) { $pubArgs += "-p:ReStationBootstrapExe=$ReStationBootstrap" }

    & dotnet @pubArgs
    if ($LASTEXITCODE -ne 0) { throw "Installer publish failed with exit code $LASTEXITCODE." }

    New-Item -ItemType Directory -Path $InstallersDir -Force | Out-Null
    $builtSetup = Join-Path $installerPub $SetupExeName
    if (-not (Test-Path $builtSetup)) { throw "Published installer missing: $builtSetup" }
    $finalSetupPath = Join-Path $InstallersDir $SetupExeName
    Copy-Item -Path $builtSetup -Destination $finalSetupPath -Force
    if (-not $SkipSign) { Invoke-CodeSign -FilePath $finalSetupPath -Thumbprint $CertThumbprint }
}
finally {
    if (Test-Path $tempPublishRoot) { Remove-Item -Path $tempPublishRoot -Recurse -Force }
}

# 5. Mirror to <WORKSPACE_ROOT>\Installers\, sanitize RELEASE_NOTES.md, and run audit_installer.ps1
$sharedInstallersDir = Join-Path $ProjectsRoot 'Installers'
New-Item -ItemType Directory -Path $sharedInstallersDir -Force | Out-Null
Get-ChildItem -Path $sharedInstallersDir -Filter 'HMBackToNatureRecomp*Setup-*.exe' -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -ne $SetupExeName } | Remove-Item -Force
Copy-Item -Path $finalSetupPath -Destination (Join-Path $sharedInstallersDir $SetupExeName) -Force

foreach ($relDir in @($ReleasesVersionDir, $ReleasesLatest)) {
    if (Test-Path $relDir) { Remove-Item -Path $relDir -Recurse -Force }
    & $PsHost -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'sanitize_release_docs.ps1') `
        -RepoRoot $RepoRoot -OutputDir $relDir -Version $Version -InstallerReleaseNotesDir $InstallersDir
    if ($LASTEXITCODE -ne 0) { throw "Release doc sanitization failed with exit code $LASTEXITCODE." }

    Copy-Item -Path $finalSetupPath -Destination (Join-Path $relDir $SetupExeName) -Force
    $sumLines = foreach ($fn in @($SetupExeName, 'README.md', 'FEATURES.md', 'RELEASE_NOTES.md', 'CHANGELOG.md')) {
        $hash = (Get-FileHash (Join-Path $relDir $fn) -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $fn"
    }
    [System.IO.File]::WriteAllText((Join-Path $relDir 'SHA256SUMS.txt'), ($sumLines -join "`r`n") + "`r`n", [System.Text.Encoding]::ASCII)

    if ((Get-ChildItem -Path $relDir -File).Count -ne 6) {
        throw "RELEASES_SIX_FILE_COUNT mismatch under ${relDir}: expected 6 files."
    }
}

if (-not $SkipAudit) {
    & $PsHost -NoProfile -ExecutionPolicy Bypass -File $AuditScript `
        -InstallerPath $InstallersDir -StagingDir $BuildOutDir -ExpectedVersion $Version
    if ($LASTEXITCODE -ne 0) { throw "Installer audit failed with exit code $LASTEXITCODE." }
}

Assert-ZeroRetailLeaks -Directories @($BuildOutDir, $InstallersDir, $ReleasesVersionDir, $ReleasesLatest)

if (-not $SevenZipExe) { throw '7z.exe is required to compress Releases archives.' }
foreach ($pair in @(
    @{ Dir = $ReleasesVersionDir; Out = (Join-Path $ReleasesDir "v$Version.7z") },
    @{ Dir = $ReleasesLatest; Out = (Join-Path $ReleasesDir 'Latest.7z') }
)) {
    if (Test-Path $pair.Out) { Remove-Item -Path $pair.Out -Force }
    & $SevenZipExe a -t7z -mx=9 -mmt=on $pair.Out (Join-Path $pair.Dir '*') | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "7z compression failed for $($pair.Out)." }
}

# Prune older unpacked Releases\v* folders beyond the newest 2
Get-ChildItem -Path $ReleasesDir -Directory | Where-Object { $_.Name -match '^v\d+\.\d+\.\d+' } |
    Sort-Object { try { [version]($_.Name.TrimStart('v').Split('-')[0]) } catch { [version]'0.0.0' } } -Descending |
    Select-Object -Skip 2 | ForEach-Object { Remove-Item -Path $_.FullName -Recurse -Force }

# 6. Gated Canonical Deployment (only with both -DeployCanonical and -ConfirmCanonicalDeploy)
if ($DeployCanonical -and $ConfirmCanonicalDeploy) {
    if ([string]::IsNullOrWhiteSpace($CanonicalTargetDir)) {
        $drive = [System.IO.Path]::GetPathRoot($ProjectsRoot)
        $CanonicalTargetDir = Join-Path $drive 'Programs\HMBackToNatureRecomp'
    }
    New-Item -ItemType Directory -Path $CanonicalTargetDir -Force | Out-Null
    Copy-Item -Path (Join-Path $BuildOutDir 'HMBackToNatureRecomp.exe') -Destination $CanonicalTargetDir -Force
    Copy-Item -Path (Join-Path $BuildOutDir 'AGENTS.md') -Destination $CanonicalTargetDir -Force
    $targetApp = Join-Path $CanonicalTargetDir 'app'
    if (Test-Path $targetApp) { Remove-Item -Path $targetApp -Recurse -Force }
    Copy-Item -Path $AppOutDir -Destination $targetApp -Recurse -Force
    $targetRom = Join-Path $CanonicalTargetDir 'data\rom'
    New-Item -ItemType Directory -Path $targetRom -Force | Out-Null
    if (-not (Test-Path (Join-Path $targetRom '.keep'))) {
        New-Item -ItemType File -Path (Join-Path $targetRom '.keep') -Force | Out-Null
    }
    Write-Host "[OK] Canonical production updated at $CanonicalTargetDir (user data/saves preserved)"
}

Write-Host "[OK] Release v$Version packaged: $BuildOutDir | $finalSetupPath | Releases\Latest.7z"
