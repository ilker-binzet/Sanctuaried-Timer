using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SanctuaryTimers;

internal static class NativeWindow
{
    internal const int HotkeyMessage = 0x0312;
    private const int ExtendedStyle = -20;
    private const long Transparent = 0x20;
    private const long NoActivate = 0x08000000;

    internal static void ClickThrough(nint hwnd, bool enabled)
    {
        var style = GetWindowLongPtr(hwnd, ExtendedStyle).ToInt64();
        var flags = Transparent | NoActivate;
        SetWindowLongPtr(hwnd, ExtendedStyle, new nint(enabled ? style | flags : style & ~flags));
    }

    internal static bool RegisterEdit(nint hwnd) => RegisterHotKey(hwnd, 1, 0x4006, 0x77);
    internal static void UnregisterEdit(nint hwnd) => UnregisterHotKey(hwnd, 1);

    internal static bool IsDiabloWindow(nint hwnd)
    {
        if (hwnd == 0)
            return false;
        GetWindowThreadProcessId(hwnd, out var pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return string.Equals(process.ProcessName, "Diablo IV", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    internal static Rect ClientBounds(nint hwnd)
    {
        if (GetClientRect(hwnd, out var client))
        {
            var point = new Point();
            if (ClientToScreen(hwnd, ref point))
                return new Rect(point.X, point.Y, point.X + client.Right, point.Y + client.Bottom);
        }
        GetWindowRect(hwnd, out var rect);
        return rect;
    }

    internal static void Place(nint hwnd, int x, int y) =>
        SetWindowPos(hwnd, 0, x, y, 0, 0, 0x0015);

    [StructLayout(LayoutKind.Sequential)]
    internal record struct Rect(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")]
    internal static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint hwnd, ref Point point);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint hwnd, int id);
}
