# @module: HMBackToNatureRecomp.Scripts.ReliftSlus01115
# @purpose: Clean-room reStation v0.1.5 lifting script for SLUS_011.15 and its 13 A_FILE overlays using read-only -CorpusRoot inputs.
# @depends-on: HMBackToNatureRecomp.Module.Contracts.Slus01115ModuleConstants, reStation.Compiler, reStation.Contracts, dotnet
# @exports: Dev/scripts/relift_slus01115.ps1

[CmdletBinding()]
param(
    [string]$CorpusRoot = "<WORKSPACE_ROOT>\Research\HarvestMoonBackToNature-PlayStation\Corpus\standalone",
    [string]$OutDir = "",
    [string]$CompilerDir = "",
    [switch]$VerifyOnly,
    [switch]$Help
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ($Help) {
    Write-Output "Usage: .\Dev\scripts\relift_slus01115.ps1 [-CorpusRoot <path>] [-OutDir <path>] [-CompilerDir <path>] [-VerifyOnly]"
    exit 0
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$constantsPath = Join-Path $repoRoot "Dev\src\HMBackToNatureRecomp.Module\Contracts\Slus01115ModuleConstants.cs"
if (-not (Test-Path -LiteralPath $constantsPath)) { throw "Missing module constants: $constantsPath" }
if (-not (Test-Path -LiteralPath $CorpusRoot)) { throw "CorpusRoot not found: $CorpusRoot" }
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "Dev\src\HMBackToNatureRecomp.Generated\Modules"
}

function Resolve-CompilerHome([string]$explicitDir, [string]$root) {
    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($explicitDir)) { $candidates += $explicitDir }
    $candidates += @(
        (Join-Path $root "Dev\lib\reStation"),
        "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\lib\reStation",
        "<WORKSPACE_ROOT>\SharedLibs\reStation\v0.1.5"
    )
    $selectedExe = $null
    $selectedLib = $null
    foreach ($dir in $candidates) {
        if (-not (Test-Path -LiteralPath $dir)) { continue }
        $exe = Join-Path $dir "reStation.Compiler.exe"
        $dll = Join-Path $dir "reStation.Compiler.dll"
        $contracts = Join-Path $dir "reStation.Contracts.dll"
        if ((Test-Path -LiteralPath $exe) -and -not $selectedExe) { $selectedExe = $exe }
        if ((Test-Path -LiteralPath $dll) -and (Test-Path -LiteralPath $contracts) -and -not $selectedLib) { $selectedLib = $dir }
    }
    if (-not $selectedLib) {
        throw "Failed to resolve reStation.Compiler.dll + reStation.Contracts.dll in: $($candidates -join '; ')"
    }
    return [PSCustomObject]@{ ExePath = $selectedExe; LibDir = (Resolve-Path -LiteralPath $selectedLib).Path }
}

