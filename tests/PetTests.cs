using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

[Apartment(ApartmentState.STA)]
public class PetTests
{
    private static PetWindow.TileButton[] Tiles(PetWindow pet) =>
        ((Canvas)pet.Content).Children.OfType<PetWindow.TileButton>().ToArray();

    [Test]
    public void EveryMenuDividesTheCircleByItsVisibleButtonCount()
    {
        var mock = new DesktopTests.MockDesktop();
        var pet = new PetWindow(new(), mock, _ => false, (_, _, _, _) => Task.FromResult(true),
            () => { }, () => { });
        void Check(int count, double start = 0)
        {
            var buttons = Tiles(pet);
            Assert.That(buttons.Length, Is.EqualTo(count));
            for (int i = 0; i < count; i++)
            {
                var button = buttons[i];
                double x = Canvas.GetLeft(button) + button.Width / 2 - pet.Width / 2;
                double y = Canvas.GetTop(button) + button.Height / 2 - pet.Height / 2;
                Assert.That(Math.Sqrt(x * x + y * y), Is.EqualTo(120).Within(0.001));
                var angle = Math.Atan2(x, -y) * 180 / Math.PI;
                Assert.That(Math.IEEERemainder(angle - start - i * 360.0 / count, 360),
                    Is.EqualTo(0).Within(0.001));
            }
        }
        try
        {
            pet.OpenSettings();
            Check(3);
            for (int n = 1; n <= 6; n++)
            {
                mock.Screens = Enumerable.Range(1, n).Select(i =>
                    new MonitorInfo($"D{i}", i, 1920, 1080, i == 1, false)).ToArray();
                pet.OpenMenu();
                Check(8);
                Tiles(pet)[1].Invoke();
                Check(n + 1, 180);
                pet.OpenMenu();
                Tiles(pet)[0].Invoke();
                Check(n + 2, 180);
                if (n == 6)
                {
                    Tiles(pet).Last().Invoke();
                    Check(4, 180);
                }
                if (n == 1)
                {
                    pet.OpenMenu();
                    Tiles(pet)[2].Invoke();
                    Check(1, 180);
                }
            }
        }
        finally { pet.Close(); }
    }

