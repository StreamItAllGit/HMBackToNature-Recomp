// @module: HMBackToNatureRecomp.Tests.AotRecipeAndCacheTests
// @purpose: Validates clean-room aot-recipe.json integrity, AotCacheManager caching, --jit-bringup assert unwinding, and collectible ALC unloading.
// @depends-on: xunit, reEngine.Core.Aot, reStation.Contracts, HMBackToNatureRecomp.Module
// @exports: AotRecipeAndCacheTests

using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using HMBackToNatureRecomp.Module;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using reEngine.Core.Aot;
using reStation.Contracts;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class AotRecipeAndCacheTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "hmbtn_aot_tests_" + Guid.NewGuid().ToString("N"));

    public AotRecipeAndCacheTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public void AdjacentAotRecipe_Loads14ExecutablesAnd3811UniqueEntryPoints()
    {
        ReStationModuleManifest manifest = Slus01115ModuleConstants.CreateDefaultManifest();
        AotRecipeSpec? recipe = Slus01115MediaAndAotHelper.TryLoadAdjacentAotRecipe(manifest);

        Assert.NotNull(recipe);
        recipe!.Validate(Slus01115ModuleConstants.ModuleId);

        Assert.Equal("ps1", recipe.PlatformId);
        Assert.Equal(Slus01115ModuleConstants.ModuleId, recipe.ModuleId);
        Assert.Equal("SLUS-01115", recipe.DiscSerial);
        Assert.Equal("aotWithJitFallback", recipe.ExecutionTierMode);
        Assert.Equal("psx_r3000a", recipe.SleighSpecId);
        Assert.Equal("R3000A", recipe.TargetArchitecture);
        Assert.True(recipe.LittleEndian);
        Assert.Equal("SLUS_011.15", recipe.PrimaryBootExecutable);
        Assert.Equal(14, recipe.Executables.Count);
        Assert.Equal(3811, recipe.EntryAddresses.Count);
        Assert.Equal(3811, recipe.EntryAddresses.Distinct().Count());

        AotRecipeExecutableSpec resident = Assert.Single(recipe.Executables, e => e.BootExePath == "SLUS_011.15");
        Assert.Equal(Slus01115ModuleConstants.ResidentRamBase, resident.LoadAddress);
        Assert.Equal(Slus01115ModuleConstants.ResidentPc0, resident.EntryAddress);
        Assert.Contains(Slus01115ModuleConstants.ResidentPc0, recipe.EntryAddresses);
        Assert.Contains(Slus01115SubTickHook.HmGpuSwapBuffersAndDrawOtPc, recipe.EntryAddresses);
    }

    [Fact]
    public async Task AotCacheManager_StoresRetrievesEvictsAndEnforcesCleanRoomRecompCheck()
    {
        string dataDir = Path.Combine(_tempRoot, "data");
        Directory.CreateDirectory(dataDir);

        string fakeDll = Path.Combine(_tempRoot, "HMBackToNatureRecomp.Generated.dll");
        await File.WriteAllBytesAsync(fakeDll, [0x4D, 0x5A, 0x90, 0x00, 0x01, 0x02, 0x03, 0x04]);

        var mgr = new AotCacheManager(dataDir);
        var keyV1 = new AotCacheKey("hmbacktonature-recomp", "abc123def4567890abc123def4567890", "reStation", "0.2.5", "0.2.0");
        var keyOld = new AotCacheKey("hmbacktonature-recomp", "old0000000000000old0000000000000", "reStation", "0.2.1", "0.1.1");

        AotCompileResult storedOld = await mgr.StoreCompiledAssemblyAsync(keyOld, fakeDll);
        Assert.True(storedOld.Success);
        AotCompileResult storedCurrent = await mgr.StoreCompiledAssemblyAsync(keyV1, fakeDll);
        Assert.True(storedCurrent.Success);
        Assert.NotNull(storedCurrent.Entry);
        Assert.True(File.Exists(storedCurrent.Entry!.GeneratedAssemblyPath));
        Assert.StartsWith(Path.GetFullPath(Path.Combine(dataDir, "cache")), Path.GetFullPath(storedCurrent.Entry.GeneratedAssemblyPath), StringComparison.OrdinalIgnoreCase);

        AotCacheEntry? loaded = await mgr.TryGetEntryAsync(keyV1);
        Assert.NotNull(loaded);
        Assert.Equal(storedCurrent.Entry.AssemblySha256, loaded!.AssemblySha256);

        int evicted = await mgr.EvictStaleEntriesAsync("hmbacktonature-recomp", keyV1);
        Assert.True(evicted >= 1);
        Assert.Null(await mgr.TryGetEntryAsync(keyOld));
        Assert.NotNull(await mgr.TryGetEntryAsync(keyV1));

        string cleanArchive = Path.Combine(_tempRoot, "clean.recomp");
        using (ZipArchive zip = ZipFile.Open(cleanArchive, ZipArchiveMode.Create))
        {
            zip.CreateEntry("module.recomp.json");
            zip.CreateEntry("aot-recipe.json");
            zip.CreateEntry("HMBackToNatureRecomp.recomp.dll");
        }
        Assert.True(mgr.ValidateCleanRoomRecompPackage(cleanArchive).IsClean);

        string dirtyArchive = Path.Combine(_tempRoot, "dirty.recomp");
        using (ZipArchive zip = ZipFile.Open(dirtyArchive, ZipArchiveMode.Create))
        {
            zip.CreateEntry("module.recomp.json");
            zip.CreateEntry("aot-recipe.json");
            zip.CreateEntry("HMBackToNatureRecomp.Generated.dll");
        }
        CleanRoomRecompCheckResult dirtyResult = mgr.ValidateCleanRoomRecompPackage(dirtyArchive);
        Assert.False(dirtyResult.IsClean);
        Assert.Contains(dirtyResult.UnexpectedGeneratedAssemblies, v => v.Contains("Generated.dll", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SubTickHook_AssertStub0x800129E8_UnwindsInJitBringupAndLogsCallerInNormalMode()
    {
        var cpuNormal = new TestStubCpu { R = { [31] = 0x8003A120U, [4] = 0x80010040U } };
        using var hookNormal = new Slus01115SubTickHook(jitBringupFailFast: false);
        Assert.False(hookNormal.TryInterceptCall(cpuNormal, 0x800129E8U));
        Assert.Equal(1, hookNormal.AssertHitCount);
        Assert.Equal(0x8003A120U, hookNormal.LastAssertCallerPc);
        Assert.False(cpuNormal.ExitRequested);
        Assert.Null(cpuNormal.LastBreakCode);

        var cpuBringup = new TestStubCpu { R = { [31] = 0x8003B400U, [4] = 0x80010080U } };
        using var hookBringup = new Slus01115SubTickHook(jitBringupFailFast: true);
        Assert.True(hookBringup.TryInterceptCall(cpuBringup, 0x800129E8U));
        Assert.Equal(1, hookBringup.AssertHitCount);
        Assert.Equal(0x8003B400U, hookBringup.LastAssertCallerPc);
        Assert.True(cpuBringup.ExitRequested);
        Assert.Equal(0x400U, cpuBringup.LastBreakCode);
        Assert.Equal(1U, cpuBringup.R[2]);
    }

    [Fact]
    public void CollectibleAssemblyLoadContext_LoadsModuleAndUnloadsCleanlyWithoutLeaks()
    {
        string moduleDll = typeof(HMBackToNatureGameModule).Assembly.Location;
        Assert.True(File.Exists(moduleDll));

        WeakReference weakAlc = LoadUseAndBeginUnload(moduleDll);
        for (int i = 0; i < 16 && weakAlc.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.False(weakAlc.IsAlive);
    }

    [Fact]
    public void ModuleAssembly_ReferencesHostCompatibleSharedAssemblyVersions()
    {
        string repoRoot = ArchitectureAndHygieneTests.FindRepoRoot();
        string libReStationDir = Path.Combine(repoRoot, "Dev", "lib", "reStation");
        Dictionary<string, AssemblyName> referenced = typeof(HMBackToNatureGameModule).Assembly
            .GetReferencedAssemblies()
            .ToDictionary(a => a.Name!, StringComparer.OrdinalIgnoreCase);

        string[] sharedHostAssemblies =
        [
            "Foundation.Core",
            "Foundation.Retro",
            "reEngine.Core",
            "reStation.Contracts",
            "reStation.Core"
        ];

        foreach (string asmName in sharedHostAssemblies)
        {
            string hostDllPath = Path.Combine(libReStationDir, asmName + ".dll");
            Assert.True(File.Exists(hostDllPath), $"Missing shared host assembly in Dev/lib/reStation: {hostDllPath}");
            Version? hostVer = AssemblyName.GetAssemblyName(hostDllPath).Version;
            Assert.NotNull(hostVer);

            if (referenced.TryGetValue(asmName, out AssemblyName? refAsm))
            {
                Assert.NotNull(refAsm.Version);
                Assert.True(refAsm.Version! <= hostVer,
                    $"Module references {asmName} v{refAsm.Version}, which exceeds reStation host ABI v{hostVer}.");
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference LoadUseAndBeginUnload(string moduleDllPath)
    {
        string baseDir = Path.GetDirectoryName(moduleDllPath)!;
        var alc = new CollectibleTestAlc(baseDir);
        try
        {
            using FileStream fs = new(moduleDllPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            Assembly loadedAsm = alc.LoadFromStream(fs);
            Type moduleType = loadedAsm.GetType("HMBackToNatureRecomp.Module.HMBackToNatureGameModule", throwOnError: true)!;
            object instance = Activator.CreateInstance(moduleType)!;
            Assert.NotNull(instance);
            if (instance is IDisposable disp)
                disp.Dispose();
            return new WeakReference(alc, trackResurrection: true);
        }
        finally
        {
            alc.Unload();
        }
    }

    private sealed class CollectibleTestAlc(string sharedDir) : AssemblyLoadContext("HmbnCollectibleAlcTest", isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (Default.Assemblies.FirstOrDefault(a => string.Equals(a.GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase)) is { } shared)
                return shared;
            string candidate = Path.Combine(sharedDir, assemblyName.Name + ".dll");
            return File.Exists(candidate) ? Default.LoadFromAssemblyPath(candidate) : null;
        }
    }

    private sealed class TestStubCpu : IReStationCpuEx
    {
        private readonly byte[] _ram = new byte[2 * 1024 * 1024];
        public uint? LastBreakCode { get; private set; }
        public uint[] R { get; } = new uint[32];
        public uint Hi { get; set; }
        public uint Lo { get; set; }
        public uint Pc { get; set; }
        public uint Cop0Sr { get; set; }
        public long TotalCycles { get; set; }
        public long NextEventCycle { get; set; }
        long IReStationCpu.NextEventCycle => NextEventCycle;
        public long FrameCount { get; set; }
        public int ActiveExeId { get; set; }
        public bool ShouldUnwind { get; set; }
        public bool InSubTickRender { get; set; }
        public bool ExitRequested { get; private set; }
        public Span<byte> Ram => _ram;
        public uint UnwindTargetPc { get; set; }
        public bool SkipPolygonRasterization { get; set; }
        public long SubTickDeadlineCycle { get; set; }

        public byte Read8(uint address) => _ram[(int)(address & 0x1FFFFFU)];
        public ushort Read16(uint address) => BitConverter.ToUInt16(_ram, (int)(address & 0x1FFFFEU));
        public uint Read32(uint address) => BitConverter.ToUInt32(_ram, (int)(address & 0x1FFFFCU));
        public void Write8(uint address, byte value) => _ram[(int)(address & 0x1FFFFFU)] = value;
        public void Write16(uint address, ushort value) => BitConverter.TryWriteBytes(_ram.AsSpan((int)(address & 0x1FFFFEU)), value);
        public void Write32(uint address, uint value) => BitConverter.TryWriteBytes(_ram.AsSpan((int)(address & 0x1FFFFCU)), value);
        public uint GteReadData(int register) => 0;
        public void GteWriteData(int register, uint value) { }
        public uint GteReadControl(int register) => 0;
        public void GteWriteControl(int register, uint value) { }
        public void GteExecute(uint command) { }
        public void Call(uint targetPc) { }
        public void JumpIndirect(uint targetPc) { }
        public void DispatchFunction(uint pc) { }
        public void Syscall(uint code) { }
        public void Break(uint code) => LastBreakCode = code;
        public void PollEvents() { }
        public void RegisterModule(IRecompModule module) { }
        public void RequestExit() => ExitRequested = true;
        public void Lwl(int rt, uint address) { }
        public void Lwr(int rt, uint address) { }
        public void Swl(uint address, uint value) { }
        public void Swr(uint address, uint value) { }
        public void Mult(uint a, uint b) { }
        public void Multu(uint a, uint b) { }
        public void Div(uint a, uint b) { }
        public void Divu(uint a, uint b) { }
        public void BeginSubTickFrame() { }
        public bool HasCompiledEntry(uint canonPc) => false;
        public void RunSlice(uint entryPc, uint returnSentinelPc = IReStationCpu.ReturnSentinelPc, bool inSubTickRender = false) { }
        public bool TryAdvanceToNextVBlank() => false;
    }
}
