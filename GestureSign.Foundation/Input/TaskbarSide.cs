using System.Runtime.InteropServices;

namespace GestureSign.Foundation.Input;

/// <summary>
/// The side of the main screen the Windows taskbar sits on. Swiping in from there
/// belongs to the taskbar, so no inward edge swipe is offered for it.
/// </summary>
public static class TaskbarSide
{
    public const string Left = "Left", Top = "Top", Right = "Right", Bottom = "Bottom";

    /// <summary>Null while no taskbar exists.</summary>
    public static string? Current()
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !GetWindowRect(taskbar, out var bounds))
            return null;
        var screen = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(MonitorFromWindow(taskbar, 2), ref screen)
            ? FromBounds(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom,
                screen.Monitor.Left, screen.Monitor.Top, screen.Monitor.Right, screen.Monitor.Bottom)
            : null;
    }

    /// <summary>Also right for a hidden taskbar, which is parked just outside the screen.</summary>
    public static string? FromBounds(int left, int top, int right, int bottom,
        int screenLeft, int screenTop, int screenRight, int screenBottom)
    {
        if (right <= left || bottom <= top)
            return null;
        if (right - left >= bottom - top)
            return top + bottom < screenTop + screenBottom ? Top : Bottom;
        return left + right < screenLeft + screenRight ? Left : Right;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Bounds Monitor, WorkArea; public uint Flags; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? title);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out Bounds bounds);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
