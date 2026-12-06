using System;
using System.IO;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SanctuaryTimers;

internal static class NativeWindow
{
    internal const int HotkeyMessage = 0x0312;
    internal const int PanelHotkey = 1;
    internal const int SettingsHotkey = 2;
    private const int ExtendedStyle = -20;
    private const long Transparent = 0x20;
    private const long NoActivate = 0x08000000;
    private const uint SystemForeground = 0x0003;
    private const uint ObjectDestroy = 0x8001;
    private const uint ObjectShow = 0x8002;
    private const uint ObjectHide = 0x8003;
    private const uint ObjectLocationChange = 0x800B;

    internal static void ClickThrough(nint hwnd, bool enabled)
    {
        var style = GetWindowLongPtr(hwnd, ExtendedStyle).ToInt64();
        var flags = Transparent | NoActivate;
        SetWindowLongPtr(hwnd, ExtendedStyle, new nint(enabled ? style | flags : style & ~flags));
    }

    internal static string? RegisterShortcut(nint hwnd, int id, uint functionKey)
    {
        var key = $"F{functionKey - 0x6F}";
        if (RegisterHotKey(hwnd, id, 0x4006, functionKey))
            return $"Ctrl+Shift+{key}";
        return RegisterHotKey(hwnd, id, 0x4003, functionKey) ? $"Ctrl+Alt+{key}" : null;
    }

    internal static void UnregisterShortcut(nint hwnd, int id) => UnregisterHotKey(hwnd, id);

    internal static uint ProcessId(nint hwnd)
    {
        if (hwnd == 0)
            return 0;
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid;
    }

    internal static bool IsDiabloExecutable(uint pid)
    {
        if (pid == 0)
            return false;
        using var handle = OpenProcess(0x1000, false, pid);
        if (handle.IsInvalid)
            return false;
        var path = new StringBuilder(1024);
        var length = (uint)path.Capacity;
        return QueryFullProcessImageName(handle, 0, path, ref length) &&
            string.Equals(Path.GetFileName(path.ToString()), "Diablo IV.exe", StringComparison.OrdinalIgnoreCase);
    }

    internal static nint FindGameWindow()
    {
        nint window = 0;
        foreach (var process in Process.GetProcessesByName("Diablo IV"))
        {
            using (process)
            {
                if (window != 0) continue;
                try
                {
                    var candidate = process.MainWindowHandle;
                    if (candidate != 0 && IsDiabloExecutable(ProcessId(candidate)))
                        window = candidate;
                }
                catch (InvalidOperationException) { } // The game exited during discovery.
                catch (Win32Exception) { }
            }
        }
        return window;
    }

    internal static void FocusGame(nint window)
    {
        if (IsIconic(window))
            ShowWindowAsync(window, 9); // SW_RESTORE
        SetForegroundWindow(window);
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(nint window, int command);

    internal static bool IsActiveWindow(nint hwnd, uint pid) =>
        hwnd != 0 && ProcessId(hwnd) == pid && IsWindowVisible(hwnd) && !IsIconic(hwnd);

    internal static bool OwnsWindow(nint owner, nint window) =>
        owner == window || GetAncestor(window, 3) == owner;

    internal delegate void WindowEventCallback(nint hook, uint eventType, nint window,
        int objectId, int childId, uint threadId, uint eventTime);

    internal static nint WatchForeground(WindowEventCallback callback) =>
        SetWinEventHook(SystemForeground, SystemForeground, 0, callback, 0, 0, 0);

    internal static nint WatchGameWindow(uint pid, WindowEventCallback callback) =>
        SetWinEventHook(ObjectDestroy, ObjectLocationChange, 0, callback, pid, 0, 0);

    internal static bool IsWindowChange(uint eventType, int objectId, int childId) =>
        objectId == 0 && childId == 0 && eventType is ObjectDestroy or ObjectShow or ObjectHide or ObjectLocationChange;

    internal static void Unwatch(nint hook) => UnhookWinEvent(hook);

    internal static OverlayRect ClientBounds(nint hwnd)
    {
        if (GetClientRect(hwnd, out var client))
        {
            var point = new Point();
            if (ClientToScreen(hwnd, ref point))
                return new OverlayRect(point.X, point.Y, point.X + client.Right, point.Y + client.Bottom);
        }
        GetWindowRect(hwnd, out var rect);
        return rect;
    }

    internal static void Place(nint hwnd, int x, int y) =>
        SetWindowPos(hwnd, 0, x, y, 0, 0, 0x0015);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")]
    internal static extern bool GetWindowRect(nint hwnd, out OverlayRect rect);
    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint hwnd, out OverlayRect rect);
    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint hwnd, ref Point point);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint eventMin, uint eventMax, nint module,
        WindowEventCallback callback, uint processId, uint threadId, uint flags);
    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(nint hook);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inheritHandle, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW",
        ExactSpelling = true, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder path, ref uint length);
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
