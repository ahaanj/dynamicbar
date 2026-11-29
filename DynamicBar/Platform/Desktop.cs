using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DynamicBar.Platform;

internal record Display(string Device, int X, int Y, int Width, int Height, double Scale, bool Primary)
{
    public string Label => $"{Device.Split('\\').Last()}  ·  {Width} × {Height}" + (Primary ? "  ·  Primary" : "");
}

internal sealed class Desktop : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    private delegate void WinEvent(nint hook, uint evt, nint window, int obj, int child, uint thread, uint time);
    [DllImport("user32")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("user32")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] private static extern nint GetForegroundWindow();
    [DllImport("user32")] internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint hwnd, StringBuilder name, int size);
    [DllImport("user32")] private static extern nint SetWinEventHook(uint min, uint max, nint module, WinEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32")] internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32")] internal static extern bool UnregisterHotKey(nint hwnd, int id);
    private readonly WinEvent callback;
    private readonly nint foregroundHook;
    private nint boundsHook;
    private nint tracked;
    public event Action? Changed;

    public Desktop()
    {
        callback = OnEvent;
        foregroundHook = SetWinEventHook(3, 3, 0, callback, 0, 0, 0);
        TrackForeground();
    }
    private void TrackForeground()
    {
        var next = GetForegroundWindow();
        if (tracked == next) return;
        if (boundsHook != 0) UnhookWinEvent(boundsHook);
        boundsHook = 0;
        tracked = next;
        if (next == 0) return;
        var thread = GetWindowThreadProcessId(next, out var pid);
        if (thread != 0 && pid != Environment.ProcessId)
            boundsHook = SetWinEventHook(0x800B, 0x800B, 0, callback, pid, thread, 0);
    }
    private void OnEvent(nint hook, uint evt, nint window, int obj, int child, uint thread, uint time)
    {
        if (evt == 3) TrackForeground();
        else if (window != tracked || obj != 0 || child != 0) return;
        Changed?.Invoke();
    }
    public static Display[] Displays() => Screen.AllScreens.Select(s =>
    {
        var b = s.Bounds;
        var handle = MonitorFromPoint(new Point { X = b.Left + b.Width / 2, Y = b.Top + b.Height / 2 }, 2);
        var ok = GetDpiForMonitor(handle, 0, out var dpi, out _) == 0;
        return new Display(s.DeviceName, b.Left, b.Top, b.Width, b.Height, ok ? dpi / 96d : 1, s.Primary);
    }).ToArray();
    public static void Place(nint hwnd, Display display, double width)
    {
        var x = display.X + (display.Width - (int)Math.Round(width * display.Scale)) / 2;
        var y = display.Y + (int)Math.Round(7 * display.Scale);
        SetWindowPos(hwnd, 0, x, y, 0, 0, 0x0015); // no resize, z-order change or activation
    }
    public static bool Covered(nint self, Display display)
    {
        var fg = GetForegroundWindow();
        if (fg == 0 || fg == self || !GetWindowRect(fg, out var r)) return false;
        var name = new StringBuilder(100);
        GetClassName(fg, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;
        // A maximized window can extend beyond a monitor when the taskbar auto-hides.
        // Fullscreen clients cover the monitor and omit the standard caption.
        var style = GetWindowLong(fg, -16);
        if ((style & 0x00C00000) == 0x00C00000 && IsZoomed(fg)) return false;
        return r.Left <= display.X + 1 && r.Top <= display.Y + 1 &&
            r.Right >= display.X + display.Width - 1 && r.Bottom >= display.Y + display.Height - 1;
    }
    [DllImport("user32", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(nint hwnd, int index);
    [DllImport("user32")] private static extern bool IsZoomed(nint hwnd);
    public void Dispose()
    {
        if (boundsHook != 0) UnhookWinEvent(boundsHook);
        if (foregroundHook != 0) UnhookWinEvent(foregroundHook);
    }
}
