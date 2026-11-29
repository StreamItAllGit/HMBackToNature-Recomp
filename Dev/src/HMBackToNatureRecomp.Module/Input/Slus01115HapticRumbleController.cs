// @module: HMBackToNatureRecomp.Module.Input.Slus01115HapticRumbleController
// @purpose: Read-only committed-tick haptic rumble observer translating guest SIO0 DualShock motor levels with zero guest RAM mutations.
// @depends-on: System, reStation.Contracts, reStation.Core.Cpu
// @exports: Slus01115HapticSample, Slus01115HapticRumbleController

using reStation.Contracts;
using reStation.Core.Cpu;

namespace HMBackToNatureRecomp.Module.Input;

/// <summary>Committed-tick haptic telemetry captured from guest SIO0 rumble registers.</summary>
public sealed record Slus01115HapticSample(
    bool IsEnabled,
    byte SmallMotor,
    byte LargeMotor,
    long PulseCount,
    bool HasGuestRamMutation);

/// <summary>Reads guest SIO0 motor levels strictly outside sub-tick renders with zero guest RAM mutations.</summary>
public sealed class Slus01115HapticRumbleController
{
    public bool IsEnabled { get; private set; } = true;
    public byte LastSmallMotor { get; private set; }
    public byte LastLargeMotor { get; private set; }
    public long PulseCount { get; private set; }
    public bool HasGuestRamMutation { get; private set; }

    /// <summary>Reads committed Port 1 motor state on real frame boundaries (refuses mutation during sub-tick passes).</summary>
    public Slus01115HapticSample ObserveTickEnd(IReStationCpu? cpu, bool isRumbleEnabled)
    {
        IsEnabled = isRumbleEnabled;
        if (cpu is IReStationCpuEx { InSubTickRender: true })
            return Snapshot();

        if (!isRumbleEnabled || cpu is not PsxCpu psxCpu)
        {
            LastSmallMotor = 0;
            LastLargeMotor = 0;
            return Snapshot();
        }

        (byte small, byte large) = psxCpu.Joypad.GetMotorState(0);
        LastSmallMotor = small;
        LastLargeMotor = large;
        if (small != 0 || large != 0)
            PulseCount++;
        return Snapshot();
    }

    public void Reset()
    {
        LastSmallMotor = 0;
        LastLargeMotor = 0;
        PulseCount = 0;
        HasGuestRamMutation = false;
    }

    public Slus01115HapticSample Snapshot() =>
        new(IsEnabled, LastSmallMotor, LastLargeMotor, PulseCount, HasGuestRamMutation);
}
