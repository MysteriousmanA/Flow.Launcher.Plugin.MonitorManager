using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using Flow.Launcher.Plugin;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

public class DesktopTests
{
    private sealed class MockDesktop : IDesktop
    {
        public MonitorInfo[] Screens = [new("A", 1, 1920, 1080, true, false),
            new("B", 2, 2560, 1440, false, true), new("C", 3, 1920, 1080, false, false)];
        public List<WindowInfo> Visible =
        [
            new(new(1, 10, 1), "A", false), new(new(2, 20, 2), "B", false),
            new(new(3, 30, 3), "C", false), new(new(4, 40, 4), "B", true)
        ];
        public HashSet<WindowId> Hidden = [new(5, 50, 5)];
        public List<WindowInfo> Restored = [];
        public int Deny;

        public MonitorInfo[] Monitors() => Screens;
        public IEnumerable<WindowInfo> Candidates(string device) =>
            Visible.Where(w => w.Device == device && !Hidden.Contains(w.Id));
        public bool Exists(WindowId id) => Visible.Any(w => w.Id == id);
        public bool Place(WindowInfo current, WindowInfo destination)
        {
            int index = Visible.IndexOf(current);
            if (index < 0 || current.Id.Handle == Deny) return false;
            Visible[index] = destination;
            return true;
        }
        public bool Minimize(WindowInfo w) => w.Id.Handle != Deny && Hidden.Add(w.Id);
        public bool IsMinimized(WindowId id) => Hidden.Contains(id);
        public bool Restore(WindowInfo w)
        {
            if (w.Id.Handle == Deny || !Hidden.Remove(w.Id)) return false;
            Restored.Add(w);
            return true;
        }
    }

