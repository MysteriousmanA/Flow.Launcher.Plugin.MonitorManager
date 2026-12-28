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
    internal sealed class MockDesktop : IDesktop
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
        public WindowId? ActiveWindow { get; set; }
        public HashSet<uint> Protected = [];
        public bool IsMoveProtected(uint process) => Protected.Contains(process);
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
    public async Task HideListPrioritizesCursorAfterPickerAndRestoresOnlyItsWindows()
    {
        var mock = new MockDesktop();
        var plugin = new Main(mock);
        var first = plugin.Results("window", "hide")[1];
        Assert.That(first.AutoCompleteText, Is.EqualTo("window hide 2"));
        Assert.That(mock.Hidden.Count, Is.EqualTo(1));
        await first.ExecuteAsync(new ActionContext());
        Assert.That(mock.Hidden.Select(w => (int)w.Handle), Is.EquivalentTo(new[] { 2, 4, 5 }));
        await plugin.Results("window", "hide 2").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Hidden.Single().Handle, Is.EqualTo((nint)5));
        Assert.That(mock.Restored.Select(w => w.Maximized), Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public async Task MonitorCommandsAreIndependentAndRestoreIsIdempotent()
    {
        var mock = new MockDesktop();
        var plugin = new Main(mock);
        foreach (var input in new[] { "hide 3", "hide 2", "hide 3" })
            await plugin.Results("window", input).Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Hidden.Select(w => (int)w.Handle), Is.EquivalentTo(new[] { 2, 4, 5 }));
        foreach (var input in new[] { "hide all", "hide all", "restore", "RESTORE" })
            await plugin.Results("window", input).Single().ExecuteAsync(new ActionContext());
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
        var result = new Main(mock).Results("window", input).Single();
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
        var choices = plugin.Results("window", "move");
        Assert.That(choices.Count, Is.EqualTo(4));
        Assert.That(choices[0].AutoCompleteText, Is.EqualTo("window move"));
        Assert.That(choices[1].AutoCompleteText, Is.EqualTo("window move 2"));
        Assert.That(mock.Visible, Is.EqualTo(before));
        foreach (var input in new[] { "move 2", "MOVE 2" })
            await plugin.Results("window", input).Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible.All(w => w.Device == "B"), Is.True);
        Assert.That(mock.Visible[1], Is.EqualTo(before[1]));
        Assert.That(mock.Visible[3], Is.EqualTo(before[3]));
        Assert.That(mock.Hidden.Single().Handle, Is.EqualTo((nint)5));
        await plugin.Results("window", "undo").Single().ExecuteAsync(new ActionContext());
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

    [TestCase("hide", false)]
    [TestCase("MOVE", true)]
    public async Task PickerOnlyRunsOnConfirmationAndUsesSelectedDevice(string verb, bool move)
    {
        var mock = new MockDesktop();
        var before = mock.Visible.ToArray();
        int calls = 0;
        var plugin = new Main(mock, (screens, gather) =>
        {
            calls++;
            Assert.That(gather, Is.EqualTo(move));
            return Task.FromResult<string?>(calls == 1 ? null : screens[0].Device);
        });
        var entry = plugin.Results("window", verb).First();
        Assert.That(entry.AutoCompleteText, Is.EqualTo("window " + verb.ToLowerInvariant()));
        Assert.That(calls, Is.Zero);
        Assert.That(await entry.ExecuteAsync(new ActionContext()), Is.True);
        Assert.That(mock.Visible, Is.EqualTo(before));
        Assert.That(mock.Hidden.Count, Is.EqualTo(1));
        Assert.That(await entry.ExecuteAsync(new ActionContext()), Is.True);
        Assert.That(calls, Is.EqualTo(2));
        if (move) Assert.That(mock.Visible.All(w => w.Device == "A"), Is.True);
        else Assert.That(mock.Hidden.Select(w => (int)w.Handle), Is.EquivalentTo(new[] { 1, 5 }));
        await plugin.Results("window", move ? "undo" : "restore").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible, Is.EqualTo(before));
        Assert.That(mock.Hidden.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task PickerRejectsLayoutChangeBeforeConfirmation()
    {
        var mock = new MockDesktop();
        var before = mock.Visible.ToArray();
        var plugin = new Main(mock, (screens, _) =>
        {
            mock.Screens = screens[1..];
            return Task.FromResult<string?>("B");
        });
        Assert.That(await plugin.Results("window", "move").First().ExecuteAsync(new ActionContext()), Is.False);
        Assert.That(mock.Visible, Is.EqualTo(before));
    }

    [Test]
    public async Task NumberedCommandsAndHideAllBypassPicker()
    {
        var mock = new MockDesktop();
        var plugin = new Main(mock, (_, _) => throw new InvalidOperationException());
        var menu = plugin.Query(new Query { ActionKeyword = "window" });
        Assert.That(menu.Select(x => x.AutoCompleteText), Is.EquivalentTo(new[] {
            "window hide", "window move", "window send", "window swap", "window rescue", "window restore", "window undo" }));
        Assert.That(plugin.Results("window", "h").Single().AutoCompleteText, Is.EqualTo("window hide"));
        foreach (var command in new[] { "hide 2", "HIDE 2", "hide all", "restore", "move 3", "undo" })
        {
            var row = plugin.Results("window", command).Single();
            Assert.That(row.AutoCompleteText, Is.EqualTo("window " + command.ToLowerInvariant()));
            Assert.That(await row.ExecuteAsync(new ActionContext()), Is.True);
            if (command == "hide 2") Assert.That(mock.Hidden.Count, Is.EqualTo(3));
            if (command == "HIDE 2") Assert.That(mock.Hidden.Count, Is.EqualTo(1));
            if (command == "hide all") Assert.That(mock.Hidden.Count, Is.EqualTo(5));
            if (command == "move 3") Assert.That(mock.Visible.All(w => w.Device == "C"), Is.True);
        }
        Assert.That(mock.Hidden.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task SendCapturesOneWindowAtQueryTimeAndUndoRestoresIt()
    {
        var mock = new MockDesktop();
        var before = mock.Visible.ToArray();
        mock.ActiveWindow = before[3].Id;
        var plugin = new Main(mock);
        var action = plugin.Results("window", "send 1").Single();
        mock.ActiveWindow = before[2].Id;
        await action.ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible.Take(3), Is.EqualTo(before.Take(3)));
        Assert.That(mock.Visible[3], Is.EqualTo(before[3] with { Device = "A" }));
        await plugin.Results("window", "undo").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible, Is.EqualTo(before));
    }

    [Test]
    public async Task SendNeverGuessesWhenTargetIsMissingOrReused()
    {
        var mock = new MockDesktop();
        var plugin = new Main(mock);
        foreach (var id in new WindowId?[] { null, new(2, 999, 2), mock.Visible[0].Id })
        {
            mock.ActiveWindow = id;
            var before = mock.Visible.ToArray();
            await plugin.Results("window", "send 1").Single().ExecuteAsync(new ActionContext());
            Assert.That(mock.Visible, Is.EqualTo(before));
        }
    }

    [TestCase("move 2 1", "AACA")]
    [TestCase("swap 1 2", "BACA")]
    [TestCase("swap 2 1", "BACA")]
    public async Task PairCommandsRespectSourceAndUndo(string input, string devices)
    {
        var mock = new MockDesktop();
        var before = mock.Visible.ToArray();
        var plugin = new Main(mock);
        await plugin.Results("window", input).Single().ExecuteAsync(new ActionContext());
        Assert.That(string.Concat(mock.Visible.Select(w => w.Device)), Is.EqualTo(devices));
        await plugin.Results("window", "undo").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible, Is.EqualTo(before));
    }

    [Test]
    public void SwapTracksOnlySuccessfulMovesAndValidatesBothScreens()
    {
        var mock = new MockDesktop { Deny = 2 };
        var desktop = new Desktop(mock);
        Assert.That(desktop.Execute(Command.Swap, "A", "D").Missing, Is.True);
        Assert.That(desktop.Execute(Command.Swap, "B", "A"), Is.EqualTo(new Outcome(2, 1)));
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(2, 0)));
    }

    [Test]
    public async Task RescueCentersOnlyStrandedWindowsEvenWhenNearestMonitorIsPrimary()
    {
        var mock = new MockDesktop();
        mock.Visible[0] = mock.Visible[0] with { Normal = new(-900, 0, 800, 600), Offscreen = true };
        mock.Visible[1] = mock.Visible[1] with { Normal = new(5000, 0, 3000, 2000), Offscreen = true };
        var partial = mock.Visible[2] = mock.Visible[2] with { Normal = new(-700, 0, 800, 600) };
        var plugin = new Main(mock);
        await plugin.Results("window", "rescue").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible[0].Normal, Is.EqualTo(new Rectangle(560, 240, 800, 600)));
        Assert.That(mock.Visible[1].Device, Is.EqualTo("A"));
        Assert.That(mock.Visible[1].Normal, Is.EqualTo(mock.Screens[0].Workspace));
        Assert.That(mock.Visible[2], Is.EqualTo(partial));
        var after = mock.Visible.ToArray();
        await plugin.Results("window", "undo").Single().ExecuteAsync(new ActionContext());
        Assert.That(mock.Visible, Is.EqualTo(after));
    }

    [TestCase("swap 1 1")]
    [TestCase("swap 1 4")]
    [TestCase("swap 1 2 3")]
    [TestCase("move 2 2")]
    [TestCase("move 0 1")]
    [TestCase("send 2 3")]
    [TestCase("rescue 1")]
    [TestCase("move 5")]
    [TestCase("hide 2 other")]
    [TestCase("hide -1")]
    [TestCase("undo extra")]
    [TestCase("all")]
    [TestCase("pick")]
    [TestCase("2")]
    public async Task InvalidWindowCommandDoesNothing(string text)
    {
        var mock = new MockDesktop();
        var result = new Main(mock).Results("window", text).Single();
        Assert.That(await result.ExecuteAsync(new ActionContext()), Is.False);
    }
}
