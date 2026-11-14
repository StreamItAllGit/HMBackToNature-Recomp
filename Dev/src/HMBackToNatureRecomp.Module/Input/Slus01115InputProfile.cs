// @module: HMBackToNatureRecomp.Module.Input.Slus01115InputProfile
// @purpose: Tier 3 Modern PC rebindable action profile and Free-Roam vs. Menu context detector for Harvest Moon: Back to Nature (SLUS-01115).
// @depends-on: System, System.Collections.Generic, reStation.Contracts, HMBackToNatureRecomp.Module.Contracts
// @exports: Slus01115InputProfile

using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Module.Input;

/// <summary>
/// Declares the 16-action <c>"Harvest Moon Modern PC"</c> Tier 3 input profile for <c>SLUS-01115</c>,
/// mapping contextual Free-Roam vs. Menu PS1 pad bitmasks and evaluating live gameplay state via <see cref="IReStationCpu"/>.
/// </summary>
public sealed class Slus01115InputProfile : IModuleInputProfileProvider
{
    private const ushort PadSelect = 0x0001;
    private const ushort PadStart = 0x0008;
    private const ushort PadUp = 0x0010;
    private const ushort PadRight = 0x0020;
    private const ushort PadDown = 0x0040;
    private const ushort PadLeft = 0x0080;
    private const ushort PadL2 = 0x0100;
    private const ushort PadR2 = 0x0200;
    private const ushort PadL1 = 0x0400;
    private const ushort PadR1 = 0x0800;
    private const ushort PadTriangle = 0x1000;
    private const ushort PadCircle = 0x2000;
    private const ushort PadCross = 0x4000;
    private const ushort PadSquare = 0x8000;

    private const uint OverlayMainGameplay = 2U;
    private const uint OverlayAltGameplay = 6U;
    private const uint PlayerStatusLockMask = 0x20000000U;

    /// <summary>Shared singleton instance consumed by the game module and host input router.</summary>
    public static Slus01115InputProfile Instance { get; } = new();

    private static readonly IReadOnlyList<GameActionDescriptor> s_actions =
    [
        new("toolAction", "Tool / Action", 1001, PadSquare, PadCross),
        new("interactTalk", "Interact/Talk", 44, PadCross, PadCross),
        new("runCancel", "Run / Cancel", 1002, PadCircle, PadCircle),
        new("whistleHorse", "Whistle Horse", 21, PadTriangle, PadTriangle),
        new("toolPrev", "Tool Prev", 20, PadL1, PadL1),
        new("toolNext", "Tool Next", 8, PadR1, PadR1),
        new("dogWhistle", "Dog Whistle", 29, PadL2, PadL2),
        new("showMap", "Show Map", 6, PadR2, PadR2),
        new("moveUp", "Move Up", 26, PadUp, PadUp),
        new("moveDown", "Move Down", 22, PadDown, PadDown),
        new("moveLeft", "Move Left", 4, PadLeft, PadLeft),
        new("moveRight", "Move Right", 7, PadRight, PadRight),
        new("statusMenu", "Status Menu", 40, PadStart, PadStart),
        new("farmMap", "Farm Map", 43, PadSelect, PadSelect),
        new("quickSave", "Quick Save", 62, 0, 0, IsQuickSave: true),
        new("quickLoad", "Quick Load", 66, 0, 0, IsQuickLoad: true)
    ];

    /// <inheritdoc />
    public string ProfileDisplayName => "Harvest Moon Modern PC";

    /// <inheritdoc />
    public IReadOnlyList<GameActionDescriptor> ModernActions => s_actions;

    /// <inheritdoc />
    public bool IsGameplayContextActive(IReStationCpu cpu)
    {
        ArgumentNullException.ThrowIfNull(cpu);

        uint activeOverlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        uint submodeState = cpu.Read32(Slus01115ModuleConstants.SubmodeStateAddr);
        bool inMainOverlay = (activeOverlayId == OverlayMainGameplay && submodeState == 0U)
                          || (activeOverlayId == OverlayAltGameplay && (submodeState == 0U || submodeState == 4U));
        if (!inMainOverlay)
            return false;

        if (cpu.Read32(Slus01115ModuleConstants.DialogueActiveAddr) != 0U)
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
        if ((cpu.Read32(Slus01115ModuleConstants.PlayerStatusFlagsAddr) & PlayerStatusLockMask) != 0U)
            return false;

        return true;
    }
}