$compiler = Resolve-CompilerHome $CompilerDir $repoRoot
Write-Host ("Compiler lib : {0}" -f $compiler.LibDir)
Write-Host ("Compiler exe : {0}" -f ($(if ($compiler.ExePath) { $compiler.ExePath } else { "(excluded in worktree; invoking reStation.Compiler.dll via dotnet)" })))
Write-Host ("Corpus root  : {0}" -f (Resolve-Path -LiteralPath $CorpusRoot).Path)

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("hmbtn_relift_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null

$csproj = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="__CONSTANTS_PATH__" Link="Slus01115ModuleConstants.cs" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include="reStation.Compiler"><HintPath>__LIB_DIR__\reStation.Compiler.dll</HintPath></Reference>
    <Reference Include="reStation.Contracts"><HintPath>__LIB_DIR__\reStation.Contracts.dll</HintPath></Reference>
    <Reference Include="reStation.Core"><HintPath>__LIB_DIR__\reStation.Core.dll</HintPath></Reference>
    <Reference Include="Foundation.Core"><HintPath>__LIB_DIR__\Foundation.Core.dll</HintPath></Reference>
    <Reference Include="Foundation.Retro"><HintPath>__LIB_DIR__\Foundation.Retro.dll</HintPath></Reference>
  </ItemGroup>
</Project>
'@
$csproj = $csproj.Replace("__CONSTANTS_PATH__", $constantsPath).Replace("__LIB_DIR__", $compiler.LibDir)

$driverCs = @'
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using HMBackToNatureRecomp.Module.Contracts;
using reStation.Compiler;

string corpusRoot = args[0];
string outDir = args[1];
bool verifyOnly = bool.Parse(args[2]);

static (string Folder, string Class) MapModuleNames(Slus01115BinarySpec spec)
{
    if (!spec.IsOverlay) return ("Slus01115", "Slus01115Module");
    string stem = Path.GetFileNameWithoutExtension(spec.PartName); // e.g. OVL_part08_id04
    string[] parts = stem.Split('_', StringSplitOptions.RemoveEmptyEntries);
    string suffix = string.Concat(parts.Skip(1).Select(p => char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));
    string name = "Ovl" + suffix;
    return (name, name + "Module");
}

static byte[] SlicePsExeText(byte[] exeBytes, uint textStart, int textSize)
{
    if (exeBytes.Length < 0x800) throw new InvalidDataException("PS-EXE shorter than 0x800 header.");
    uint tAddr = BitConverter.ToUInt32(exeBytes, 0x18);
    int off = 0x800 + checked((int)(textStart - tAddr));
    if (off < 0 || off + textSize > exeBytes.Length)
        throw new InvalidDataException($"PS-EXE slice out of range: off={off}, len={textSize}, fileLen={exeBytes.Length}");
    return exeBytes.AsSpan(off, textSize).ToArray();
}

static byte[] LoadOverlayTextSlice(string corpusRoot, Slus01115BinarySpec spec)
{
    string hdtPath = Path.Combine(corpusRoot, "disc", "files", "A_FILE.HDT");
    string binPath = Path.Combine(corpusRoot, "disc", "files", "A_FILE.BIN");
    if (File.Exists(hdtPath) && File.Exists(binPath))
    {
        byte[] hdt = File.ReadAllBytes(hdtPath);
        int pid = spec.PartitionIndex;
        int entryOff = pid * 4;
        if (entryOff + 8 > hdt.Length) throw new InvalidDataException($"Partition {pid} missing in A_FILE.HDT.");
        uint partStart = BitConverter.ToUInt32(hdt, entryOff);
        uint partEnd = BitConverter.ToUInt32(hdt, entryOff + 4);
        int partLen = checked((int)(partEnd - partStart));
        if (partLen != spec.BinarySizeBytes)
            throw new InvalidDataException($"{spec.PartName} size {partLen} != expected {spec.BinarySizeBytes}.");
        using FileStream fs = File.OpenRead(binPath);
        byte[] raw = new byte[partLen];
        fs.Seek(partStart, SeekOrigin.Begin);
        fs.ReadExactly(raw);
        int textOff = checked((int)(spec.TextStartAddress - spec.SlotBaseRamAddress));
        return raw.AsSpan(textOff, spec.TextSizeBytes).ToArray();
    }

    string partNum = spec.PartitionIndex.ToString("D2", CultureInfo.InvariantCulture);
    string[] rawCandidates =
    [
        Path.Combine(corpusRoot, "A_FILE", $"PART{partNum}", $"part_{partNum}.bin"),
        Path.Combine(corpusRoot, "A_FILE", $"PART{partNum}.BIN"),
        Path.Combine(corpusRoot, "A_FILE", $"part_{partNum}.bin"),
    ];
    foreach (string candidate in rawCandidates)
    {
        if (!File.Exists(candidate)) continue;
        byte[] raw = File.ReadAllBytes(candidate);
        int textOff = checked((int)(spec.TextStartAddress - spec.SlotBaseRamAddress));
        return raw.AsSpan(textOff, spec.TextSizeBytes).ToArray();
    }

    string ovlExe = Path.Combine(corpusRoot, "overlays", spec.PartName);
    if (File.Exists(ovlExe)) return SlicePsExeText(File.ReadAllBytes(ovlExe), spec.TextStartAddress, spec.TextSizeBytes);
    throw new FileNotFoundException($"Could not locate retail overlay source for {spec.PartName} under {corpusRoot}");
}

static byte[] LoadTextSlice(string corpusRoot, Slus01115BinarySpec spec)
{
    if (!spec.IsOverlay)
    {
        string primary = File.Exists(Path.Combine(corpusRoot, "disc", "files", spec.PartName))
            ? Path.Combine(corpusRoot, "disc", "files", spec.PartName)
            : Path.Combine(corpusRoot, spec.PartName);
        if (!File.Exists(primary)) throw new FileNotFoundException($"Primary executable not found under {corpusRoot}");
        return SlicePsExeText(File.ReadAllBytes(primary), spec.TextStartAddress, spec.TextSizeBytes);
    }
    return LoadOverlayTextSlice(corpusRoot, spec);
}

static List<GeneratedFnSpec> LoadFunctions(string corpusRoot, Slus01115BinarySpec spec)
{
    var list = new List<GeneratedFnSpec>(spec.FunctionCount);
    string decompJson = Path.Combine(corpusRoot, "decompiled", spec.PartName, "functions.json");
    if (File.Exists(decompJson))
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(decompJson));
        foreach (JsonElement fn in doc.RootElement.GetProperty("functions").EnumerateArray())
        {
            if (fn.TryGetProperty("is_psyq_sdk", out JsonElement psyq) && psyq.GetBoolean()) continue;
            uint addr = Convert.ToUInt32(fn.GetProperty("address").GetString()!, 16);
            uint size = fn.GetProperty("size").GetUInt32();
            list.Add(new GeneratedFnSpec(addr, $"Fn_{addr:X8}", addr + size));
        }
    }
    else
    {
        string fallback = Path.GetFullPath(Path.Combine(corpusRoot, "..", "..", "Dev", "schemas", "functions_catalog.json"));
        if (!File.Exists(fallback)) throw new FileNotFoundException($"Missing decompiled/{spec.PartName}/functions.json and fallback {fallback}");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(fallback));
        var starts = new List<uint>();
        foreach (JsonElement fn in doc.RootElement.EnumerateArray())
        {
            if (!string.Equals(fn.GetProperty("program").GetString(), spec.PartName, StringComparison.Ordinal)) continue;
            starts.Add(Convert.ToUInt32(fn.GetProperty("address").GetString()!, 16));
        }
        starts.Sort();
        for (int i = 0; i < starts.Count; i++)
        {
            uint end = i + 1 < starts.Count ? starts[i + 1] : spec.TextEndAddress;
            list.Add(new GeneratedFnSpec(starts[i], $"Fn_{starts[i]:X8}", end));
        }
    }

    list = list.OrderBy(f => f.Addr).ToList();
    if (list.Count != spec.FunctionCount)
        throw new InvalidDataException($"{spec.PartName} function count {list.Count} != expected {spec.FunctionCount}.");
    for (int i = 0; i < list.Count; i++)
    {
        GeneratedFnSpec cur = list[i];
        if ((cur.Addr & 3U) != 0 || (cur.EndAddr & 3U) != 0 || cur.EndAddr <= cur.Addr)
            throw new InvalidDataException($"{spec.PartName} invalid alignment/size at 0x{cur.Addr:X8}..0x{cur.EndAddr:X8}");
        if (cur.Addr < spec.TextStartAddress || cur.EndAddr > spec.TextEndAddress)
            throw new InvalidDataException($"{spec.PartName} out of .text bounds: 0x{cur.Addr:X8}..0x{cur.EndAddr:X8}");
        if (i + 1 < list.Count && cur.EndAddr > list[i + 1].Addr)
            throw new InvalidDataException($"{spec.PartName} overlap at 0x{cur.Addr:X8}..0x{cur.EndAddr:X8}");
    }
    return list;
}

