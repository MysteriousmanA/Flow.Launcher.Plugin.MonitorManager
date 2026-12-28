using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

public class MonitorLayoutTests
{
    private static MonitorInfo Screen(int n, int x, int y, int w, int h) =>
        new($"DEVICE{n}", n, w, h, n == 1, n == 1) { Workspace = new(x, y, w, h - 40) };

    private static MonitorLayout Layout() => new([
        Screen(1, 0, 0, 2000, 1000), Screen(2, -1000, 0, 1000, 1000),
        Screen(3, 0, -1000, 2000, 1000)]);

    [Test]
    public void ScaledDiagramUsesPhysicalBoundsAndNegativeOffsets()
    {
        var layout = Layout();
        var map = layout.Tiles(new Rect(10, 20, 300, 200));
        Assert.That(map[0], Is.EqualTo(new Rect(110, 120, 200, 100)));
        Assert.That(map[1], Is.EqualTo(new Rect(10, 120, 100, 100)));
        Assert.That(map[2], Is.EqualTo(new Rect(110, 20, 200, 100)));
        Assert.That(MonitorLayout.Hit(map, new Point(32, 145), 0), Is.EqualTo(1));
        Assert.That(MonitorLayout.Hit(map, new Point(165, 74), 1), Is.EqualTo(2));
        Assert.That(MonitorLayout.Hit(map, new Point(420, 800), 1), Is.EqualTo(1));
    }

    [Test]
    public void ArrowKeysUsePhysicalDirectionAndTabWraps()
    {
        var layout = Layout();
        Assert.That(layout.Navigate(Key.Left, false), Is.True);
        Assert.That(layout.Selected, Is.EqualTo(1));
        Assert.That(layout.Navigate(Key.Left, false), Is.False);
        layout.Navigate(Key.Right, false);
        Assert.That(layout.Selected, Is.Zero);
        layout.Navigate(Key.Up, false);
        Assert.That(layout.Selected, Is.EqualTo(2));
        layout.Navigate(Key.Tab, false);
        Assert.That(layout.Selected, Is.Zero);
        layout.Navigate(Key.Tab, true);
        Assert.That(layout.Selected, Is.EqualTo(2));
        layout.Navigate(Key.Down, false);
        Assert.That(layout.Selected, Is.Zero);
    }

    [Test]
    public void CursorAndEnumerationChangesAreSafeButRearrangementIsNot()
    {
        var screens = Layout().Screens;
        Assert.That(MonitorLayout.Unchanged(screens, screens.Reverse().Select(m => m with { AtCursor = false }).ToArray()), Is.True);
        Assert.That(MonitorLayout.Unchanged(screens, [screens[0], screens[1], Screen(3, 0, 1000, 2000, 1000)]), Is.False);
        Assert.That(MonitorLayout.Unchanged(screens, screens[1..]), Is.False);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint handle, out Bounds bounds);

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [Test, Explicit("Shows temporary monitor overlays without moving any user windows.")]
    [Apartment(ApartmentState.STA)]
    public void RealMonitorPicker()
    {
        var old = SetThreadDpiAwarenessContext(-4);
        try
        {
            var screens = new WindowsDesktop().Monitors();
            static Window[] Overlays() => PresentationSource.CurrentSources.OfType<HwndSource>()
                .Select(s => s.RootVisual).OfType<Window>().Where(w => w.Content is MonitorMap).ToArray();
            foreach (var moving in new[] { true, false })
            {
                var picker = new MonitorPicker(screens, moving);
                var answer = picker.Open();
                try
                {
                    Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    var windows = Overlays();
                    Assert.That(windows.Length, Is.EqualTo(screens.Length));
                    foreach (var w in windows)
                    {
                        Assert.That(GetWindowRect(new WindowInteropHelper(w).Handle, out var r), Is.True);
                        var index = Array.FindIndex(screens, m => m.Workspace.X == r.Left && m.Workspace.Y == r.Top);
                        Assert.That(index, Is.GreaterThanOrEqualTo(0));
                        Assert.That(r.Right - r.Left, Is.EqualTo(screens[index].Width));
                        Assert.That(r.Bottom - r.Top, Is.EqualTo(screens[index].Height));
                        var view = (MonitorMap)w.Content;
                        Assert.That(view.Target(new Point(8, 8)), Is.EqualTo(index));
                        TestContext.Progress.WriteLine($"{w.Title} {r.Left},{r.Top} {r.Right-r.Left}x{r.Bottom-r.Top}");
                    }
                    picker.Hover(0);
                    picker.KeyPress(Key.Enter, true, false);
                    Assert.That(answer.IsCompleted, Is.False);
                    picker.KeyPress(Key.Tab, false, false);
                    picker.KeyPress(moving ? Key.Enter : Key.Escape, false, false);
                    Assert.That(answer.IsCompleted, Is.True);
                    Assert.That(answer.Result, Is.EqualTo(moving ? screens[1 % screens.Length].Device : null));
                    Assert.That(Overlays(), Is.Empty);
                }
                finally { picker.KeyPress(Key.Escape, false, false); }
            }
        }
        finally { SetThreadDpiAwarenessContext(old); }
    }
}
