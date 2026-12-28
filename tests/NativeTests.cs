using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

public class NativeTests
{
    // Never pass an unrelated HWND to the state-changing API, even on an assertion failure.
    private sealed class FixtureOnly(WindowsDesktop desktop, int pid, HashSet<nint> allowed) : IDesktop
    {
        public WindowId? ActiveWindow => null;
        private bool Owns(WindowId id) => id.Process == pid && allowed.Contains(id.Handle);
        public MonitorInfo[] Monitors() => desktop.Monitors();
        public IEnumerable<WindowInfo> Candidates(string device) =>
            desktop.Candidates(device).Where(w => Owns(w.Id));
        public bool Exists(WindowId id) => Owns(id) && desktop.Exists(id);
        public bool IsMoveProtected(uint process) => desktop.IsMoveProtected(process);
        public bool Place(WindowInfo current, WindowInfo destination) =>
            Owns(current.Id) && Owns(destination.Id) && desktop.Place(current, destination);
        public bool Minimize(WindowInfo window) => Owns(window.Id) && desktop.Minimize(window);
        public bool IsMinimized(WindowId id) => Owns(id) && desktop.IsMinimized(id);
        public bool Restore(WindowInfo window) => Owns(window.Id) && desktop.Restore(window);
    }

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [TestCase(false, TestName = "RealMonitorToggle")]
    [TestCase(true, TestName = "RealMonitorMove")]
    [Explicit("Creates private Windows test windows. Requires an interactive session.")]
    public void RealMonitor(bool move)
    {
        var bin = new DirectoryInfo(AppContext.BaseDirectory);
        var exe = Path.GetFullPath(Path.Combine(bin.FullName, "../../../../fixture/bin",
            bin.Parent!.Name, bin.Name, "MonitorFixture.exe"));
        using var child = Process.Start(new ProcessStartInfo(exe)
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
        })!;
        var previous = SetThreadDpiAwarenessContext(-4); // PerMonitorV2, as in Flow Launcher
        try
        {
            Assert.That(previous, Is.Not.EqualTo(nint.Zero));
            var forms = new Dictionary<(string Device, string Name), nint>();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            while (true)
            {
                var line = child.StandardOutput.ReadLineAsync(cts.Token).AsTask().GetAwaiter().GetResult();
                if (line == "ready") break;
                if (line == null) throw new Exception("Fixture exited before startup");
                var parts = line.Split('|');
                forms[(parts[0], parts[1])] = nint.Parse(parts[2]);
            }
            Thread.Sleep(400);
            var native = new WindowsDesktop();
            var windows = new FixtureOnly(native, child.Id, forms.Values.ToHashSet());
            var desktop = new Desktop(windows);
            var screens = windows.Monitors();
            Assert.That(screens, Is.Not.Empty);
            Assert.That(screens.Count(m => m.AtCursor), Is.EqualTo(1));
            foreach (var m in screens)
            {
                TestContext.Progress.WriteLine($"DISPLAY {m.Number} {m.Width}x{m.Height} primary={m.Primary}");
                var eligible = windows.Candidates(m.Device).ToArray();
                Assert.That(eligible.Select(w => w.Id.Handle), Is.EquivalentTo(new[]
                    { forms[(m.Device,"normal")], forms[(m.Device,"maximized")] }));
                Assert.That(eligible.Single(w => w.Maximized).Id.Handle, Is.EqualTo(forms[(m.Device,"maximized")]));
                if (move)
                {
                    if (screens.Length < 2) Assert.Ignore("Requires two monitors");
                    var before = screens.SelectMany(s => windows.Candidates(s.Device)).ToArray();
                    if (m == screens[0])
                    {
                        var other = screens[1].Device;
                        var single = eligible.Single(w => !w.Maximized);
                        Assert.That(desktop.Execute(Command.Send, other, active: single.Id), Is.EqualTo(new Outcome(1, 0)));
                        Assert.That(windows.Candidates(other).Any(w => w.Id == single.Id), Is.True);
                        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(1, 0)));
                        Assert.That(desktop.Execute(Command.Move, other, m.Device), Is.EqualTo(new Outcome(2, 0)));
                        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(2, 0)));
                        Assert.That(desktop.Execute(Command.Swap, other, m.Device), Is.EqualTo(new Outcome(4, 0)));
                        Assert.That(windows.Candidates(other).Select(w => w.Id), Is.EquivalentTo(eligible.Select(w => w.Id)));
                        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(4, 0)));
                    }
                    var outcome = desktop.Execute(Command.Move, m.Device);
                    Thread.Sleep(300);
                    var after = screens.SelectMany(s => windows.Candidates(s.Device)).ToArray();
                    Assert.That(outcome, Is.EqualTo(new Outcome(before.Length - eligible.Length, 0)));
                    Assert.That(after.Length, Is.EqualTo(before.Length));
                    foreach (var w in before)
                    {
                        var moved = after.Single(item => item.Id == w.Id);
                        Assert.That(moved.Device, Is.EqualTo(m.Device));
                        Assert.That(moved.Maximized, Is.EqualTo(w.Maximized));
                        if (w.Device == m.Device) Assert.That(moved, Is.EqualTo(w));
                        else
                        {
                            var from = screens.Single(s => s.Device == w.Device);
                            Assert.That(moved.Normal, Is.EqualTo(WindowMoves.Map(w.Normal, from.Workspace, m.Workspace)));
                        }
                    }
                    Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(outcome));
                    Thread.Sleep(300);
                    Assert.That(screens.SelectMany(s => windows.Candidates(s.Device)), Is.EquivalentTo(before));
                    foreach (var ((_, name), hwnd) in forms)
                        Assert.That(IsIconic(hwnd), Is.EqualTo(name == "previous"), name);
                    continue;
                }
                var foreground = GetForegroundWindow();
                Assert.That(desktop.Execute(Command.Toggle, m.Device), Is.EqualTo(new Outcome(2, 0)));
                foreach (var ((device, name), hwnd) in forms)
                    Assert.That(IsIconic(hwnd), Is.EqualTo(name == "previous" ||
                        (device == m.Device && name is "normal" or "maximized")), name);
                foreach (var other in screens.Where(s => s != m))
                    Assert.That(windows.Candidates(other.Device).Count(), Is.EqualTo(2));
                Assert.That(desktop.Execute(Command.Toggle, m.Device), Is.EqualTo(new Outcome(2, 0)));
                Thread.Sleep(250);
                Assert.That(windows.Candidates(m.Device), Is.EquivalentTo(eligible));
                foreach (var ((_, name), hwnd) in forms)
                    Assert.That(IsIconic(hwnd), Is.EqualTo(name == "previous"), name);
                if (!forms.Values.Contains(foreground))
                    Assert.That(forms.Values, Does.Not.Contain(GetForegroundWindow()));
            }
        }
        finally
        {
            SetThreadDpiAwarenessContext(previous);
            if (!child.HasExited) child.Kill();
            child.WaitForExit();
        }
    }
}
