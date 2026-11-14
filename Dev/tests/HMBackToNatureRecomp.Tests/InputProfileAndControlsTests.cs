// @module: HMBackToNatureRecomp.Tests.InputProfileAndControlsTests
// @purpose: Verifies the 3-tier control schema, <=13-char action labels, wire-order pad masks, and Tier R gameplay-vs-menu RAM predicates.
// @depends-on: Xunit, reStation.Contracts, HMBackToNatureRecomp.Module
// @exports: InputProfileAndControlsTests

using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Input;
using reStation.Contracts;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class InputProfileAndControlsTests
{
    private sealed class StubReStationCpu : IReStationCpu
    {
        private readonly Dictionary<uint, uint> _words = new();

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

        public void SetWord(uint addr, uint value) => _words[addr & 0x001F_FFFFU] = value;

        public void SetHalf(uint addr, ushort value)
        {
            uint aligned = addr & 0x001F_FFFCU;
            uint cur = _words.TryGetValue(aligned, out uint existing) ? existing : 0U;
            int shift = (int)((addr & 2U) * 8U);
            _words[aligned] = (cur & ~(0xFFFFU << shift)) | ((uint)value << shift);
        }

        public byte Read8(uint addr)
        {
            uint w = Read32(addr & ~3U);
            int shift = (int)((addr & 3U) * 8U);
            return (byte)((w >> shift) & 0xFFU);
        }

        public ushort Read16(uint addr)
        {
            uint w = Read32(addr & ~3U);
            int shift = (int)((addr & 2U) * 8U);
            return (ushort)((w >> shift) & 0xFFFFU);
        }

        public uint Read32(uint addr) => _words.TryGetValue(addr & 0x001F_FFFFU, out uint val) ? val : 0U;
        public void Write8(uint addr, byte val) { }
        public void Write16(uint addr, ushort val) => SetHalf(addr, val);
        public void Write32(uint addr, uint val) => SetWord(addr, val);
        public uint GteReadData(int reg) => 0;
        public void GteWriteData(int reg, uint val) { }
        public uint GteReadControl(int reg) => 0;
        public void GteWriteControl(int reg, uint val) { }
        public void GteExecute(uint command) { }
        public void Call(uint pc) { }
        public void JumpIndirect(uint target) { }
        public void DispatchFunction(uint pc) { }
        public void Syscall(uint code) { }
        public void Break(uint code) { }
        public void PollEvents() { }
        public void RegisterModule(IRecompModule module) { }
        public void RequestExit() => ExitRequested = true;
        public void Lwl(int rt, uint addr) { }
        public void Lwr(int rt, uint addr) { }
        public void Swl(uint addr, uint val) { }
        public void Swr(uint addr, uint val) { }
        public void Mult(uint rs, uint rt) { }
        public void Multu(uint rs, uint rt) { }
        public void Div(uint rs, uint rt) { }
        public void Divu(uint rs, uint rt) { }
    }

    [Fact]
    public void InputProfile_Exports16ActionsWithLabelsAtMost13Characters()
    {
        Slus01115InputProfile profile = Slus01115InputProfile.Instance;
        Assert.Equal("Harvest Moon Modern PC", profile.ProfileDisplayName);
        Assert.Equal(16, profile.ModernActions.Count);

        foreach (GameActionDescriptor action in profile.ModernActions)
        {
            Assert.False(string.IsNullOrWhiteSpace(action.ActionId));
            Assert.False(string.IsNullOrWhiteSpace(action.Label));
            Assert.InRange(action.Label.Length, 1, 13);
        }
    }

    [Fact]
    public void InputProfile_UsesUniqueActionIdsAndValidSdlOrMouseBindingCodes()
    {
        Slus01115InputProfile profile = Slus01115InputProfile.Instance;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var defaultCodes = new HashSet<int>();

        foreach (GameActionDescriptor action in profile.ModernActions)
        {
            Assert.True(ids.Add(action.ActionId), $"Duplicate ActionId '{action.ActionId}'.");
            Assert.True(defaultCodes.Add(action.DefaultBindingCode), $"Duplicate DefaultBindingCode {action.DefaultBindingCode}.");
            bool validCode = action.DefaultBindingCode is (>= 4 and <= 511) or (>= 1001 and <= 1005);
            Assert.True(validCode, $"Action '{action.ActionId}' has invalid binding code {action.DefaultBindingCode}.");
        }
    }

    [Fact]
    public void InputProfile_AssignsWireOrderPsxPadMasksForContextualModernPcControls()
    {
        Dictionary<string, GameActionDescriptor> map = Slus01115InputProfile.Instance.ModernActions
            .ToDictionary(a => a.ActionId, StringComparer.Ordinal);

        Assert.Equal((ushort)0x8000, map["toolAction"].GameplayPadMask);
        Assert.Equal((ushort)0x4000, map["toolAction"].MenuPadMask);
        Assert.Equal(1001, map["toolAction"].DefaultBindingCode);

        Assert.Equal((ushort)0x4000, map["interactTalk"].GameplayPadMask);
        Assert.Equal((ushort)0x4000, map["interactTalk"].MenuPadMask);

        Assert.Equal((ushort)0x2000, map["runCancel"].GameplayPadMask);
        Assert.Equal(1002, map["runCancel"].DefaultBindingCode);

        Assert.Equal((ushort)0x1000, map["whistleHorse"].GameplayPadMask);
        Assert.True(map["quickSave"].IsQuickSave);
        Assert.Equal(0, map["quickSave"].GameplayPadMask);
        Assert.True(map["quickLoad"].IsQuickLoad);
        Assert.Equal(0, map["quickLoad"].GameplayPadMask);
    }

    [Theory]
    [InlineData(2U, 0U, true)]
    [InlineData(6U, 0U, true)]
    [InlineData(6U, 4U, true)]
    [InlineData(1U, 0U, false)]
    [InlineData(2U, 1U, false)]
    [InlineData(6U, 2U, false)]
    [InlineData(5U, 0U, false)]
    public void IsGameplayContextActive_EvaluatesOverlayIdAndSubmodeMatrix(uint overlayId, uint submodeState, bool expected)
    {
        var cpu = new StubReStationCpu();
        cpu.SetWord(Slus01115ModuleConstants.ActiveOverlayIdAddr, overlayId);
        cpu.SetWord(Slus01115ModuleConstants.SubmodeStateAddr, submodeState);

        bool actual = Slus01115InputProfile.Instance.IsGameplayContextActive(cpu);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(Slus01115ModuleConstants.DialogueActiveAddr, 1U, false)]
    [InlineData(Slus01115ModuleConstants.HudInventoryStateAddr, 2U, false)]
    [InlineData(Slus01115ModuleConstants.ShopMenuStateAddr, 1U, false)]
    [InlineData(Slus01115ModuleConstants.Part11UiStateAddr, 3U, false)]
    [InlineData(Slus01115ModuleConstants.Part11MapUiModalAddr, 1U, true)]
    [InlineData(Slus01115ModuleConstants.Part11UiMenuModeAddr, 4U, false)]
    [InlineData(Slus01115ModuleConstants.PlayerStatusFlagsAddr, 0x20000000U, false)]
    public void IsGameplayContextActive_ReturnsFalseWhenAnyModalOrLockFlagSet(uint addr, uint value, bool writeHalf)
    {
        var cpu = new StubReStationCpu();
        cpu.SetWord(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
        cpu.SetWord(Slus01115ModuleConstants.SubmodeStateAddr, 0U);
        Assert.True(Slus01115InputProfile.Instance.IsGameplayContextActive(cpu));

        if (writeHalf)
            cpu.SetHalf(addr, (ushort)value);
        else
            cpu.SetWord(addr, value);

        Assert.False(Slus01115InputProfile.Instance.IsGameplayContextActive(cpu));
    }

    [Fact]
    public void IsGameplayContextActive_IgnoresAdjacentUpperHalfwordAtMapModalAndUnrelatedPlayerBits()
    {
        var cpu = new StubReStationCpu();
        cpu.SetWord(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
        cpu.SetWord(Slus01115ModuleConstants.SubmodeStateAddr, 0U);
        cpu.SetHalf(Slus01115ModuleConstants.Part11MapUiModalAddr + 2U, 0xBEEF);
        cpu.SetWord(Slus01115ModuleConstants.PlayerStatusFlagsAddr, 0x0000001FU);

        Assert.True(Slus01115InputProfile.Instance.IsGameplayContextActive(cpu));
    }
}
