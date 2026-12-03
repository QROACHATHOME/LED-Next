using System.Reflection;
using System.Runtime.InteropServices;
using LedNext.Core;

namespace LedNext.Hardware.Ultimarc;

/// <summary>
/// P/Invoke into Ultimarc's PacDrive SDK (PacDrive64.dll / PacDrive32.dll).
///
/// UNVERIFIED: these signatures follow the PacDrive SDK as documented by Ultimarc but have not yet
/// been run against real boards. See TASKS/00_ACTIVE_PRIORITIES.md, "Verify on the arcade machine".
/// "id" is the SDK's device index (0..PacInitialize()-1), not the PacLED64 board ID.
/// </summary>
internal static class PacDriveNative
{
    private const string Lib = "PacDrive"; // resolved to PacDrive64.dll / PacDrive32.dll below

    private static readonly object Gate = new();
    private static bool _resolverInstalled;
    private static string? _configuredPath;

    public static string DefaultFileName => Environment.Is64BitProcess ? "PacDrive64.dll" : "PacDrive32.dll";

    /// <summary>Points the loader at a specific DLL (or null for the exe folder). Call before the first native call.</summary>
    public static void Configure(string? dllPath)
    {
        lock (Gate)
        {
            _configuredPath = string.IsNullOrWhiteSpace(dllPath) ? null : dllPath;
            if (_resolverInstalled) return;
            NativeLibrary.SetDllImportResolver(typeof(PacDriveNative).Assembly, Resolve);
            _resolverInstalled = true;
        }
    }

    /// <summary>Where the loader will look, for error messages.</summary>
    public static string ExpectedPath =>
        _configuredPath ?? Path.Combine(AppContext.BaseDirectory, DefaultFileName);

    private static IntPtr _handle;

    // Called once per imported function, so the loaded handle is cached (and logged once).
    private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name != Lib) return IntPtr.Zero;
        lock (Gate)
        {
            if (_handle != IntPtr.Zero) return _handle;
            var path = ExpectedPath;
            if (NativeLibrary.TryLoad(path, out _handle))
            {
                AppLog.Info($"Loaded {path}");
                return _handle;
            }
            // Fall back to the normal search order (PATH etc.).
            if (NativeLibrary.TryLoad(DefaultFileName, assembly, searchPath, out _handle))
            {
                AppLog.Info($"Loaded {DefaultFileName} from the system search path");
                return _handle;
            }
        }
        throw new DllNotFoundException(
            $"{DefaultFileName} not found. Download Ultimarc's PacDrive SDK and copy {DefaultFileName} to {AppContext.BaseDirectory}, " +
            "or set hardware.pacDriveDllPath in config/cabinet.json.");
    }

    /// <summary>Enumerates devices. Returns the number of Ultimarc devices found.</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    public static extern int PacInitialize();

    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    public static extern void PacShutdown();

    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    public static extern int PacGetDeviceType(int id);

    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    public static extern int PacGetVendorId(int id);

    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    public static extern int PacGetProductId(int id);

    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    public static extern int PacGetVersionNumber(int id);

    /// <summary>Sets one LED. Port is 0-based (0..63 on a PacLED64, 0..95 on an Ultimate I/O).</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Pac64SetLEDIntensity(int id, int port, byte intensity);

    /// <summary>Sets every LED in one call (64 bytes PacLED64, 96 Ultimate I/O). Not present in every SDK build — callers fall back to per-port writes.</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Pac64SetLEDIntensities(int id, byte[] data);

    /// <summary>Hardware fade time between intensity changes. 0 = instant.</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Pac64SetLEDFadeTime(int id, byte fadeTime);

    /// <summary>
    /// The board's own flashing, for every LED at once: 0 = no flashing (steady), 1–3 = flash, slow to fast.
    /// Exported by the cabinet's PacDrive64.dll (checked in its export table); LED-Next only ever sets 0.
    /// </summary>
    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Pac64SetLEDFlashSpeeds(int id, byte flashSpeed);

    /// <summary>PacDrive (and U-HID): all 16 outputs on or off at once, bit 0 = output 1.</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PacSetLEDStates(int id, ushort data);

    /// <summary>
    /// ServoStik: turns the restrictor of every ServoStik attached to 4-way / 8-way. No device index. Exported by the
    /// cabinet's PacDrive64.dll (checked in its export table); NOT TESTED on a real ServoStik (the cabinet has none).
    /// </summary>
    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PacSetServoStik4Way();

    [DllImport(Lib, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PacSetServoStik8Way();
}
