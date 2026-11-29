using System;
using System.Runtime.InteropServices;

namespace DynamicBar.Platform;

// Watch button-downs only while a dismissible panel is open. Always pass the
// event through so the application beneath the pointer receives the same click.
internal sealed class OutsideClick(nint owner, Action dismiss) : IDisposable
{
    private delegate nint MouseProc(int code, nint message, nint data);
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("user32")] private static extern nint SetWindowsHookEx(int type, MouseProc callback, nint module, uint thread);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32")] private static extern nint CallNextHookEx(nint hook, int code, nint msg, nint data);
    [DllImport("user32")] private static extern nint WindowFromPoint(Point pt);
    [DllImport("user32")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    private nint handle;
    private MouseProc? callback;
    public void Enable(bool enabled)
    {
        if (!enabled) { Dispose(); return; }
        if (handle != 0) return;
        callback = Check;
        handle = SetWindowsHookEx(14, callback, GetModuleHandle(null), 0);
    }
    private nint Check(int code, nint message, nint data)
    {
        if (code >= 0 && ((int)message is 0x0201 or 0x0204 or 0x0207 or 0x020B))
        {
            var target = WindowFromPoint(Marshal.PtrToStructure<Point>(data));
            GetWindowThreadProcessId(target, out var pid);
            // WPF combo boxes use a separate popup window in the same process.
            if (pid != Environment.ProcessId && GetAncestor(target, 3) != owner) dismiss();
        }
        return CallNextHookEx(handle, code, message, data);
    }
    public void Dispose()
    {
        if (handle != 0) { UnhookWindowsHookEx(handle); handle = 0; }
    }
}
