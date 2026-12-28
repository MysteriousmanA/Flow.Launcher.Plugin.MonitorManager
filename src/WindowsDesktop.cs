using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class WindowsDesktop : IDesktop, IDisposable
{
    private const int GwlStyle = -16, GwlExStyle = -20;
    internal const int MinimizeBox = 0x20000, Caption = 0xc00000, Child = 0x40000000;
    internal const int ToolWindow = 0x80, Topmost = 0x8, NoActivate = 0x08000000;
    private const int DwmCloaked = 14, GwOwner = 4;
    private const int ShowMinNoActive = 7, ShowNoActivate = 4;

    // Foreground events are delivered on the installing thread. Use Flow's UI
    // dispatcher so the hook has a message pump even when Init runs on a worker.
    private readonly object focusLock = new();
    private WindowId? active;
    private WinEventProc? callback;
    private nint hook;
    private bool disposed;

    public WindowId? ActiveWindow
    {
        get { lock (focusLock) return active; }
    }

    public void TrackForeground()
    {
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (disposed || hook != 0) return;
            const uint foreground = 3, skipOwnProcess = 2;
            callback = (_, _, hwnd, _, _, _, _) => Remember(hwnd);
            hook = SetWinEventHook(foreground, foreground, 0, callback, 0, 0, skipOwnProcess);
            if (hook != 0) Remember(GetForegroundWindow());
        });
    }

    private void Remember(nint hwnd)
    {
        var id = Identify(hwnd);
        if (id.Process == Environment.ProcessId) return;
        lock (focusLock) active = id.Thread == 0 ? null : id;
    }

    public void Dispose()
    {
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            disposed = true;
            if (hook != 0 && UnhookWinEvent(hook)) hook = 0;
        });
    }

    private delegate void WinEventProc(nint hook, uint type, nint hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint min, uint max, nint module,
        WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    public MonitorInfo[] Monitors()
    {
        string cursor = Screen.FromPoint(Cursor.Position).DeviceName;
        var screens = Screen.AllScreens;
        var used = screens.Select(s => DeviceNumber(s.DeviceName)).ToHashSet();
        int next = 1;
        var monitors = new List<MonitorInfo>();
        foreach (var screen in screens)
        {
            int number = DeviceNumber(screen.DeviceName);
            if (number == 0)
            {
                while (!used.Add(next)) next++;
                number = next++;
            }
            monitors.Add(new(screen.DeviceName, number, screen.Bounds.Width, screen.Bounds.Height,
                screen.Primary, screen.DeviceName == cursor)
            {
                // Non-tool WINDOWPLACEMENT coordinates use the workspace origin.
                Workspace = new Rectangle(screen.Bounds.Location, screen.WorkingArea.Size)
            });
        }
        return monitors.OrderBy(m => m.Number).ToArray();
    }

    internal static int DeviceNumber(string name)
    {
        int i = name.Length;
        while (i > 0 && char.IsAsciiDigit(name[i - 1])) i--;
        return int.TryParse(name.AsSpan(i), out var number) ? number : 0;
    }

    public IEnumerable<WindowInfo> Candidates(string device)
    {
        var handles = new List<nint>();
        EnumWindows((hwnd, _) => { handles.Add(hwnd); return true; }, 0);
        foreach (var handle in handles)
        {
            if (Inspect(handle, device) is { } window)
                yield return window;
        }
    }

    // Include minimized and full-screen apps so they can be protected before a move.
    internal static List<(string Exe, string Title)> OpenWindows()
    {
        var result = new List<(string, string)>();
        var handles = new List<nint>();
        EnumWindows((hwnd, _) => { handles.Add(hwnd); return true; }, 0);
        var names = new Dictionary<uint, string?>();
        var title = new StringBuilder(512);
        foreach (var hwnd in handles)
        {
            var id = Identify(hwnd);
            if (id.Thread == 0 || id.Process == Environment.ProcessId || !IsWindowVisible(hwnd)
                || hwnd == GetShellWindow() || GetWindow(hwnd, GwOwner) != 0
                || (GetWindowLongW(hwnd, GwlExStyle) & (ToolWindow | NoActivate)) != 0
                || DwmGetWindowAttribute(hwnd, DwmCloaked, out int cloaked, sizeof(int)) != 0 || cloaked != 0
                || GetWindowTextW(hwnd, title, title.Capacity) == 0) continue;
            if (!names.TryGetValue(id.Process, out var name))
                names[id.Process] = name = MoveProtection.Executable(id.Process);
            if (!string.IsNullOrWhiteSpace(name) && Identify(hwnd) == id)
                result.Add((name, title.ToString()));
        }
        return result;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextW(nint hwnd, StringBuilder title, int length);

    private static WindowId Identify(nint hwnd)
    {
        var thread = GetWindowThreadProcessId(hwnd, out var pid);
        return new(hwnd, pid, thread);
    }

    internal static bool EligibleStyle(int style, int extended, bool coversScreen) =>
        (style & (Child | MinimizeBox)) == MinimizeBox &&
        (extended & (Topmost | ToolWindow | NoActivate)) == 0 &&
        (!coversScreen || (style & Caption) == Caption);

    private static WindowInfo? Inspect(nint hwnd, string device)
    {
        var id = Identify(hwnd);
        if (id.Thread == 0 || id.Process == Environment.ProcessId || !IsWindowVisible(hwnd)
            || !IsWindowEnabled(hwnd) || IsIconic(hwnd) || GetWindow(hwnd, GwOwner) != 0
            || hwnd == GetShellWindow() || IsHungAppWindow(hwnd))
            return null;

        // FromHandle uses MonitorFromWindow, so the largest overlap wins.
        var screen = Screen.FromHandle(hwnd);
        if (screen.DeviceName != device || !GetWindowRect(hwnd, out var r))
            return null;
        var b = screen.Bounds;
        bool coversScreen = r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        if (!EligibleStyle(GetWindowLongW(hwnd, GwlStyle), GetWindowLongW(hwnd, GwlExStyle), coversScreen))
            return null;

        if (DwmGetWindowAttribute(hwnd, DwmCloaked, out int cloaked, sizeof(int)) != 0 || cloaked != 0)
            return null;
        var name = new StringBuilder(128);
        if (GetClassNameW(hwnd, name, name.Capacity) == 0 ||
            name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
            return null;

        var placement = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (!GetWindowPlacement(hwnd, ref placement)) return null;
        var normal = placement.Normal;
        return new(id, device, IsZoomed(hwnd),
            Rectangle.FromLTRB(normal.Left, normal.Top, normal.Right, normal.Bottom),
            Offscreen: MonitorFromWindow(hwnd, 0) == 0);
    }

    public bool Minimize(WindowInfo window) =>
        Inspect(window.Id.Handle, window.Device) == window &&
        ShowWindowAsync(window.Id.Handle, ShowMinNoActive);

    public bool IsMinimized(WindowId id) =>
        Identify(id.Handle) == id && IsIconic(id.Handle);

    // SW_SHOWNOACTIVATE uses the previous size and position, including a
    // maximized placement. SW_SHOWMAXIMIZED would also activate the window.
    public bool Restore(WindowInfo window) =>
        IsMinimized(window.Id) && IsWindowVisible(window.Id.Handle) &&
        ShowWindowAsync(window.Id.Handle, ShowNoActivate);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length, Flags, ShowCommand;
        public Point MinPosition, MaxPosition;
        public Rect Normal;
    }

    public bool Exists(WindowId id) => Identify(id.Handle) == id;

    private volatile MoveProtection protection = new(MoveProtection.Default);

    public void SetProtectedProcesses(string? names) => protection = new MoveProtection(names);
    public bool IsMoveProtected(uint process) => protection.Blocks(process);

    public bool Place(WindowInfo current, WindowInfo destination)
    {
        var hwnd = current.Id.Handle;
        if (current.Id != destination.Id || IsMoveProtected(current.Id.Process) ||
            Inspect(hwnd, current.Device) != current ||
            !Screen.AllScreens.Any(s => s.DeviceName == destination.Device))
            return false;

        var r = destination.Normal;
        var placement = new Placement
        {
            Length = Marshal.SizeOf<Placement>(),
            Flags = 4, // WPF_ASYNCWINDOWPLACEMENT
            ShowCommand = ShowNoActivate,
            MinPosition = new Point(-1, -1),
            MaxPosition = new Point(-1, -1),
            Normal = new Rect { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom }
        };
        // Moving an already maximized window in one call only changes its restore
        // rectangle. Queue the normal placement first, then maximize on the new screen.
        if (!SetWindowPlacement(hwnd, ref placement)) return false;
        if (current.Maximized)
        {
            // The first restore can retain the old maximized dimensions on a DPI
            // change. Reapply the requested rectangle once the window has restored.
            WaitUntil(() => !IsZoomed(hwnd) && Screen.FromHandle(hwnd).DeviceName == destination.Device);
            if (Exists(current.Id) && !IsIconic(hwnd))
                SetWindowPlacement(hwnd, ref placement);
        }
        if (destination.Maximized)
        {
            WaitUntil(() => Inspect(hwnd, destination.Device)?.Normal == destination.Normal);
            if (Exists(current.Id) && !IsIconic(hwnd))
            {
                placement.ShowCommand = 3; // SW_SHOWMAXIMIZED
                SetWindowPlacement(hwnd, ref placement);
            }
        }
        return true;
    }

    private static void WaitUntil(Func<bool> ready)
    {
        for (int i = 0; i < 20; i++)
        {
            Thread.Sleep(12);
            if (ready()) break;
        }
    }

    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(nint hwnd, ref Placement placement);
    [DllImport("user32.dll")] private static extern bool SetWindowPlacement(nint hwnd, ref Placement placement);
    private delegate bool EnumProc(nint hwnd, nint data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, nint data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, int cmd);
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint hwnd, StringBuilder name, int length);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint hwnd, int command);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);
}
