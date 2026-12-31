using System.Runtime.InteropServices;
using System.Diagnostics;
namespace Afterglow;

public interface IDisplayHost { void Place(int x, int y, int width, int height); }
public static class Native
{
    [DllImport("user32")] public static extern int GetWindowLong(nint h, int i);
    [DllImport("user32")] public static extern int SetWindowLong(nint h, int i, int v);
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint z, int x, int y, int w, int height, uint flags);
    [DllImport("user32")] public static extern bool RegisterHotKey(nint h, int id, uint mod, uint key);
    [DllImport("user32")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern nint WindowFromPoint(System.Drawing.Point pt);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(nint h, out int id);
    [DllImport("user32")] public static extern bool GetWindowRect(nint h, out System.Drawing.Rectangle bounds);
    [DllImport("user32")] public static extern nint MonitorFromPoint(System.Drawing.Point pt, int flags);
    [DllImport("user32")] public static extern nint RegisterPowerSettingNotification(nint h, ref Guid g, int flags);
    [DllImport("user32")] public static extern bool UnregisterPowerSettingNotification(nint h);
    [DllImport("shcore")] public static extern int GetDpiForMonitor(nint h, int type, out uint x, out uint y);
    [DllImport("kernel32", SetLastError = true)] public static extern uint SetThreadExecutionState(uint flags);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(nint h, int attr, ref int value, int size);
    public static string? Fullscreen(System.Drawing.Rectangle screen)
    {
        var h = GetForegroundWindow(); GetWindowThreadProcessId(h, out int id);
        if (id <= 0 || id == Environment.ProcessId || !GetWindowRect(h, out var b) || b.Left > screen.Left || b.Top > screen.Top || b.Width < screen.Right || b.Height < screen.Bottom) return null;
        try { using var p = Process.GetProcessById(id); return p.ProcessName == "explorer" ? null : p.ProcessName; } catch { return null; }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint Size, Tick; }
    [DllImport("user32")] static extern bool GetLastInputInfo(ref LastInput input);
    public static uint IdleMilliseconds()
    {
        var data = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref data) ? unchecked((uint)Environment.TickCount - data.Tick) : 0;
    }
    public const int Passive = 0x080800A0;
    public static bool SetPassive(nint h)
    {
        SetWindowLong(h, -20, GetWindowLong(h, -20) | Passive);
        return (GetWindowLong(h, -20) & Passive) == Passive;
    }
}
