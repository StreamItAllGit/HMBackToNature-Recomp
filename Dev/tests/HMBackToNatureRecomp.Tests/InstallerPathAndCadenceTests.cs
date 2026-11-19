// @module: HMBackToNatureRecomp.Tests.InstallerPathAndCadenceTests
// @purpose: Verifies v0.3.1 suite-first path resolution, misnested self-healing, Wizard two-way auto-sort, -hf.<n> launcher resolution, 30 Hz VSync(2) wait, and Title edge latch.
// @depends-on: xunit, Foundation.Core, Foundation.Installer, HMBackToNatureRecomp.Installer, HMBackToNatureRecomp.Launcher, HMBackToNatureRecomp.Module, reStation.Contracts
// @exports: InstallerPathAndCadenceTests

using System.IO.Compression;
using System.Text.Json;
using System.Windows.Forms;
using Foundation.Core;
using Foundation.Installer;
using HMBackToNatureRecomp.Installer;
using HMBackToNatureRecomp.Launcher;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using HMBackToNatureRecomp.Module.Input;
using reEngine.Core.Resolution;
using reStation.Contracts;
using Xunit;
using InstallerProgram = HMBackToNatureRecomp.Installer.Program;

namespace HMBackToNatureRecomp.Tests;

[CollectionDefinition("EnvIsolation", DisableParallelization = true)]
public sealed class EnvIsolationCollection;

