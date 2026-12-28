using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class MonitorPicker(MonitorInfo[] screens, bool move)
{
    private static MonitorPicker? active;
    private readonly MonitorLayout layout = new(screens);
    private readonly List<Window> overlays = [];
    private readonly TaskCompletionSource<string?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly DispatcherTimer idle = new() { Interval = TimeSpan.FromSeconds(45) };
    private System.Drawing.Point lastPointer = System.Windows.Forms.Cursor.Position;
    private bool waitingForRelease = Keyboard.IsKeyDown(Key.Enter);
    private int? pressed;
    private bool closed;

    public static Task<string?> ShowAsync(MonitorInfo[] monitors, bool move)
    {
        var dispatcher = Application.Current.Dispatcher;
        return dispatcher.InvokeAsync(() =>
        {
            active?.Finish(null);
            active = new MonitorPicker(monitors, move);
            return active.Open();
        }).Task.Unwrap();
    }

    internal Task<string?> Open()
    {
        try
        {
            idle.Tick += (_, _) => Finish(null);
            for (int i = 0; i < screens.Length; i++)
                ShowOverlay(i);
            var current = overlays[layout.Selected];
            current.Activate();
            current.Focus();
            idle.Start();
            return completion.Task;
        }
        catch
        {
            Finish(null);
            throw;
        }
    }

    private void ShowOverlay(int index)
    {
        var monitor = screens[index];
        var view = new MonitorMap(layout, index, move);
        var window = new Window
        {
            Title = $"Monitor Manager · {monitor.Number}", Style = null,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true, Background = Brushes.Transparent,
            Topmost = true, ShowActivated = false, ShowInTaskbar = false,
            Width = 1, Height = 1, Content = view, Cursor = Cursors.Hand
        };
        overlays.Add(window);
        window.PreviewKeyUp += (_, e) =>
        {
            if (e.Key == Key.Enter) waitingForRelease = false;
        };
        window.PreviewKeyDown += (_, e) =>
        {
            e.Handled = true;
            KeyPress(e.Key, e.IsRepeat, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        };
        window.MouseMove += (_, e) =>
        {
            // Opening a window and repainting a tile can generate synthetic mouse moves.
            var pointer = System.Windows.Forms.Cursor.Position;
            if (pointer == lastPointer) return;
            lastPointer = pointer;
            Hover(view.Target(e.GetPosition(view)));
        };
        window.MouseDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ChangedButton == MouseButton.Right) Finish(null);
            else if (e.ChangedButton == MouseButton.Left)
            {
                pressed = view.Target(e.GetPosition(view));
                Hover(pressed.Value);
            }
        };
        window.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            var target = view.Target(e.GetPosition(view));
            if (pressed == target) Finish(screens[target].Device);
            pressed = null;
        };
        window.Deactivated += (_, _) =>
        {
            // A click on another overlay transfers focus within this picker.
            window.Dispatcher.InvokeAsync(() =>
            {
                if (!closed && !overlays.Any(w => w.IsActive)) Finish(null);
            }, DispatcherPriority.Background);
        };
        window.Closed += (_, _) =>
        {
            if (!closed)
            {
                overlays.Remove(window);
                Finish(null);
            }
        };
        var handle = new WindowInteropHelper(window).EnsureHandle();
        HwndSource.FromHwnd(handle)!.AddHook(OnMessage);
        window.Show();
        // Win32 takes device pixels, WPF's Left/Top take DIPs. Position each HWND
        // separately so negative coordinates and mixed scale factors work together.
        if (!SetWindowPos(handle, -1, monitor.Workspace.X, monitor.Workspace.Y,
            monitor.Width, monitor.Height, 0x0010 /* SWP_NOACTIVATE */))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private nint OnMessage(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == 0x007E) // WM_DISPLAYCHANGE
            idle.Dispatcher.InvokeAsync(() => Finish(null));
        return 0;
    }

    private void ResetIdle()
    {
        idle.Stop();
        idle.Start();
    }

    internal void Hover(int target)
    {
        if (closed) return;
        ResetIdle();
        if (layout.Select(target)) Refresh();
    }

    internal void KeyPress(Key key, bool repeat, bool reverse)
    {
        if (closed) return;
        ResetIdle();
        if (key == Key.Escape) Finish(null);
        else if (key == Key.Enter)
        {
            if (!repeat && !waitingForRelease) Finish(screens[layout.Selected].Device);
        }
        else if (layout.Navigate(key, reverse)) Refresh();
    }

    private void Refresh()
    {
        foreach (var window in overlays)
            ((MonitorMap)window.Content).InvalidateVisual();
    }

    private void Finish(string? device)
    {
        if (closed) return;
        closed = true;
        idle.Stop();
        if (active == this) active = null;
        foreach (var window in overlays)
            window.Close();
        overlays.Clear();
        completion.TrySetResult(device);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
}