    [TestCase(1, "BBCB")] // Send the active window from A to B.
    [TestCase(2, "BACA")]
    [TestCase(3, "BBBB")]
    [TestCase(4, "BBCB")]
    public void MenuMovesAndSharedUndo(int action, string expected)
    {
        var mock = new DesktopTests.MockDesktop();
        var desktop = new Desktop(mock);
        var before = mock.Visible.ToArray();
        mock.ActiveWindow = before[0].Id;
        var pet = new PetWindow(new(), mock, desktop.HasSession,
            (cmd, target, source, active) =>
            {
                desktop.Execute(cmd, target, source, active);
                return Task.FromResult(true);
            }, () => { }, () => { });
        try
        {
            pet.OpenMenu();
            Assert.That(Tiles(pet), Has.Length.EqualTo(8));
            mock.ActiveWindow = before[2].Id;
            Tiles(pet)[action].Invoke();
            if (action is 2 or 4)
            {
                Tiles(pet)[1].Invoke(); // source A
                Tiles(pet)[1].Invoke(); // destination B, excluding A
            }
            else Tiles(pet)[2].Invoke(); // destination B
            Assert.That(Tiles(pet), Is.Empty);
            Assert.That(string.Concat(mock.Visible.Select(w => w.Device)), Is.EqualTo(expected));
            desktop.Execute(Command.Undo);
            Assert.That(mock.Visible, Is.EqualTo(before));
        }
        finally { pet.Close(); }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PreviewDistinguishesSourceAndTarget(bool swap)
    {
        var screens = new DesktopTests.MockDesktop().Screens;
        var cmd = swap ? Command.Swap : Command.Move;
        var first = MonitorPreview.Plan(cmd, screens[1], null, true, false).Single();
        Assert.That(first.Source, Is.True);
        Assert.That(first.Monitor.Number, Is.EqualTo(2));
        var pair = MonitorPreview.Plan(cmd, screens[0], screens[1], false, false);
        Assert.That(pair.Select(m => m.Monitor.Number), Is.EqualTo(new[] { 2, 1 }));
        Assert.That(pair.Select(m => m.Source), Is.EqualTo(new[] { true, false }));
        Assert.That(pair[0].Role, Does.Contain("1"));
        Assert.That(pair[1].Role, Does.Contain("2"));
    }

    private static void Hover(Border tile, RoutedEvent evt) =>
        tile.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = evt });

    [Test, Explicit("Opens a non-activating WPF pet in an interactive session")]
    public void RealPetWindow()
    {
        var mock = new DesktopTests.MockDesktop();
        var pet = new PetWindow(new(), mock, _ => false, (_, _, _, _) => Task.FromResult(true),
            () => { }, () => { });
        var previous = GetForegroundWindow();
        try
        {
            mock.Screens = new WindowsDesktop().Monitors();
            pet.Show();
            pet.OpenMenu();
            pet.UpdateLayout();
            Assert.That(GetForegroundWindow(), Is.EqualTo(previous));
            Assert.That(GetWindowLongW(new WindowInteropHelper(pet).Handle, -20) & 0x08000000, Is.Not.Zero);
            Assert.That(Tiles(pet).All(t => t.ActualWidth > 0 && t.ActualHeight > 0), Is.True);
            Tiles(pet)[0].Invoke();
            var button = Tiles(pet)[1];
            Hover(button, Mouse.MouseEnterEvent);
            var overlay = pet.Preview.Overlays.Single();
            var handle = new WindowInteropHelper(overlay).Handle;
            Assert.That(GetWindowLongW(handle, -20) & 0x08000020, Is.EqualTo(0x08000020));
            Assert.That(GetForegroundWindow(), Is.EqualTo(previous));
            Hover(button, Mouse.MouseLeaveEvent);
            Assert.That(overlay.IsVisible, Is.False);
            Assert.That(pet.Preview.Overlays, Is.Empty);
            if (mock.Screens.Length >= 2)
            {
                Tiles(pet)[0].Invoke();
                Tiles(pet)[4].Invoke();
                Tiles(pet)[1].Invoke();
                Hover(Tiles(pet)[1], Mouse.MouseEnterEvent);
                Assert.That(pet.Preview.Overlays, Has.Count.EqualTo(2));
                foreach (var window in pet.Preview.Overlays)
                {
                    var screen = mock.Screens.Single(s => window.Title.EndsWith(" " + s.Number));
                    Assert.That(GetWindowRect(new WindowInteropHelper(window).Handle, out var rect), Is.True);
                    Assert.That(rect, Is.EqualTo(new NativeRect(screen.Workspace.Left, screen.Workspace.Top,
                        screen.Workspace.Left + screen.Width, screen.Workspace.Top + screen.Height)));
                }
                Tiles(pet)[0].Invoke();
                Assert.That(pet.Preview.Overlays, Is.Empty);
            }
        }
        finally { pet.Close(); }
    }

    [Test, Explicit("Checks settled preview frames on each physical monitor")]
    public void RealPreviewBounds()
    {
        var previous = SetThreadDpiAwarenessContext(-4);
        var preview = new MonitorPreview();
        try
        {
            var screens = new WindowsDesktop().Monitors();
            preview.Show(screens.Select(m => new PreviewMark(m, "Preview")).ToArray(), 0);
            // Pump the actual WPF layout, rendering and deferred DPI messages.
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
            foreach (var (window, screen) in preview.Overlays.Zip(screens))
            {
                var handle = new WindowInteropHelper(window).Handle;
                Assert.That(GetWindowRect(handle, out var rect), Is.True);
                var border = (Border)window.Content;
                var start = border.PointToScreen(new Point());
                var end = border.PointToScreen(new Point(border.ActualWidth, border.ActualHeight));
                var expected = new NativeRect(screen.Workspace.X, screen.Workspace.Y,
                    screen.Workspace.X + screen.Width, screen.Workspace.Y + screen.Height);
                TestContext.Progress.WriteLine($"Display {screen.Number} DPI {GetDpiForWindow(handle)}: {rect}, border {start} to {end}");
                Assert.That(rect, Is.EqualTo(expected));
                Assert.That(start, Is.EqualTo(new Point(expected.Left, expected.Top)));
                Assert.That(end, Is.EqualTo(new Point(expected.Right, expected.Bottom)));
            }
        }
        finally
        {
            preview.Clear();
            SetThreadDpiAwarenessContext(previous);
        }
    }

    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeRect(int Left, int Top, int Right, int Bottom);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
}
