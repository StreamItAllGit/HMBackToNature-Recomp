// @module: HMBackToNatureRecomp.Module.Input.Slus01115NativeActionHook
// @purpose: Native PC action bridge handling SLUS-01115 Title "PRESS START" clicks, 45-degree isometric WASD projection, analog run thresholds, D-pad modes, held-item cancel fallback, and tool cycling.
// @depends-on: System, System.Reflection, reStation.Contracts, reStation.Core.Cpu, HMBackToNatureRecomp.Module.Contracts
// @exports: Slus01115NativeActionHook

using System.Reflection;
using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;
using reStation.Core.Cpu;

namespace HMBackToNatureRecomp.Module.Input;

/// <summary>
/// Context-aware native input hook for <c>SLUS-01115</c>: bridges Title screen <c>PRESS START</c> clicks without leaking into Name Entry,
/// rotates KBM WASD by 45 degrees in <c>cropGrid</c> mode, applies analog stick run/walk curves, and injects rising-edge <c>R2</c> tool-cycle chords.
/// </summary>
public sealed class Slus01115NativeActionHook : INativeGameActionHook
{
    private static readonly Func<PsxCpu, int, (byte LeftX, byte LeftY, byte RightX, byte RightY)>? s_getControllerAxes = CreateAxesAccessor();
    private const ushort PadSelect = 0x0001, PadStart = 0x0008;
    private const ushort PadUp = 0x0010, PadRight = 0x0020, PadDown = 0x0040, PadLeft = 0x0080;
    private const ushort PadDpadMask = PadUp | PadRight | PadDown | PadLeft;
    private const ushort PadL2 = 0x0100, PadR2 = 0x0200, PadL1 = 0x0400;
    private const ushort PadCircle = 0x2000, PadCross = 0x4000, PadSquare = 0x8000;

    public const uint SplashOverlayId = 0x01U;
    public const uint TitleOverlayId = 0x0DU;
    private const uint TitlePhaseAddr = 0x800C4A24U;
    public const ushort TitlePhaseLogoIntro = 2, TitlePhasePressStart = 6, TitlePhaseMenuSelect = 7, TitlePhasePressStartAlt = 0x1D;
    private const uint HeldItemStateAddr = 0x80071A22U;
    private const float StickDeadzone = 0.25f, QuickModeRunMagSq = 0.72f, DpadWalkModeRunMagSq = 0.45f;

    private ushort _pendingOrMask;
    private ushort _pendingClearMask;
    private bool _suppressMenuConfirmUntilRelease;
    private bool _confirmStartedOnMenuSelect;

    /// <summary>Returns and clears any pending wire-order PS1 pad override queued for sub-tick injection.</summary>
    public (ushort OrMask, ushort ClearMask) ConsumePendingPadOverride()
    {
        ushort orMask = _pendingOrMask, clearMask = _pendingClearMask;
        _pendingOrMask = 0;
        _pendingClearMask = 0;
        return (orMask, clearMask);
    }

    /// <summary>Clears any queued pad override state (e.g. on module stop or fixture reset).</summary>
    public void Reset()
    {
        _pendingOrMask = 0;
        _pendingClearMask = 0;
        _suppressMenuConfirmUntilRelease = false;
        _confirmStartedOnMenuSelect = false;
    }

    /// <inheritdoc />
    public void ApplyNativeActions(
        IReStationCpuEx cpu, ReadOnlySpan<string> activeActions, ReadOnlySpan<string> pressedActions,
        (float MoveX, float MoveY, float LookX, float LookY) axes, bool gameplayActive, out bool releaseMouseCapture)
    {
        var context = new NativeGameActionContext(axes.MoveX, axes.MoveY, axes.LookX, axes.LookY);
        ApplyNativeActions(cpu, activeActions, pressedActions, in context, gameplayActive, out releaseMouseCapture);
    }

    /// <inheritdoc />
    public void ApplyNativeActions(
        IReStationCpuEx cpu, ReadOnlySpan<string> activeActions, ReadOnlySpan<string> pressedActions,
        in NativeGameActionContext context, bool gameplayActive, out bool releaseMouseCapture)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        ushort orMask = 0, clearMask = 0;

