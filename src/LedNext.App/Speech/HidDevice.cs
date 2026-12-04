using System.Buffers.Binary;
using System.Runtime.InteropServices;
using LedNext.Core;
using LedNext.Core.Shows;

namespace LedNext.App.Speech;

/// <summary>
/// Reads a joystick's or gamepad's raw input reports through its HID description (hid.dll's HidP_* parser): the
/// buttons held and each axis / hat value. <see cref="JoystickActivity"/> then decides whether that was someone using
/// the controls. One per device, UI thread only, never throws: <see cref="Open"/> returns null when the description
/// can't be read, and the caller falls back to comparing raw reports.
/// </summary>
internal sealed class HidDevice : IDisposable
{
    private const uint RIDI_PREPARSEDDATA = 0x20000005;
    private const int HidP_Input = 0, HidpStatusSuccess = 0x00110000, CapsSize = 72;
    private const ushort GenericDesktop = 0x01, HatSwitch = 0x39;

    private sealed record Value(byte ReportId, ushort Page, ushort Collection, ushort Usage, int BitSize, long Min, long Max, bool Signed, bool IsHat);

    private IntPtr _preparsed;
    private readonly List<Value> _values;
    private readonly uint _maxButtons;
    private readonly bool _usesReportIds;
    private readonly Dictionary<byte, JoystickActivity> _activity = new();

    private HidDevice(IntPtr preparsed, List<Value> values, uint maxButtons, bool usesReportIds)
    {
        _preparsed = preparsed;
        _values = values;
        _maxButtons = maxButtons;
        _usesReportIds = usesReportIds;
    }

    public static HidDevice? Open(IntPtr device)
    {
        IntPtr preparsed = IntPtr.Zero;
        try
        {
            uint size = 0;
            GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, IntPtr.Zero, ref size);
            if (size == 0 || size > 1 << 20) return null;
            preparsed = Marshal.AllocHGlobal((int)size);
            if (GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, preparsed, ref size) == unchecked((uint)-1)) return Fail();

            var caps = new byte[64];
            if (HidP_GetCaps(preparsed, caps) != HidpStatusSuccess) return Fail();
            ushort buttonCaps = BinaryPrimitives.ReadUInt16LittleEndian(caps.AsSpan(46));
            ushort valueCaps = BinaryPrimitives.ReadUInt16LittleEndian(caps.AsSpan(48));

            bool usesIds = false;
            if (buttonCaps > 0)
            {
                var b = new byte[buttonCaps * CapsSize];
                ushort n = buttonCaps;
                if (HidP_GetButtonCaps(HidP_Input, b, ref n, preparsed) == HidpStatusSuccess)
                    for (int i = 0; i < n; i++) usesIds |= b[i * CapsSize + 2] != 0;
            }

