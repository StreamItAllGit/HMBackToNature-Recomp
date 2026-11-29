// @module: HMBackToNatureRecomp.Tests.InputProfileAndControlsTests
// @purpose: Verifies the 3-tier control schema, <=13-char action labels, wire-order pad masks, and Tier R gameplay-vs-menu RAM predicates.
// @depends-on: Xunit, reStation.Contracts, HMBackToNatureRecomp.Module
// @exports: InputProfileAndControlsTests

using HMBackToNatureRecomp.Module;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Input;
using reStation.Contracts;
using reStation.Core.Input;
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
    public void InputProfile_Exports21SchemaBActionsWithLabelsAtMost13Characters()
    {
        Slus01115InputProfile profile = Slus01115InputProfile.Instance;
        Assert.Equal("Harvest Moon Modern PC", profile.ProfileDisplayName);
        Assert.Equal(21, profile.ModernActions.Count);

        foreach (GameActionDescriptor action in profile.ModernActions)
        {
            Assert.False(string.IsNullOrWhiteSpace(action.ActionId));
            Assert.False(string.IsNullOrWhiteSpace(action.Label));
            Assert.InRange(action.Label.Length, 1, 13);
        }
    }

    [Fact]
    public void InputProfile_UsesUniqueActionIdsAndValidSchemaBMultiDeviceBindingCodes()
    {
        Slus01115InputProfile profile = Slus01115InputProfile.Instance;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        string[] expectedIds =
        [
            "moveUp", "moveDown", "moveLeft", "moveRight",
            "primaryAttack", "interact", "useItem", "secondaryAction",
            "sprint", "cyclePrev", "cycleNext", "callMount", "callCompanion",
            "inventory", "journal", "map", "pause", "menuConfirm", "menuCancel",
            "quickSave", "quickLoad"
        ];

        foreach (GameActionDescriptor action in profile.ModernActions)
        {
            Assert.True(ids.Add(action.ActionId), $"Duplicate ActionId '{action.ActionId}'.");
            Assert.InRange(action.DefaultBindingCodes.Count, 1, GameActionDescriptor.MaxBindingsPerDevice);
            foreach (int code in action.DefaultBindingCodes)
            {
                bool validCode = code is (>= 4 and <= 511) or (>= 1001 and <= 1007);
                Assert.True(validCode, $"Action '{action.ActionId}' has invalid KBM/mouse code {code}.");
            }
            Assert.InRange(action.DefaultControllerCodes.Count, 0, GameActionDescriptor.MaxBindingsPerDevice);
            foreach (int padCode in action.DefaultControllerCodes)
                Assert.InRange(padCode, 2001, 2032);
        }

        Assert.Equal(expectedIds.Length, ids.Count);
        foreach (string id in expectedIds)
            Assert.Contains(id, ids);
    }

    [Fact]
    public void InputProfile_AssignsSchemaBWireOrderPsxPadMasksAndMouseWheelBindings()
    {
        Dictionary<string, GameActionDescriptor> map = Slus01115InputProfile.Instance.ModernActions
            .ToDictionary(a => a.ActionId, StringComparer.Ordinal);

        Assert.Equal((ushort)0x8000, map["primaryAttack"].GameplayPadMask);
        Assert.Equal(1001, map["primaryAttack"].DefaultBindingCode);
        Assert.Equal(new[] { 1001, 6 }, map["primaryAttack"].DefaultBindingCodes);
        Assert.Equal(new[] { GamepadBindingCode.West, GamepadBindingCode.RT }, map["primaryAttack"].DefaultControllerCodes);

        Assert.Equal((ushort)0x4000, map["interact"].GameplayPadMask);
        Assert.Equal(new[] { 8, 44, 1002 }, map["interact"].DefaultBindingCodes);

        Assert.Equal((ushort)0x2000, map["sprint"].GameplayPadMask);
        Assert.Equal((ushort)0x1000, map["inventory"].GameplayPadMask);
        Assert.Equal(new[] { 1006, 47, 30 }, map["cyclePrev"].DefaultBindingCodes);
        Assert.Equal(new[] { 1007, 48, 31 }, map["cycleNext"].DefaultBindingCodes);

        Assert.True(map["quickSave"].IsQuickSave);
        Assert.Equal(0, map["quickSave"].GameplayPadMask);
        Assert.True(map["quickLoad"].IsQuickLoad);
        Assert.Equal(0, map["quickLoad"].GameplayPadMask);
    }

    [Theory]
    [InlineData(2U, 0U, true)]
    [InlineData(2U, 2U, true)]
    [InlineData(6U, 0U, true)]
    [InlineData(6U, 2U, true)]
    [InlineData(6U, 4U, true)]
    [InlineData(0x0EU, 2U, true)]
    [InlineData(0x0FU, 2U, true)]
    [InlineData(0x13U, 2U, true)]
    [InlineData(0x14U, 2U, true)]
    [InlineData(1U, 0U, false)]
    [InlineData(2U, 1U, false)]
    [InlineData(6U, 1U, false)]
    [InlineData(6U, 3U, false)]
    [InlineData(0x0EU, 1U, false)]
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
    [InlineData(Slus01115ModuleConstants.CoreEngineFlags0Addr, Slus01115ModuleConstants.CoreEngineUiModalMask, false)]
    [InlineData(Slus01115ModuleConstants.HudInventoryStateAddr, 2U, false)]
    [InlineData(Slus01115ModuleConstants.ShopMenuStateAddr, 1U, false)]
    [InlineData(Slus01115ModuleConstants.Part11UiStateAddr, 3U, false)]
    [InlineData(Slus01115ModuleConstants.Part11MapUiModalAddr, 1U, true)]
    [InlineData(Slus01115ModuleConstants.Part11UiMenuModeAddr, 4U, false)]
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
        cpu.SetWord(Slus01115ModuleConstants.DialogueActiveAddr, 0x0000FF00U); // adjacent g_core_evt_portrait_buf_if_clear_flag byte at +1
        cpu.SetHalf(Slus01115ModuleConstants.Part11MapUiModalAddr + 2U, 0xBEEF);
        cpu.SetWord(Slus01115ModuleConstants.PlayerStatusFlagsAddr, 0x0000001FU);

        Assert.True(Slus01115InputProfile.Instance.IsGameplayContextActive(cpu));
    }

    [Fact]
    public void IsGameplayContextActive_RemainsTrueDuringFreeRoamActionAnimationBit()
    {
        var cpu = new StubReStationCpu();
        cpu.SetWord(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x0EU);
        cpu.SetWord(Slus01115ModuleConstants.SubmodeStateAddr, 2U);
        cpu.SetWord(Slus01115ModuleConstants.PlayerStatusFlagsAddr, 0x20000000U);

        Assert.True(Slus01115InputProfile.Instance.IsGameplayContextActive(cpu));

        cpu.SetWord(Slus01115ModuleConstants.CoreEngineFlags0Addr, Slus01115ModuleConstants.CoreEngineUiModalMask);
        Assert.False(Slus01115InputProfile.Instance.IsGameplayContextActive(cpu));
    }

    [Fact]
    public void InputProfile_ResolvesEscDualStartCircleConflict_KeepingEscOnlyOnPause()
    {
        Slus01115InputProfile profile = Slus01115InputProfile.Instance;
        Dictionary<string, GameActionDescriptor> map = profile.ModernActions
            .ToDictionary(a => a.ActionId, StringComparer.Ordinal);

        Assert.Equal(new[] { 41, 19 }, map["pause"].DefaultBindingCodes);
        Assert.Equal((ushort)0x0008, map["pause"].GameplayPadMask);
        Assert.Equal((ushort)0x0008, map["pause"].MenuPadMask);

        Assert.DoesNotContain(41, map["menuCancel"].DefaultBindingCodes);
        Assert.Equal(new[] { KeyBindingsConfig.MouseRight, 42 }, map["menuCancel"].DefaultBindingCodes);
        Assert.Equal((ushort)0x2000, map["menuCancel"].MenuPadMask);

        string[] actionsUsingEsc = profile.ModernActions
            .Where(a => a.DefaultBindingCodes.Contains(41))
            .Select(a => a.ActionId)
            .ToArray();
        Assert.Equal(new[] { "pause" }, actionsUsingEsc);
    }

    [Fact]
    public void InputProfile_AndGameModule_ExportControlOptionsForDpadAndIsometricModes()
    {
        Slus01115InputProfile profile = Slus01115InputProfile.Instance;
        using var module = new HMBackToNatureGameModule();

        Assert.Equal(7, profile.ControlOptions.Count);
        Assert.Equal(profile.ControlOptions.Count, module.ControlOptions.Count);
        Assert.Contains(profile.ControlOptions, o => o.OptionId == "stickDeadzoneInnerPercent" && o.DefaultValue == "15");
        Assert.Contains(profile.ControlOptions, o => o.OptionId == "stickDeadzoneOuterPercent" && o.DefaultValue == "95");

        GameControlOptionDescriptor dpadOpt = module.ControlOptions[0];
        Assert.Equal("controllerDpadMode", dpadOpt.OptionId);
        Assert.Equal("Controller D-Pad Mode", dpadOpt.Label);
        Assert.Equal("quickActions", dpadOpt.DefaultValue);
        Assert.Equal("Controls", dpadOpt.Category);
        Assert.Equal(
            new[] { "quickActions", "dpadWalkStickRun", "stickWalkDpadRun" },
            dpadOpt.Choices.Select(c => c.Value).ToArray());

        GameControlOptionDescriptor isoOpt = module.ControlOptions[1];
        Assert.Equal("isometricMoveMode", isoOpt.OptionId);
        Assert.Equal("Isometric Movement", isoOpt.Label);
        Assert.Equal("cropGrid", isoOpt.DefaultValue);
        Assert.Equal("Controls", isoOpt.Category);
        Assert.Equal(
            new[] { "cropGrid", "screenSpace" },
            isoOpt.Choices.Select(c => c.Value).ToArray());
    }
}