    [Test]
    public async Task DefaultSelectsCursorScreenAndSecondInvocationRestoresOnlyItsWindows()
    {
        var mock = new MockDesktop();
        var plugin = new Main(mock);
        var first = plugin.Query(new Query { ActionKeyword = "desk" }).First();
        Assert.That(first.AutoCompleteText, Is.EqualTo("desk 2"));
        Assert.That(mock.Hidden.Count, Is.EqualTo(1));
        await first.ExecuteAsync(new ActionContext());
        Assert.That(mock.Hidden.Select(w => (int)w.Handle), Is.EquivalentTo(new[] { 2, 4, 5 }));
        await plugin.Results("desk", "2").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Hidden.Single().Handle, Is.EqualTo((nint)5));
        Assert.That(mock.Restored.Select(w => w.Maximized), Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public async Task MonitorCommandsAreIndependentAndRestoreIsIdempotent()
    {
        var mock = new MockDesktop();
        var plugin = new Main(mock);
        foreach (var input in new[] { "3", "2", "3" })
            await plugin.Results("desk", input).Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Hidden.Select(w => (int)w.Handle), Is.EquivalentTo(new[] { 2, 4, 5 }));
        foreach (var input in new[] { "all", "all", "restore", "RESTORE" })
            await plugin.Results("desk", input).Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Hidden.Count, Is.EqualTo(1));
        Assert.That(mock.Restored.Count, Is.EqualTo(5));
    }

    [TestCase("move 0")]
    [TestCase("move 4")]
    [TestCase("move all")]
    [TestCase("move 2 extra")]
    [TestCase("0")]
    [TestCase("4")]
    [TestCase("-1")]
    [TestCase("2 extra")]
    [TestCase("a")]
    public async Task InvalidInputNeverFallsBackToAnotherDisplay(string input)
    {
        var mock = new MockDesktop();
        var result = new Main(mock).Results("desk", input).Single();
        Assert.That(await result.ExecuteAsync(new ActionContext()), Is.False);
        Assert.That(mock.Hidden.Count, Is.EqualTo(1));
    }

    [Test]
    public void ClosedOrManuallyRestoredWindowsAndReusedHandlesAreIgnored()
    {
        var mock = new MockDesktop();
        var desktop = new Desktop(mock);
        desktop.Execute(Command.Toggle, "B");
        mock.Hidden.RemoveWhere(w => w.Handle == 2 || w.Handle == 4);
        mock.Hidden.Add(new(2, 999, 999));
        desktop.Execute(Command.Toggle, "B");
        Assert.That(mock.Restored, Is.Empty);
        Assert.That(mock.Hidden.Count, Is.EqualTo(2));
        Assert.That(desktop.HasSession("B"), Is.False);
    }

    [Test]
    public void FailedMinimizeIsNotTrackedAndFailedRestoreCanRetry()
    {
        var mock = new MockDesktop { Deny = 2 };
        var desktop = new Desktop(mock);
        Assert.That(desktop.Execute(Command.Toggle, "B"), Is.EqualTo(new Outcome(1, 1)));
        mock.Deny = 4;
        Assert.That(desktop.Execute(Command.Toggle, "B"), Is.EqualTo(new Outcome(0, 1)));
        mock.Deny = 0;
        Assert.That(desktop.Execute(Command.Restore), Is.EqualTo(new Outcome(1, 0)));
        Assert.That(mock.Restored.Single().Id.Handle, Is.EqualTo((nint)4));
    }

    [Test]
    public void DisconnectDoesNotRedirectAnActionAndRestoreStillWorks()
    {
        var mock = new MockDesktop();
        var desktop = new Desktop(mock);
        desktop.Execute(Command.Toggle, "B");
        mock.Screens = [mock.Screens[0]];
        Assert.That(desktop.Execute(Command.Toggle, "B").Missing, Is.True);
        Assert.That(desktop.Execute(Command.Restore).Changed, Is.EqualTo(2));
    }

    [Test]
    public async Task GatherAndUndoKeepTheDestinationAndOriginallyMinimizedWindowsUntouched()
    {
        var mock = new MockDesktop();
        var plugin = new Main(mock);
        var before = mock.Visible.ToArray();
        var choices = plugin.Results("desk", "move");
        Assert.That(choices.Count, Is.EqualTo(3));
        Assert.That(choices[0].AutoCompleteText, Is.EqualTo("desk move 2"));
        Assert.That(mock.Visible, Is.EqualTo(before));
        foreach (var input in new[] { "move 2", "MOVE 2" })
            await plugin.Results("desk", input).Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible.All(w => w.Device == "B"), Is.True);
        Assert.That(mock.Visible[1], Is.EqualTo(before[1]));
        Assert.That(mock.Visible[3], Is.EqualTo(before[3]));
        Assert.That(mock.Hidden.Single().Handle, Is.EqualTo((nint)5));
        await plugin.Results("desk", "undo").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible, Is.EqualTo(before));
    }

    [Test]
    public void RepeatedMovesKeepTheFirstLayoutAndUndoIsIdempotent()
    {
        var mock = new MockDesktop();
        var desktop = new Desktop(mock);
        var original = mock.Visible.ToArray();
        Assert.That(desktop.Execute(Command.Move, "B").Changed, Is.EqualTo(2));
        Assert.That(desktop.Execute(Command.Move, "A").Changed, Is.EqualTo(4));
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(4, 0)));
        Assert.That(mock.Visible, Is.EqualTo(original));
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(0, 0)));
    }

    [Test]
    public void ClosedAndManuallyMovedWindowsAreNotReclaimed()
    {
        var mock = new MockDesktop();
        var desktop = new Desktop(mock);
        desktop.Execute(Command.Move, "B");
        mock.Visible[0] = mock.Visible[0] with { Device = "C" };
        mock.Visible.RemoveAt(2);
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(0, 0)));
        Assert.That(mock.Visible[0].Device, Is.EqualTo("C"));
    }

    [Test]
    public void DisconnectRetainsUndoUntilTheScreenReturns()
    {
        var mock = new MockDesktop();
        var desktop = new Desktop(mock);
        var screens = mock.Screens;
        desktop.Execute(Command.Move, "B");
        mock.Screens = screens[1..];
        Assert.That(desktop.Execute(Command.Move, "A").Missing, Is.True);
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(1, 1)));
        mock.Screens = screens;
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(1, 0)));
        Assert.That(mock.Visible[0].Device, Is.EqualTo("A"));
    }

    [Test]
    public void FailedOrMinimizedWindowsCanBeRetriedWithoutMovingUnrelatedWindows()
    {
        var mock = new MockDesktop { Deny = 1 };
        var desktop = new Desktop(mock);
        Assert.That(desktop.Execute(Command.Move, "B"), Is.EqualTo(new Outcome(1, 1)));
        mock.Hidden.Add(mock.Visible[2].Id);
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(0, 1)));
        mock.Hidden.Remove(mock.Visible[2].Id);
        mock.Deny = 3;
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(0, 1)));
        mock.Deny = 0;
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(1, 0)));
    }

    [Test]
    public void LayoutUsesWorkingAreaAndHandlesNegativeCoordinates()
    {
        var from = new Rectangle(0, 0, 2560, 1560);
        var to = new Rectangle(-1920, -87, 1920, 1040);
        Assert.That(WindowMoves.Map(new Rectangle(2160, 1260, 400, 300), from, to),
            Is.EqualTo(new Rectangle(-400, 653, 400, 300)));
        Assert.That(WindowMoves.Map(new Rectangle(-500, 0, 2400, 1400), from, to), Is.EqualTo(to));
        Assert.That(WindowMoves.Map(new Rectangle(0, 0, 640, 480), from, to),
            Is.EqualTo(new Rectangle(-1920, -87, 640, 480)));
    }

    [TestCase(WindowsDesktop.ToolWindow)]
    [TestCase(WindowsDesktop.Topmost)]
    [TestCase(WindowsDesktop.NoActivate)]
    public void ProtectedWindowsAreSkipped(int style) =>
        Assert.That(WindowsDesktop.EligibleStyle(WindowsDesktop.MinimizeBox, style, false), Is.False);

    [Test]
    public void FullscreenGameIsSkippedButStandardMaximizedWindowIsEligible()
    {
        Assert.That(WindowsDesktop.EligibleStyle(WindowsDesktop.MinimizeBox, 0, true), Is.False);
        Assert.That(WindowsDesktop.EligibleStyle(WindowsDesktop.MinimizeBox | WindowsDesktop.Caption, 0, true), Is.True);
        Assert.That(WindowsDesktop.EligibleStyle(0, 0, false), Is.False);
    }

    [Test]
    public void MultiDigitMonitorNumbersDoNotDependOnEnumerationOrder() =>
        Assert.That(WindowsDesktop.DeviceNumber(@"\\.\DISPLAY12"), Is.EqualTo(12));
}
