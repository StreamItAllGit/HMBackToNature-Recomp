// @module: HMBackToNatureRecomp.Module.Input.Slus01115InputProfile
// @purpose: Schema B 21-action Tier 3 Modern PC rebindable input profile and Free-Roam vs. Menu context detector for Harvest Moon: Back to Nature (SLUS-01115).
// @depends-on: System, System.Collections.Generic, reStation.Contracts, reStation.Core.Input, HMBackToNatureRecomp.Module.Contracts
// @exports: Slus01115InputProfile

using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;
using reStation.Core.Input;

namespace HMBackToNatureRecomp.Module.Input;

/// <summary>
/// Declares the 21-action Schema B <c>"Harvest Moon Modern PC"</c> Tier 3 input profile for <c>SLUS-01115</c>,
/// exporting multi-slot KBM + controller defaults, keeping every label within 13 characters, and evaluating
/// live gameplay context via <see cref="IReStationCpu"/>.
/// </summary>
public sealed class Slus01115InputProfile : IModuleInputProfileProvider
{
    private const ushort PadSelect = 0x0001;
    private const ushort PadStart = 0x0008;
    private const ushort PadUp = 0x0010;
    private const ushort PadRight = 0x0020;
    private const ushort PadDown = 0x0040;
    private const ushort PadLeft = 0x0080;
    private const ushort PadL1 = 0x0400;
    private const ushort PadR1 = 0x0800;
    private const ushort PadTriangle = 0x1000;
    private const ushort PadCircle = 0x2000;
    private const ushort PadCross = 0x4000;
    private const ushort PadSquare = 0x8000;

    private const uint OverlayMainGameplay = 2U;
    private const uint OverlayAltGameplay = 6U;
    private const uint OverlayLoadContinueGameplay = 0x0EU;
    private const uint OverlayMinigameReturnGameplay = 0x0FU;
    private const uint OverlayMorningGameplay = 0x13U;
    private const uint OverlayPostIntroGameplay = 0x14U;

    /// <summary>Shared singleton instance consumed by the game module and host input router.</summary>
    public static Slus01115InputProfile Instance { get; } = new();

    private static readonly IReadOnlyList<GameActionDescriptor> s_actions =
    [
        new("moveUp", "Move Up", [26, 82], [GamepadBindingCode.DPadUp], PadUp, PadUp),
        new("moveDown", "Move Down", [22, 81], [GamepadBindingCode.DPadDown], PadDown, PadDown),
        new("moveLeft", "Move Left", [4, 80], [GamepadBindingCode.DPadLeft], PadLeft, PadLeft),
        new("moveRight", "Move Right", [7, 79], [GamepadBindingCode.DPadRight], PadRight, PadRight),
        new("primaryAttack", "Use / Tool", [KeyBindingsConfig.MouseLeft, 6], [GamepadBindingCode.West, GamepadBindingCode.RT], PadSquare, 0),
        new("interact", "Interact", [8, 44, KeyBindingsConfig.MouseRight], [GamepadBindingCode.South], PadCross, 0),
        new("useItem", "Pocket / Bag", [20, 9], [GamepadBindingCode.East], PadR1, 0),
        new("secondaryAction", "Eat / Action", [21, 27, KeyBindingsConfig.MouseX1], [GamepadBindingCode.LT], 0, 0),
        new("sprint", "Run / Sprint", [225, 226], [GamepadBindingCode.L3], PadCircle, 0),
        new("cyclePrev", "Prev Slot", [KeyBindingsConfig.MouseWheelUp, 47, 30], [GamepadBindingCode.LB], 0, PadL1),
        new("cycleNext", "Next Slot", [KeyBindingsConfig.MouseWheelDown, 48, 31], [GamepadBindingCode.RB], 0, PadR1),
        new("callMount", "Whistle Horse", [11], [], 0, 0),
        new("callCompanion", "Whistle Dog", [10], [], 0, 0),
        new("inventory", "Rucksack", [43, 12, 5], [GamepadBindingCode.North], PadTriangle, PadTriangle),
        new("journal", "Farm Status", [13, 14], [GamepadBindingCode.R3], 0, 0),
        new("map", "Town Map", [16, 17], [GamepadBindingCode.Back, GamepadBindingCode.Touchpad], 0, 0),
        new("pause", "System Menu", [41, 19], [GamepadBindingCode.Start], PadStart, PadStart),
        new("menuConfirm", "Confirm", [8, 40, 44], [GamepadBindingCode.South, GamepadBindingCode.Start], 0, PadCross),
        new("menuCancel", "Cancel", [KeyBindingsConfig.MouseRight, 42], [GamepadBindingCode.East], 0, PadCircle),
        new("quickSave", "Quick Save", [62], [], 0, 0, IsQuickSave: true),
        new("quickLoad", "Quick Load", [66], [], 0, 0, IsQuickLoad: true)
    ];

