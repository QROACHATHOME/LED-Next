using LedNext.Core.Joysticks;

namespace LedNext.Hardware.Ultimarc;

/// <summary>
/// Ultimarc ServoStik(s), through the PacDrive SDK. The SDK's calls take no device index and switch every ServoStik
/// attached, so one of these stands for all of them. Called only under the engine's output lock.
/// NOT TESTED on a real ServoStik.
/// </summary>
internal sealed class ServoStik(int count) : IJoystickRestrictor
{
    public string Name => count == 1 ? "ServoStik" : $"{count} ServoStiks";

    public bool SetWays(int ways) => ways == 4 ? PacDriveNative.PacSetServoStik4Way() : PacDriveNative.PacSetServoStik8Way();
}