[Collection("EnvIsolation")]
public sealed class InstallerPathAndCadenceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "hmbtn_v031_tests_" + Guid.NewGuid().ToString("N"));
    public InstallerPathAndCadenceTests() => Directory.CreateDirectory(_tempRoot);
    public void Dispose() { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); }

    [Fact]
    public void SuiteFirstResolver_RecoversPoisonedLastInstallBaseDirAndPrefersUninstallReEngine()
    {
        (SandboxResolution sb, JsonHivePlatformRegistry hive) = CreateSandboxHive("sb_prio");
        string poisonedBase = Path.Combine(_tempRoot, "sb_prio", "D", "Games", "Misc", "StreamItAll", "reEngine", "engines", "reSlate");
        string cleanBase = Path.Combine(_tempRoot, "sb_prio", "D", "Games", "Misc");
        hive.SetValue(PlatformRegistryHive.CurrentUser, InstallerEngine.SharedStreamItAllRegistrySubKey, InstallerEngine.LastInstallBaseDirValueName, poisonedBase);

        WithIsolatedEnv(null, () =>
        {
            InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
            var ctx = new InstallerRuntimeContext(null, null, Path.Combine(_tempRoot, "sb_prio", "logs"), true, desc.EnvPrefix, sb, hive);
            ResolvedGameInstallPaths res = InstallerPathResolver.ResolveInitialPaths(InstallerArgsAndContainment.ExtractHostArgs([]), ctx, desc);
            string expectedRe = Path.Combine(cleanBase, "StreamItAll", "reEngine");
            Assert.Equal(Path.GetFullPath(Path.Combine(expectedRe, "games", InstallerArgsAndContainment.ProductName)), res.GameInstallDir);
            Assert.Equal(Path.GetFullPath(expectedRe), res.ReEngineInstallDir);

            string customRe = Path.Combine(_tempRoot, "sb_prio", "D", "CustomSuite", "reEngine");
            hive.SetValue(PlatformRegistryHive.CurrentUser, InstallerPathResolver.ReEngineUninstallSubKey, "InstallLocation", customRe);
            ResolvedGameInstallPaths resRe = InstallerPathResolver.ResolveInitialPaths(InstallerArgsAndContainment.ExtractHostArgs([]), ctx, desc);
            Assert.Equal(Path.GetFullPath(Path.Combine(customRe, "games", InstallerArgsAndContainment.ProductName)), resRe.GameInstallDir);

            Assert.True(InstallerPathResolver.TryRepairLastInstallBaseDir(hive, res.GameInstallDir, sb, false));
            Assert.Equal(Path.GetFullPath(cleanBase), hive.GetValue(PlatformRegistryHive.CurrentUser, InstallerEngine.SharedStreamItAllRegistrySubKey, InstallerEngine.LastInstallBaseDirValueName)?.AsString());
        });
    }

    [Fact]
    public void MisnestedSelfHeal_MigratesDataStripsPoisonedSettingsAndGatesCleanup()
    {
        (SandboxResolution sb, JsonHivePlatformRegistry hive) = CreateSandboxHive("sb_heal");
        string cleanSuiteRe = Path.Combine(_tempRoot, "sb_heal", "D", "Games", "Misc", "StreamItAll", "reEngine");
        string reSlateDir = Path.Combine(cleanSuiteRe, "engines", "reSlate");
        string misnested = Path.Combine(reSlateDir, "StreamItAll", "reEngine", "games", InstallerArgsAndContainment.ProductName);
        string target = Path.Combine(cleanSuiteRe, "games", InstallerArgsAndContainment.ProductName);
        Directory.CreateDirectory(Path.Combine(reSlateDir, "v0.3.0-hf.1"));
        Directory.CreateDirectory(Path.Combine(misnested, "app"));
        Directory.CreateDirectory(Path.Combine(misnested, "data", "rom"));
        Directory.CreateDirectory(Path.Combine(misnested, "data", "memcards"));
        Directory.CreateDirectory(Path.Combine(misnested, "data", "config"));
        File.WriteAllText(Path.Combine(misnested, "MeadowValley-BackToEarth-SlateOne-04.exe"), "old-exe");
        File.WriteAllText(Path.Combine(misnested, ".ready"), "{}");
        File.WriteAllText(Path.Combine(misnested, "app", "old.dll"), "old-dll");
        File.WriteAllText(Path.Combine(misnested, "data", "rom", "disc.cue"), "FILE \"disc.bin\" BINARY\n");
        File.WriteAllText(Path.Combine(misnested, "data", "memcards", "mc1.mcr"), "mc");
        File.WriteAllText(Path.Combine(misnested, "data", "config", "settings.json"), JsonSerializer.Serialize(new { suiteInstallDir = reSlateDir, reEngineInstallDir = reSlateDir }));
        hive.SetValue(PlatformRegistryHive.CurrentUser, InstallerPathResolver.ProductUninstallSubKey, "InstallLocation", misnested);

        WithIsolatedEnv(null, () =>
        {
            InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
            var ctx = new InstallerRuntimeContext(null, null, Path.Combine(_tempRoot, "sb_heal", "logs"), false, desc.EnvPrefix, sb, hive);
            ResolvedGameInstallPaths res = InstallerPathResolver.ResolveInitialPaths(InstallerArgsAndContainment.ExtractHostArgs([]), ctx, desc);
            Assert.Equal(Path.GetFullPath(target), res.GameInstallDir);
            Assert.Equal(Path.GetFullPath(misnested), res.DetectedMisnestedInstallDir);

            string targetData = Path.Combine(target, "data");
            InstallerLegacyMigrationHelper.TryHealMisnestedInstall(targetData, target, res.DetectedMisnestedInstallDir, InstallerArgsAndContainment.ExtractHostArgs(["--silent"]), ctx);
            Assert.True(File.Exists(Path.Combine(targetData, "rom", "disc.cue")));
            Assert.True(File.Exists(Path.Combine(targetData, "memcards", "mc1.mcr")));
            Assert.True(File.Exists(Path.Combine(misnested, "MeadowValley-BackToEarth-SlateOne-04.exe")));

            InstallerLegacyMigrationHelper.TryHealMisnestedInstall(targetData, target, res.DetectedMisnestedInstallDir, InstallerArgsAndContainment.ExtractHostArgs(["--silent", "--confirm-legacy-cleanup"]), ctx);
            Assert.False(File.Exists(Path.Combine(misnested, "MeadowValley-BackToEarth-SlateOne-04.exe")));
            Assert.False(Directory.Exists(Path.Combine(misnested, "app")));
            Assert.True(Directory.Exists(Path.Combine(reSlateDir, "v0.3.0-hf.1")));

            InstallerLegacyMigrationHelper.PersistInstallProfileSettings(targetData, target, "full", Path.Combine(cleanSuiteRe, "reEngine"), null, ctx);
            using JsonDocument cfg = JsonDocument.Parse(File.ReadAllText(Path.Combine(targetData, "config", "settings.json")));
            Assert.Equal(Path.GetFullPath(cleanSuiteRe), cfg.RootElement.GetProperty("suiteInstallDir").GetString());
            Assert.Equal(Path.GetFullPath(cleanSuiteRe), cfg.RootElement.GetProperty("reEngineInstallDir").GetString());
        });
    }

    [Fact]
    public void WizardAutoSort_SortsGenericSyncsSecondaryAndPreservesCliStandalonePaths()
    {
        string expectedGame = Path.GetFullPath(@"E:\SuiteBase\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04");
        Assert.Equal(expectedGame, InstallerPathResolver.NormalizeWizardGameInstallDir(@"E:\SuiteBase"));
        Assert.Equal(expectedGame, InstallerPathResolver.NormalizeWizardGameInstallDir(@"E:\SuiteBase\StreamItAll"));
        Assert.Equal(expectedGame, InstallerPathResolver.NormalizeWizardGameInstallDir(@"E:\SuiteBase\StreamItAll\reEngine"));
        Assert.Equal(expectedGame, InstallerPathResolver.NormalizeWizardGameInstallDir(@"E:\SuiteBase\StreamItAll\reEngine\games"));
        Assert.Equal(expectedGame, InstallerPathResolver.NormalizeWizardGameInstallDir(@"E:\SuiteBase\StreamItAll\reEngine\engines\reSlate\v0.3.0-hf.1"));
        Assert.Equal(expectedGame, InstallerPathResolver.NormalizeWizardGameInstallDir(@"E:\SuiteBase\StreamItAll\reEngine\reEngine\engines\reSlate\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04"));
        Assert.Equal(Path.GetFullPath(@"E:\CustomGame"), InstallerPathResolver.NormalizeCliInstallDir(@"E:\CustomGame"));
        Assert.Equal(Path.GetFullPath(@"E:\SuiteBase\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04"), InstallerArgsAndContainment.TryDeriveSuiteGameDir(null, @"E:\SuiteBase\StreamItAll\reEngine\reEngine"));

        InstallerThemeOptions theme = InstallerProgram.CreateThemeOptions(null, null);
        Assert.DoesNotContain(@"reEngine\reEngine", theme.SecondaryPathPicker!.DefaultPath, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"reEngine\reEngine", InstallerProgram.LoadManifest()!.SecondaryPickers![0].DefaultPath, StringComparison.OrdinalIgnoreCase);

        WithIsolatedEnv("1", () => RunOnSta(() =>
        {
            string iso = Path.Combine(_tempRoot, "iso_wiz_sort");
            var ctx = new InstallerRuntimeContext(Path.Combine(iso, "data"), null, Path.Combine(iso, "logs"), true, "MEADOWVALLEY");
            using InstallerWizardForm wiz = InstallerProgram.CreateConfiguredWizard(InstallerProgram.CreateDescriptor(), ctx, Path.Combine(iso, "app"), null, "full", Path.Combine(iso, "reEngine"));
            wiz.ShowInTaskbar = false; wiz.StartPosition = FormStartPosition.Manual; wiz.Location = new System.Drawing.Point(-32000, -32000);
            wiz.Show();
            string pickDir = Path.Combine(iso, "WizardPick");
            wiz.InstallDirTextBox.Text = pickDir;
            wiz.InstallDirTextBox.Focus();
            wiz.SecondaryDirTextBox.Focus();
            Assert.Equal(Path.GetFullPath(Path.Combine(pickDir, "StreamItAll", "reEngine", "games", InstallerArgsAndContainment.ProductName)), wiz.InstallDirTextBox.Text);
            Assert.Equal(Path.GetFullPath(Path.Combine(pickDir, "StreamItAll", "reEngine")), wiz.SecondaryDirTextBox.Text);

            string secondSuite = Path.Combine(iso, "SecondSuite", "StreamItAll");
            wiz.SecondaryDirTextBox.Text = secondSuite;
            wiz.SecondaryDirTextBox.Focus();
            wiz.BrowseButton.Focus();
            Assert.Equal(Path.GetFullPath(Path.Combine(secondSuite, "reEngine")), wiz.SecondaryDirTextBox.Text);
            Assert.Equal(Path.GetFullPath(Path.Combine(secondSuite, "reEngine", "games", InstallerArgsAndContainment.ProductName)), wiz.InstallDirTextBox.Text);
            wiz.Close();
        }));
    }

    [Fact]
    public void LauncherResolver_PrefersReSlateHotfixOverStableWhenTrackMatches030()
    {
        string iso = Path.Combine(_tempRoot, "iso_hf");
        string gameDir = Path.Combine(iso, "games", InstallerArgsAndContainment.ProductName);
        string appDir = Path.Combine(gameDir, "app"), dataDir = Path.Combine(iso, "data"), reEng = Path.Combine(iso, "reEngine");
        string vStable = Path.Combine(reEng, "engines", "reSlate", "v0.3.0");
        string vHf = Path.Combine(reEng, "engines", "reSlate", "v0.3.0-hf.1");
        foreach (string d in new[] { appDir, Path.Combine(dataDir, "rom"), vStable, vHf }) Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(dataDir, "rom", "synthetic.cue"), "FILE \"s.bin\" BINARY\n");
        File.WriteAllText(Path.Combine(vStable, "reSlate.exe"), "stub");
        File.WriteAllText(Path.Combine(vStable, "reSlate.Player.exe"), "stub");
        File.WriteAllText(Path.Combine(vStable, "engine.manifest.json"), """{"engineId":"reSlate","version":"0.3.0","compatibleEngineTrack":"0.3.x","entryExecutable":"reSlate.exe"}""");
        InstallerProgram.WriteReadyMarker(vStable);
        string hfPlayerExe = Path.Combine(vHf, "reSlate.Player.exe");
        string hfRootExe = Path.Combine(vHf, "reSlate.exe");
        File.WriteAllText(hfPlayerExe, "stub");
        File.WriteAllText(hfRootExe, "stub");
        File.WriteAllText(Path.Combine(vHf, "engine.manifest.json"), """{"engineId":"reSlate","version":"0.3.0-hf.1","compatibleEngineTrack":"0.3.x","entryExecutable":"reSlate.exe"}""");
        InstallerProgram.WriteReadyMarker(vHf);
        string repoRoot = ArchitectureAndHygieneTests.FindRepoRoot();
        var mod = ReStationModuleManifest.LoadFromFile(Path.Combine(repoRoot, "Dev", "module.recomp.json"));
        Assert.True(LauncherSemVerHelper.CompareEcosystemSemVer(new SemVer(0, 3, 0, "hf.1"), new SemVer(0, 3, 0)) > 0);
        WithIsolatedEnv("1", () =>
        {
            var opts = LauncherCliAndContainment.ParseArgs(["--verify", "--data-dir", dataDir]);
            string? resolved = LauncherLoggerAndRunner.ResolvePlayerExecutable(gameDir, opts, mod, out _);
            Assert.Equal(Path.GetFullPath(hfPlayerExe), Path.GetFullPath(resolved!));
        });
    }

    [Fact]
    public void SubTickVSyncInterceptor_WaitsExactVBlanksAbortsSafelyAndStubsSubTick()
    {
        var cpu = new VSyncStubCpu();
        using var hook = new Slus01115SubTickHook();
        cpu.Write32(Slus01115SubTickHook.VSyncCounterAddr, 10U);
        cpu.R[4] = 12U;
        Assert.True(hook.TryInterceptCall(cpu, Slus01115SubTickHook.VSyncWaitPc));
        Assert.Equal(2, cpu.AdvanceCalls);
        Assert.Equal(12U, cpu.Read32(Slus01115SubTickHook.VSyncCounterAddr));

        cpu.AdvanceCalls = 0; cpu.AllowAdvance = false; cpu.R[4] = 15U;
        Assert.False(hook.TryInterceptCall(cpu, Slus01115SubTickHook.VSyncWaitPc));
        Assert.Equal(1, cpu.AdvanceCalls);

        cpu.AdvanceCalls = 0; cpu.AllowAdvance = true; cpu.IncrementOnAdvance = false; cpu.R[4] = 20U;
        Assert.False(hook.TryInterceptCall(cpu, Slus01115SubTickHook.VSyncWaitPc));
        Assert.Equal(1, cpu.AdvanceCalls);

        cpu.AdvanceCalls = 0; cpu.InSubTickRender = true; cpu.R[2] = 99U;
        Assert.True(hook.TryInterceptSubTickCall(cpu, Slus01115SubTickHook.VSyncWaitPc));
        Assert.Equal(0U, cpu.R[2]);
        Assert.Equal(0, cpu.AdvanceCalls);
    }

    [Fact]
    public void TitleTransitionLatch_SuppressesHeldClickCrossPhase6To7UntilRelease()
    {
        var hook = new Slus01115NativeActionHook();
        var cpu = new VSyncStubCpu();
        var ctx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, false);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, Slus01115NativeActionHook.TitleOverlayId);

        cpu.Write32(0x800C4A24U, Slus01115NativeActionHook.TitlePhasePressStart);
        hook.ApplyNativeActions(cpu, ["primaryAttack"], ["primaryAttack"], ctx, false, out _);
        Assert.Equal((ushort)0x0008, hook.ConsumePendingPadOverride().OrMask);

        cpu.Write32(0x800C4A24U, Slus01115NativeActionHook.TitlePhaseMenuSelect);
        hook.ApplyNativeActions(cpu, ["primaryAttack"], [], ctx, false, out _);
        (ushort heldOr, ushort heldClr) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)0, heldOr);
        Assert.Equal((ushort)0x4008, (ushort)(heldClr & 0x4008));

        hook.ApplyNativeActions(cpu, [], [], ctx, false, out _);
        _ = hook.ConsumePendingPadOverride();

        hook.ApplyNativeActions(cpu, ["primaryAttack"], [], ctx, false, out _);
        Assert.Equal((ushort)0, hook.ConsumePendingPadOverride().OrMask);

        hook.ApplyNativeActions(cpu, [], [], ctx, false, out _);
        _ = hook.ConsumePendingPadOverride();

        hook.ApplyNativeActions(cpu, ["primaryAttack"], ["primaryAttack"], ctx, false, out _);
        Assert.Equal((ushort)0x4000, hook.ConsumePendingPadOverride().OrMask);

        hook.ApplyNativeActions(cpu, ["primaryAttack"], [], ctx, false, out _);
        Assert.Equal((ushort)0, hook.ConsumePendingPadOverride().OrMask);
    }

    private (SandboxResolution Sb, JsonHivePlatformRegistry Hive) CreateSandboxHive(string name)
    {
        string sbRoot = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(Path.Combine(sbRoot, "registry")); Directory.CreateDirectory(Path.Combine(sbRoot, "locks"));
        var sb = new SandboxResolution(true, sbRoot, Path.Combine(sbRoot, "C"), Path.Combine(sbRoot, "D"), null, null, Path.Combine(sbRoot, "C", "Users", "Sandbox"),
            Path.Combine(sbRoot, "registry", "registry.hive.json"), null, Path.Combine(sbRoot, "locks", "registry.hive.lock"));
        var hive = new JsonHivePlatformRegistry(sb.RegistryHivePath!, sbRoot, sb.RegistryLockPath);
        hive.EnsureInitialized();
        return (sb, hive);
    }

    private static void WithIsolatedEnv(string? val, Action action)
    {
        string? prev = Environment.GetEnvironmentVariable("APP_ISOLATED_TEST");
        Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", val);
        try { action(); } finally { Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prev); }
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var t = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        if (failure is not null) throw new InvalidOperationException("STA UI test failed.", failure);
    }

    private sealed class VSyncStubCpu : IReStationCpuEx
    {
        private readonly byte[] _ram = new byte[2 * 1024 * 1024];
        public int AdvanceCalls { get; set; }
        public bool AllowAdvance { get; set; } = true;
        public bool IncrementOnAdvance { get; set; } = true;
        public uint[] R { get; } = new uint[32];
        public uint Hi { get; set; }
        public uint Lo { get; set; }
        public uint Pc { get; set; }
        public uint Cop0Sr { get; set; }
        public long TotalCycles { get; set; }
        public long NextEventCycle { get; set; }
        public long FrameCount { get; set; }
        public int ActiveExeId { get; set; }
        public bool ShouldUnwind { get; set; }
        public bool InSubTickRender { get; set; }
        public bool ExitRequested { get; private set; }
        public Span<byte> Ram => _ram;
        public uint UnwindTargetPc { get; set; }
        public bool SkipPolygonRasterization { get; set; }
        public long SubTickDeadlineCycle { get; set; }
        public byte Read8(uint a) => _ram[(int)(a & 0x1FFFFFU)];
        public ushort Read16(uint a) => BitConverter.ToUInt16(_ram, (int)(a & 0x1FFFFEU));
        public uint Read32(uint a) => BitConverter.ToUInt32(_ram, (int)(a & 0x1FFFFCU));
        public void Write8(uint a, byte v) => _ram[(int)(a & 0x1FFFFFU)] = v;
        public void Write16(uint a, ushort v) => BitConverter.TryWriteBytes(_ram.AsSpan((int)(a & 0x1FFFFEU)), v);
        public void Write32(uint a, uint v) => BitConverter.TryWriteBytes(_ram.AsSpan((int)(a & 0x1FFFFCU)), v);
        public uint GteReadData(int r) => 0; public void GteWriteData(int r, uint v) { }
        public uint GteReadControl(int r) => 0; public void GteWriteControl(int r, uint v) { }
        public void GteExecute(uint c) { } public void Call(uint pc) { } public void JumpIndirect(uint pc) { }
        public void DispatchFunction(uint pc) { } public void Syscall(uint c) { } public void Break(uint c) { }
        public void PollEvents() { } public void RegisterModule(IRecompModule m) { } public void RequestExit() => ExitRequested = true;
        public void Lwl(int rt, uint a) { } public void Lwr(int rt, uint a) { } public void Swl(uint a, uint v) { } public void Swr(uint a, uint v) { }
        public void Mult(uint a, uint b) { } public void Multu(uint a, uint b) { } public void Div(uint a, uint b) { } public void Divu(uint a, uint b) { }
        public void BeginSubTickFrame() { } public bool HasCompiledEntry(uint pc) => false;
        public void RunSlice(uint entryPc, uint ret = IReStationCpu.ReturnSentinelPc, bool inSub = false) { }
        public bool TryAdvanceToNextVBlank()
        {
            AdvanceCalls++;
            if (!AllowAdvance) return false;
            if (IncrementOnAdvance) Write32(Slus01115SubTickHook.VSyncCounterAddr, Read32(Slus01115SubTickHook.VSyncCounterAddr) + 1U);
            return true;
        }
    }
}
