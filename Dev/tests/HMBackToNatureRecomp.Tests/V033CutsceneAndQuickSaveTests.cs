// @module: HMBackToNatureRecomp.Tests.V033CutsceneAndQuickSaveTests
// @purpose: Verifies v0.3.3 CdlGetlocP minute-rollover sequence, Slus01115VSyncHelper Pc parity, ITextScopedOverlayRecompModule .bss/.data write immunity, PsxGpu SyncBackendToVramMirror snapshot fidelity, and v0.3.0-hf.2->hf.3 upgrade discovery.
// @depends-on: Xunit, HMBackToNatureRecomp.Module, HMBackToNatureRecomp.Installer, reStation.Contracts, reStation.Core
// @exports: V033CutsceneAndQuickSaveTests

using System.Security.Cryptography;
using Foundation.Installer;
using HMBackToNatureRecomp.Installer;
using HMBackToNatureRecomp.Module.Adapters;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using reStation.Core.Gte;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class V033CutsceneAndQuickSaveTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-v033-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
    }

    private sealed class StubOverlay(int exeId, uint loadAddr, uint textEnd, int binarySize) : IOverlayRecompModule
    {
        public int ExeId => exeId;
        public string ExeName => $"OVL_{exeId}.EXE";
        public uint TextStart => loadAddr;
        public uint TextEnd => textEnd;
        public uint LoadRamAddress => loadAddr;
        public int ContentSizeBytes => binarySize;
        public string ContentSha256Hex => new('0', 64);
        public int ExecCount { get; private set; }
        public bool TryExecuteFunction(IReStationCpu cpu, uint pc)
        {
            ExecCount++;
            cpu.ShouldUnwind = true;
            return true;
        }
    }

    private static byte[] IssueCdCmd(PsxCpu cpu, byte cmd, params byte[] args)
    {
        cpu.CdRom.WriteRegister(0, 1);
        cpu.CdRom.WriteRegister(3, 0x1F);
        cpu.CdRom.WriteRegister(0, 0);
        foreach (byte b in args) cpu.CdRom.WriteRegister(2, b);
        cpu.CdRom.WriteRegister(1, cmd);
        cpu.TotalCycles += 500;
        cpu.CdRom.TickTo(cpu.TotalCycles);
        var resp = new List<byte>(8);
        while ((cpu.CdRom.ReadRegister(0) & 0x20) != 0) resp.Add(cpu.CdRom.ReadRegister(1));
        return [.. resp];
    }

    private static int CdPosToInt(ReadOnlySpan<byte> bcd3)
    {
        int m = (bcd3[0] >> 4) * 10 + (bcd3[0] & 0xF);
        int s = (bcd3[1] >> 4) * 10 + (bcd3[1] & 0xF);
        int f = (bcd3[2] >> 4) * 10 + (bcd3[2] & 0xF);
        return (m * 60 + s) * 75 + f - 150;
    }

    [Fact]
    public void CdRom_GetlocP_MinuteRollover_PreventsXaSeekRetryLoop()
    {
        Directory.CreateDirectory(_tempRoot);
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, new SoftwareCpuRenderBackend());
        const int xaTargetLba = 65585; // 14m 36s 35f

        _ = IssueCdCmd(cpu, 0x0E, 0xC8);
        _ = IssueCdCmd(cpu, 0x02, 0x14, 0x59, 0x74);
        byte[] preRollover = IssueCdCmd(cpu, 0x11);
        _ = IssueCdCmd(cpu, 0x02, 0x15, 0x00, 0x00);
        byte[] postRollover = IssueCdCmd(cpu, 0x11);

        Assert.Equal(8, preRollover.Length);
        Assert.Equal(8, postRollover.Length);
        int lbaPre = CdPosToInt(preRollover.AsSpan(5, 3));
        int lbaPost = CdPosToInt(postRollover.AsSpan(5, 3));

        Assert.Equal(67349, lbaPre);
        Assert.Equal(67350, lbaPost);
        Assert.True(lbaPre >= xaTargetLba - 300);
        Assert.True(lbaPost >= xaTargetLba - 300);
    }

    [Fact]
    public void Slus01115VSyncHelper_AlignsPcOnEntryAndRestoresReturnAddress()
    {
        Directory.CreateDirectory(_tempRoot);
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, new SoftwareCpuRenderBackend());

        // Case 1: already reached target VBlank -> early return aligns Pc to R[31]
        cpu.Pc = 0x800C157CU;
        cpu.Write32(Slus01115VSyncHelper.VSyncCounterAddr, 10U);
        cpu.R[4] = 8U;
        cpu.R[31] = 0x8003B438U;
        Assert.True(Slus01115VSyncHelper.TryInterceptVSyncWait(cpu));
        Assert.Equal(0x8003B438U, cpu.Pc);

        // Case 2: exits during VBlank wait because ExitRequested -> Pc records VSyncWaitPc (never stale overlay Pc)
        cpu.Pc = 0x800C157CU;
        cpu.Write32(Slus01115VSyncHelper.VSyncCounterAddr, 10U);
        cpu.R[4] = 12U;
        cpu.R[31] = 0x8003B438U;
        cpu.RequestExit();
        Assert.True(Slus01115VSyncHelper.TryInterceptVSyncWait(cpu));
        Assert.Equal(Slus01115VSyncHelper.VSyncWaitPc, cpu.Pc);
    }

    [Fact]
    public void TextScopedOverlayModuleAdapter_ExposesITextScopedAndResistsDataBssMutation()
    {
        Directory.CreateDirectory(_tempRoot);
        Slus01115BinarySpec part11Spec = Assert.Single(Slus01115ModuleConstants.Binaries, b => b.ExeId == 11);
        var wrappedPart11 = Assert.IsAssignableFrom<ITextScopedOverlayRecompModule>(
            Slus01115MediaAndAotHelper.WrapOverlayIfKnown(new StubOverlay(11, 0x800B7E20U, 0x80121780U, 483_328)));
        Assert.Equal(part11Spec.TextStartAddress, wrappedPart11.VerifiedTextStart);
        Assert.Equal(part11Spec.TextSizeBytes, wrappedPart11.VerifiedTextSizeBytes);
        Assert.Equal(part11Spec.TextSha256Hex, wrappedPart11.TextSha256Hex);

        // Functional .text-only RAM residency + .data/.bss immunity on PsxCpu
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, new SoftwareCpuRenderBackend());
        uint baseRam = 0x800B7E20U;
        uint textStart = 0x800BC000U;
        int textSize = 16;
        uint fnPc = textStart;
        cpu.Write32(fnPc, 0x03E00008U); // jr ra
        cpu.Write32(fnPc + 4U, 0x00000000U); // nop
        string cleanTextSha = Convert.ToHexString(SHA256.HashData(cpu.Ram.Slice((int)(textStart & 0x1FFFFFU), textSize))).ToLowerInvariant();

        var cleanSpec = new Slus01115BinarySpec(
            99, "OVL_SYNTH.EXE", 99, 0x99, "Slot A", baseRam, textStart, textStart + (uint)textSize,
            textSize, 0x8000, 1, cleanTextSha, true);
        var stub = new StubOverlay(99, baseRam, textStart + (uint)textSize, 0x8000);
        var adapter = new TextScopedOverlayModuleAdapter(stub, cleanSpec);
        Assert.IsAssignableFrom<ITextScopedOverlayRecompModule>(adapter);
        cpu.RegisterModule(adapter);

        Assert.True(cpu.HasCompiledEntry(fnPc));
        long hashesAfterInit = cpu.OverlayHashComputations;

        // Simulate mutable Part 11 UI globals / trailing .bss writes inside Slot A range
        cpu.Write32(0x800BCE00U, 0xDEADBEEFU);
        cpu.Write32(0x800BDF00U, 0xCAFEBABEU);
        Assert.Equal(hashesAfterInit, cpu.OverlayHashComputations);

        cpu.R[31] = 0x80011D88U;
        cpu.UnwindTargetPc = 0x80011D88U;
        cpu.Call(fnPc);
        Assert.Equal(1, stub.ExecCount);
        Assert.Equal(hashesAfterInit, cpu.OverlayHashComputations);
    }

    [Fact]
    public void GpuSyncAndBootstrap_PreserveVramOnQuickSaveAndDetectHf2Upgrade()
    {
        Directory.CreateDirectory(_tempRoot);
        var sw = new SoftwareCpuRenderBackend();
        sw.Initialize(320, 240, 1);
        var gpu = new PsxGpu(new RecompSettings(), new PgxpTracker(), sw);
        gpu.WriteGp0(0x602080FFU);
        gpu.WriteGp0((24U << 16) | 16U);
        gpu.WriteGp0((4U << 16) | 4U);

        int idx = (25 * PsxGpu.VramWidth) + 17;
        Assert.Equal(0, gpu.Vram[idx]);
        Assert.True(gpu.SyncBackendToVramMirror());
        Assert.NotEqual(0, gpu.Vram[idx]);

        string isolated = Path.Combine(_tempRoot, "suite");
        string hf2Root = Path.Combine(isolated, "reEngine", "engines", "reSlate", "v0.3.0-hf.2");
        string hf2App = Path.Combine(hf2Root, "app");
        Directory.CreateDirectory(hf2App);
        File.WriteAllText(Path.Combine(hf2App, "install-manifest.json"), """{"product_name":"reSlate","appId":"reslate","version":"0.3.0-hf.2"}""");
        File.WriteAllText(Path.Combine(hf2App, "reSlate.Player.exe"), "stub");
        HMBackToNatureRecomp.Installer.Program.WriteReadyMarker(hf2Root);

        string? prevIso = Environment.GetEnvironmentVariable("APP_ISOLATED_TEST");
        Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", "1");
        try
        {
            HostCliOptions host = InstallerArgsAndContainment.ExtractHostArgs(["--data-dir", isolated]);
            var ctx = new InstallerRuntimeContext(isolated, null, null, dryRun: false, "HMBTN_");
            SuiteBootstrapPlan plan = InstallerBootstrapHelper.InspectSuiteForProfile(host, ctx, Path.Combine(isolated, "game"));
            Assert.Equal("0.3.0-hf.2", plan.InstalledReSlateVersion);
            Assert.True(plan.NeedsReSlate);
        }
        finally
        {
            Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prevIso);
        }
    }
}