    private static readonly IReadOnlyList<GameControlOptionDescriptor> s_controlOptions =
    [
        new(
            "controllerDpadMode",
            "Controller D-Pad Mode",
            NativeInputModeIds.ControllerDpadQuickActions,
            [
                new GameControlOptionChoice(NativeInputModeIds.ControllerDpadQuickActions, "Quick Actions"),
                new GameControlOptionChoice(NativeInputModeIds.ControllerDpadWalkStickRun, "D-Pad Walk"),
                new GameControlOptionChoice(NativeInputModeIds.ControllerStickWalkDpadRun, "Stick Walk")
            ],
            "Controls"),
        new(
            "isometricMoveMode",
            "Isometric Movement",
            NativeInputModeIds.IsometricMoveCropGrid,
            [
                new GameControlOptionChoice(NativeInputModeIds.IsometricMoveCropGrid, "Crop Grid"),
                new GameControlOptionChoice(NativeInputModeIds.IsometricMoveScreenSpace, "Screen Space")
            ],
            "Controls"),
        new(
            "indoorWidthClampPx",
            "Indoor Room Clamp",
            "320",
            [
                new GameControlOptionChoice("256", "256 px"),
                new GameControlOptionChoice("320", "320 px"),
                new GameControlOptionChoice("384", "384 px"),
                new GameControlOptionChoice("480", "480 px"),
                new GameControlOptionChoice("640", "640 px")
            ],
            "Video"),
        new(
            "isHudPinned4By3",
            "Pin HUD to 4:3",
            "true",
            [
                new GameControlOptionChoice("true", "4:3 Safe"),
                new GameControlOptionChoice("false", "Full Width")
            ],
            "Video"),
        new(
            "shouldSuppress480iSmoothing",
            "480i Smooth Guard",
            "true",
            [
                new GameControlOptionChoice("true", "Suppress 480i"),
                new GameControlOptionChoice("false", "Allow 480i")
            ],
            "Video"),
        new(
            "stickDeadzoneInnerPercent",
            "Stick Deadzone",
            "15",
            [
                new GameControlOptionChoice("10", "10% Inner"),
                new GameControlOptionChoice("15", "15% Inner"),
                new GameControlOptionChoice("20", "20% Inner"),
                new GameControlOptionChoice("25", "25% Inner")
            ],
            "Controls"),
        new(
            "stickDeadzoneOuterPercent",
            "Stick Outer Cap",
            "95",
            [
                new GameControlOptionChoice("85", "85% Outer"),
                new GameControlOptionChoice("90", "90% Outer"),
                new GameControlOptionChoice("95", "95% Outer"),
                new GameControlOptionChoice("100", "100% Outer")
            ],
            "Controls")
    ];

    /// <inheritdoc />
    public string ProfileDisplayName => "Harvest Moon Modern PC";

    /// <inheritdoc />
    public IReadOnlyList<GameActionDescriptor> ModernActions => s_actions;

    /// <inheritdoc />
    public IReadOnlyList<GameControlOptionDescriptor> ControlOptions => s_controlOptions;

    /// <inheritdoc />
    public bool IsGameplayContextActive(IReStationCpu cpu)
    {
        ArgumentNullException.ThrowIfNull(cpu);

        uint activeOverlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        uint submodeState = cpu.Read32(Slus01115ModuleConstants.SubmodeStateAddr);
        bool inMainOverlay = activeOverlayId is OverlayMainGameplay
                                               or OverlayAltGameplay
                                               or OverlayLoadContinueGameplay
                                               or OverlayMinigameReturnGameplay
                                               or OverlayMorningGameplay
                                               or OverlayPostIntroGameplay
                          && submodeState is 0U or 2U or 4U;
        if (!inMainOverlay)
            return false;

        if (cpu.Read8(Slus01115ModuleConstants.DialogueActiveAddr) != 0)
            return false;
        if ((cpu.Read32(Slus01115ModuleConstants.CoreEngineFlags0Addr) & Slus01115ModuleConstants.CoreEngineUiModalMask) != 0U)
            return false;
        if (cpu.Read32(Slus01115ModuleConstants.HudInventoryStateAddr) != 0U)
            return false;
        if (cpu.Read32(Slus01115ModuleConstants.ShopMenuStateAddr) != 0U)
            return false;
        if (cpu.Read32(Slus01115ModuleConstants.Part11UiStateAddr) != 0U)
            return false;
        if (cpu.Read16(Slus01115ModuleConstants.Part11MapUiModalAddr) != 0)
            return false;
        if (cpu.Read32(Slus01115ModuleConstants.Part11UiMenuModeAddr) != 0U)
            return false;

        return true;
    }
}