            var values = new List<Value>();
            if (valueCaps > 0)
            {
                var v = new byte[valueCaps * CapsSize];
                ushort n = valueCaps;
                if (HidP_GetValueCaps(HidP_Input, v, ref n, preparsed) == HidpStatusSuccess)
                    for (int i = 0; i < n; i++) AddValues(v.AsSpan(i * CapsSize, CapsSize), values, ref usesIds);
            }
            uint maxButtons = HidP_MaxUsageListLength(HidP_Input, 0, preparsed);
            var result = new HidDevice(preparsed, values, maxButtons, usesIds);
            preparsed = IntPtr.Zero;
            return result;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Raw input: could not read a joystick's HID description ({ex.Message}); any change of its reports counts as input.");
            return Fail();
        }

        HidDevice? Fail()
        {
            if (preparsed != IntPtr.Zero) Marshal.FreeHGlobal(preparsed);
            preparsed = IntPtr.Zero;
            return null;
        }
    }

    /// <summary>HIDP_VALUE_CAPS (72 bytes): one entry, or a usage range, of values.</summary>
    private static void AddValues(ReadOnlySpan<byte> c, List<Value> values, ref bool usesIds)
    {
        ushort page = BinaryPrimitives.ReadUInt16LittleEndian(c);
        byte reportId = c[2];
        ushort collection = BinaryPrimitives.ReadUInt16LittleEndian(c[6..]);
        bool isRange = c[12] != 0;
        int bitSize = BinaryPrimitives.ReadUInt16LittleEndian(c[18..]);
        int reportCount = BinaryPrimitives.ReadUInt16LittleEndian(c[20..]);
        long min = BinaryPrimitives.ReadInt32LittleEndian(c[40..]);
        long max = BinaryPrimitives.ReadInt32LittleEndian(c[44..]);
        ushort first = BinaryPrimitives.ReadUInt16LittleEndian(c[56..]);
        ushort last = isRange ? BinaryPrimitives.ReadUInt16LittleEndian(c[58..]) : first;
        usesIds |= reportId != 0;
        if (bitSize is <= 0 or > 32 || (!isRange && reportCount > 1)) return; // value arrays: not joystick axes
        bool signed = min < 0;
        if (max <= min) { min = 0; max = (1L << bitSize) - 1; signed = false; } // a bad description
        for (int u = first; u <= last && u - first < 64; u++)
            values.Add(new Value(reportId, page, collection, (ushort)u, bitSize, min, max, signed, page == GenericDesktop && u == HatSwitch));
    }

    /// <summary>What was used in this report ("button", "hat", "axis"), or null.</summary>
    public string? Used(ReadOnlySpan<byte> reportSpan)
    {
        if (_preparsed == IntPtr.Zero || reportSpan.Length == 0) return null;
        var report = reportSpan.ToArray();
        byte id = _usesReportIds ? report[0] : (byte)0;

        var buttons = new List<long>();
        if (_maxButtons > 0)
        {
            var list = new UsageAndPage[_maxButtons];
            uint n = _maxButtons;
            if (HidP_GetUsagesEx(HidP_Input, 0, list, ref n, _preparsed, report, (uint)report.Length) == HidpStatusSuccess)
                for (int i = 0; i < n; i++) buttons.Add(((long)list[i].UsagePage << 16) | list[i].Usage);
        }

        var values = new List<JoystickValue>();
        foreach (var v in _values)
        {
            if (_usesReportIds && v.ReportId != id) continue;
            if (HidP_GetUsageValue(HidP_Input, v.Page, v.Collection, v.Usage, out uint raw, _preparsed, report, (uint)report.Length) != HidpStatusSuccess)
                continue;
            long value = raw;
            if (v.Signed && v.BitSize < 32 && (raw & (1u << (v.BitSize - 1))) != 0) value = raw - (1L << v.BitSize);
            else if (v.Signed && v.BitSize == 32) value = unchecked((int)raw);
            long key = ((long)v.Page << 32) | ((long)v.Collection << 16) | v.Usage;
            values.Add(new JoystickValue(key, value, v.Min, v.Max, v.IsHat));
        }

        if (!_activity.TryGetValue(id, out var activity)) _activity[id] = activity = new JoystickActivity();
        return activity.Update(buttons, values);
    }

    public void Dispose()
    {
        if (_preparsed != IntPtr.Zero) Marshal.FreeHGlobal(_preparsed);
        _preparsed = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UsageAndPage { public ushort Usage; public ushort UsagePage; }

    [DllImport("user32.dll")]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr preparsed, [Out] byte[] caps);

    [DllImport("hid.dll")]
    private static extern int HidP_GetButtonCaps(int reportType, [Out] byte[] caps, ref ushort length, IntPtr preparsed);

    [DllImport("hid.dll")]
    private static extern int HidP_GetValueCaps(int reportType, [Out] byte[] caps, ref ushort length, IntPtr preparsed);

    [DllImport("hid.dll")]
    private static extern uint HidP_MaxUsageListLength(int reportType, ushort usagePage, IntPtr preparsed);

    [DllImport("hid.dll")]
    private static extern int HidP_GetUsagesEx(int reportType, ushort linkCollection, [Out] UsageAndPage[] list, ref uint length,
        IntPtr preparsed, byte[] report, uint reportLength);

    [DllImport("hid.dll")]
    private static extern int HidP_GetUsageValue(int reportType, ushort usagePage, ushort linkCollection, ushort usage, out uint value,
        IntPtr preparsed, byte[] report, uint reportLength);
}