if (!verifyOnly)
{
    if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
    Directory.CreateDirectory(outDir);
}

int totalFunctions = 0;
int expectedTotal = 0;
int totalFiles = 0;
int maxLines = 0;
foreach (Slus01115BinarySpec spec in Slus01115ModuleConstants.Binaries)
{
    expectedTotal += spec.FunctionCount;
    byte[] textSlice = LoadTextSlice(corpusRoot, spec);
    if (textSlice.Length != spec.TextSizeBytes)
        throw new InvalidDataException($"{spec.PartName} .text length {textSlice.Length} != expected {spec.TextSizeBytes}.");
    string shaHex = Convert.ToHexString(SHA256.HashData(textSlice)).ToLowerInvariant();
    if (!string.Equals(shaHex, spec.TextSha256Hex, StringComparison.Ordinal))
        throw new InvalidDataException($"{spec.PartName} SHA-256 mismatch: {shaHex} != {spec.TextSha256Hex}");

    List<GeneratedFnSpec> funcs = LoadFunctions(corpusRoot, spec);
    totalFunctions += funcs.Count;
    if (verifyOnly)
    {
        Console.WriteLine($"[VERIFY] ExeId={spec.ExeId,2} {spec.PartName,-20} .text={textSlice.Length,6}B funcs={funcs.Count,4} sha256={shaHex}");
        continue;
    }

    (string folder, string cls) = MapModuleNames(spec);
    uint ReadWord(uint pc)
    {
        if (pc < spec.TextStartAddress || pc + 4U > spec.TextEndAddress) return 0U;
        return BitConverter.ToUInt32(textSlice, checked((int)(pc - spec.TextStartAddress)));
    }
    var gspec = new GeneratedExeSpec(spec.ExeId, spec.PartName, spec.PartName, folder, cls, spec.TextStartAddress, spec.TextEndAddress, funcs)
    {
        IsOverlay = spec.IsOverlay,
        LoadRamAddress = spec.TextStartAddress,
        ContentSizeBytes = spec.TextSizeBytes,
        ContentSha256Hex = spec.TextSha256Hex,
    };
    List<string> emitted = FunctionChunkEmitter.EmitModule(outDir, "HMBackToNatureRecomp.Generated.Modules", gspec, ReadWord);
    int modMax = emitted.Max(p => File.ReadAllLines(p).Length);
    if (modMax > 400) throw new InvalidOperationException($"{spec.PartName} emitted file exceeding 400 LOC ({modMax} lines).");
    totalFiles += emitted.Count;
    if (modMax > maxLines) maxLines = modMax;
    Console.WriteLine($"[LIFT] ExeId={spec.ExeId,2} {cls,-20} funcs={funcs.Count,4} files={emitted.Count,3} maxLoc={modMax,3} sha256={shaHex[..16]}...");
}

if (totalFunctions != expectedTotal)
    throw new InvalidDataException($"Total lifted functions {totalFunctions} != expected {expectedTotal}.");
Console.WriteLine($"Done: {Slus01115ModuleConstants.Binaries.Count} modules, {totalFunctions} functions, {totalFiles} files, maxLoc={maxLines}.");
'@

try {
    Set-Content -Path (Join-Path $tempDir "ReliftDriver.csproj") -Value $csproj -Encoding UTF8
    Set-Content -Path (Join-Path $tempDir "Program.cs") -Value $driverCs -Encoding UTF8
    & dotnet run --project (Join-Path $tempDir "ReliftDriver.csproj") -- $CorpusRoot $OutDir $VerifyOnly.IsPresent
    if ($LASTEXITCODE -ne 0) { throw "dotnet relift driver failed with exit code $LASTEXITCODE" }
}
finally {
    Remove-Item -Recurse -Force $tempDir -ErrorAction SilentlyContinue
}