        if (!gameplayActive)
        {
            releaseMouseCapture = true;
            ApplyMenuNavigation(in context, activeActions, ref orMask);
            ApplyTitleBridge(cpu, activeActions, pressedActions, ref orMask, ref clearMask);
        }
        else
        {
            _suppressMenuConfirmUntilRelease = false;
            _confirmStartedOnMenuSelect = false;
            releaseMouseCapture = ContainsAny(pressedActions, "inventory", "journal", "map", "pause");
            ApplyGameplayActions(cpu, activeActions, pressedActions, in context, ref orMask, ref clearMask);
        }

        _pendingOrMask = orMask;
        _pendingClearMask = clearMask;

        if ((orMask != 0 || clearMask != 0) && cpu is PsxCpu psxCpu)
        {
            ushort updated = (ushort)((psxCpu.GetControllerButtons(0) & ~clearMask) | orMask);
            (byte lx, byte ly, byte rx, byte ry) = s_getControllerAxes is not null
                ? s_getControllerAxes(psxCpu, 0)
                : ((byte)0x80, (byte)0x80, (byte)0x80, (byte)0x80);
            psxCpu.SetControllerState(0, updated, lx, ly, rx, ry);
        }
    }

    private static void ApplyMenuNavigation(in NativeGameActionContext context, ReadOnlySpan<string> activeActions, ref ushort orMask)
    {
        uint gp = context.GamepadButtonsMask;
        if (HasGamepadCode(gp, GamepadBindingCode.DPadUp)) orMask |= PadUp;
        if (HasGamepadCode(gp, GamepadBindingCode.DPadDown)) orMask |= PadDown;
        if (HasGamepadCode(gp, GamepadBindingCode.DPadLeft)) orMask |= PadLeft;
        if (HasGamepadCode(gp, GamepadBindingCode.DPadRight)) orMask |= PadRight;
        orMask |= MapAnalogStick(in context, out _);
        if (Contains(activeActions, "moveUp")) orMask |= PadUp;
        if (Contains(activeActions, "moveDown")) orMask |= PadDown;
        if (Contains(activeActions, "moveLeft")) orMask |= PadLeft;
        if (Contains(activeActions, "moveRight")) orMask |= PadRight;
    }

    private void ApplyTitleBridge(
        IReStationCpuEx cpu, ReadOnlySpan<string> activeActions, ReadOnlySpan<string> pressedActions,
        ref ushort orMask, ref ushort clearMask)
    {
        uint activeOverlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        ushort titlePhase = cpu.Read16(TitlePhaseAddr);
        bool confirmHeld = ContainsAny(activeActions, "menuConfirm", "primaryAttack") ||
                           ContainsAny(pressedActions, "menuConfirm", "primaryAttack") ||
                           Contains(activeActions, "pause") ||
                           Contains(pressedActions, "pause");
        if (!confirmHeld)
        {
            _suppressMenuConfirmUntilRelease = false;
            _confirmStartedOnMenuSelect = false;
        }

        bool onLogoOrPressStart = activeOverlayId is 0U or SplashOverlayId ||
            (activeOverlayId == TitleOverlayId && titlePhase is TitlePhaseLogoIntro or TitlePhasePressStart or TitlePhasePressStartAlt);
        if (onLogoOrPressStart)
        {
            _confirmStartedOnMenuSelect = false;
            if (ContainsAny(activeActions, "menuConfirm", "primaryAttack") || ContainsAny(pressedActions, "menuConfirm", "primaryAttack"))
            {
                orMask |= PadStart;
                clearMask |= PadCross;
                _suppressMenuConfirmUntilRelease = true;
            }
            return;
        }

        if (activeOverlayId == TitleOverlayId && titlePhase == TitlePhaseMenuSelect)
        {
            bool freshPress = ContainsAny(pressedActions, "primaryAttack", "menuConfirm");
            if (freshPress && !_suppressMenuConfirmUntilRelease)
                _confirmStartedOnMenuSelect = true;

            if (_suppressMenuConfirmUntilRelease || (confirmHeld && !_confirmStartedOnMenuSelect))
            {
                _suppressMenuConfirmUntilRelease = confirmHeld;
                clearMask |= (PadCross | PadStart);
                return;
            }

            if (Contains(pressedActions, "primaryAttack"))
                orMask |= PadCross;
        }
        else
        {
            _confirmStartedOnMenuSelect = false;
        }
    }

    private static void ApplyGameplayActions(
        IReStationCpuEx cpu, ReadOnlySpan<string> activeActions, ReadOnlySpan<string> pressedActions,
        in NativeGameActionContext context, ref ushort orMask, ref ushort clearMask)
    {
        clearMask |= PadDpadMask;
        string dpadMode = NativeInputModeIds.NormalizeControllerDpadMode(
            context.GetOption("controllerDpadMode", context.ControllerDpadMode));
        string isoMode = NativeInputModeIds.NormalizeIsometricMoveMode(
            context.GetOption("isometricMoveMode", context.IsometricMoveMode));

        bool sprintHeld = Contains(activeActions, "sprint");
        bool secondaryActive = Contains(activeActions, "secondaryAction");
        if (secondaryActive)
            orMask |= cpu.Read8(HeldItemStateAddr) != 0 ? PadSquare : PadCircle;

        if (Contains(pressedActions, "cyclePrev"))
        {
            orMask |= (ushort)(PadR2 | PadLeft);
            ApplyQuickActionShortcuts(activeActions, dpadMode, in context, ref orMask);
            return;
        }
        if (Contains(pressedActions, "cycleNext"))
        {
            orMask |= (ushort)(PadR2 | PadRight);
            ApplyQuickActionShortcuts(activeActions, dpadMode, in context, ref orMask);
            return;
        }

        ushort kbmDir = context.KbmMoveMask != 0
            ? MapKbmMaskDirection(context.KbmMoveMask, isoMode)
            : (context.GamepadButtonsMask == 0
                ? MapKbmDirection(activeActions, isoMode)
                : (ushort)0);
        ushort stickDir = MapAnalogStick(in context, out float stickMagSq);
        bool stickMoving = stickDir != 0;

        ushort controllerDpadDir = 0;
        if (context.ControllerConnected && dpadMode != NativeInputModeIds.ControllerDpadQuickActions)
        {
            controllerDpadDir = ReadUnclaimedControllerDpadMove(in context);
            ApplyExplicitQuickActionsOnly(activeActions, allowLegacyDpadAliases: true, ref orMask);
        }
        else
        {
            ApplyQuickActionShortcuts(activeActions, dpadMode, in context, ref orMask);
        }

        orMask |= (ushort)(kbmDir | stickDir | controllerDpadDir);
        ApplyMovementSpeed(dpadMode, controllerDpadDir != 0, stickMoving, stickMagSq, sprintHeld, secondaryActive, ref orMask, ref clearMask);
    }

    private static ushort ReadUnclaimedControllerDpadMove(in NativeGameActionContext context)
    {
        uint gp = context.GamepadButtonsMask;
        if (gp == 0) return 0;
        byte claimed = context.ControllerDpadClaimedByNonMoveMask;
        bool up = (claimed & 1) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadUp);
        bool down = (claimed & 2) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadDown);
        bool left = (claimed & 4) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadLeft);
        bool right = (claimed & 8) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadRight);
        return MapScreenAxes(up, down, left, right, rotate45: false);
    }

    private static void ApplyQuickActionShortcuts(
        ReadOnlySpan<string> activeActions, string dpadMode, in NativeGameActionContext context, ref ushort orMask)
    {
        if (dpadMode == NativeInputModeIds.ControllerDpadQuickActions && context.GamepadButtonsMask != 0)
        {
            uint gp = context.GamepadButtonsMask;
            byte claimed = context.ControllerDpadClaimedByNonMoveMask;
            if ((claimed & 1) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadUp)) orMask |= PadL2;
            if ((claimed & 2) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadDown)) orMask |= PadL1;
            if ((claimed & 4) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadLeft)) orMask |= PadSelect;
            if ((claimed & 8) == 0 && HasGamepadCode(gp, GamepadBindingCode.DPadRight)) orMask |= PadStart;
        }
        ApplyExplicitQuickActionsOnly(activeActions, allowLegacyDpadAliases: true, ref orMask);
    }

    private static void ApplyExplicitQuickActionsOnly(ReadOnlySpan<string> activeActions, bool allowLegacyDpadAliases, ref ushort orMask)
    {
        if (!allowLegacyDpadAliases) return;
        if (Contains(activeActions, "callMount")) orMask |= PadL2;
        if (Contains(activeActions, "callCompanion")) orMask |= PadL1;
        if (Contains(activeActions, "journal")) orMask |= PadStart;
        if (Contains(activeActions, "map")) orMask |= PadSelect;
    }

    private static ushort MapKbmMaskDirection(byte kbmMask, string isoMode)
        => MapScreenAxes(
            (kbmMask & 1) != 0, (kbmMask & 2) != 0,
            (kbmMask & 4) != 0, (kbmMask & 8) != 0,
            rotate45: isoMode != NativeInputModeIds.IsometricMoveScreenSpace);

    private static bool HasGamepadCode(uint mask, int gamepadCode) =>
        gamepadCode is >= GamepadBindingCode.MinCode and <= GamepadBindingCode.MaxCode &&
        (mask & (1u << (gamepadCode - GamepadBindingCode.MinCode))) != 0u;

    private static void ApplyMovementSpeed(
        string dpadMode, bool controllerDpadMoving, bool stickMoving, float stickMagSq,
        bool sprintHeld, bool secondaryActive, ref ushort orMask, ref ushort clearMask)
    {
        if (sprintHeld) { orMask |= PadCircle; return; }

        if (dpadMode == NativeInputModeIds.ControllerDpadWalkStickRun)
        {
            if (stickMoving && stickMagSq > DpadWalkModeRunMagSq) orMask |= PadCircle;
            else if ((controllerDpadMoving || stickMoving) && !secondaryActive) clearMask |= PadCircle;
            return;
        }
        if (dpadMode == NativeInputModeIds.ControllerStickWalkDpadRun)
        {
            if (controllerDpadMoving) orMask |= PadCircle;
            else if (stickMoving && !secondaryActive) clearMask |= PadCircle;
            return;
        }

        if (stickMoving && stickMagSq > QuickModeRunMagSq) orMask |= PadCircle;
        else if (stickMoving && !secondaryActive) clearMask |= PadCircle;
    }

    private static ushort MapKbmDirection(ReadOnlySpan<string> activeActions, string isoMode)
        => MapScreenAxes(
            Contains(activeActions, "moveUp"), Contains(activeActions, "moveDown"),
            Contains(activeActions, "moveLeft"), Contains(activeActions, "moveRight"),
            rotate45: isoMode != NativeInputModeIds.IsometricMoveScreenSpace);

    private static ushort MapScreenAxes(bool up, bool down, bool left, bool right, bool rotate45)
    {
        int x = (right ? 1 : 0) - (left ? 1 : 0);
        int y = (up ? 1 : 0) - (down ? 1 : 0);
        int gx = rotate45 ? y + x : x;
        int gy = rotate45 ? y - x : y;
        ushort mask = 0;
        if (gy > 0) mask |= PadUp; else if (gy < 0) mask |= PadDown;
        if (gx < 0) mask |= PadLeft; else if (gx > 0) mask |= PadRight;
        return mask;
    }

    private static ushort MapAnalogStick(in NativeGameActionContext context, out float magSq)
    {
        if (!context.ControllerConnected) { magSq = 0f; return 0; }
        float lx = context.RawLeftStickX, ly = context.RawLeftStickY;
        magSq = (lx * lx) + (ly * ly);
        ushort mask = 0;
        if (ly < -StickDeadzone) mask |= PadUp; else if (ly > StickDeadzone) mask |= PadDown;
        if (lx < -StickDeadzone) mask |= PadLeft; else if (lx > StickDeadzone) mask |= PadRight;
        return mask;
    }

    private static bool Contains(ReadOnlySpan<string> span, string actionId)
    {
        for (int i = 0; i < span.Length; i++)
            if (string.Equals(span[i], actionId, StringComparison.Ordinal)) return true;
        return false;
    }

    private static bool ContainsAny(ReadOnlySpan<string> span, string a, string b)
        => Contains(span, a) || Contains(span, b);

    private static Func<PsxCpu, int, (byte LeftX, byte LeftY, byte RightX, byte RightY)>? CreateAxesAccessor()
    {
        MethodInfo? mi = typeof(PsxCpu).GetMethod(
            "GetControllerAxes",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null,
            [typeof(int)],
            null);
        return mi?.CreateDelegate<Func<PsxCpu, int, (byte LeftX, byte LeftY, byte RightX, byte RightY)>>();
    }

    private static bool ContainsAny(ReadOnlySpan<string> span, string a, string b, string c, string d)
        => Contains(span, a) || Contains(span, b) || Contains(span, c) || Contains(span, d);
}
