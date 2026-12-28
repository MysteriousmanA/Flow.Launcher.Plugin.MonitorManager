using System;
using System.Diagnostics;
using System.Linq;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

public class MoveProtectionTests
{
    [Test]
    public void MatchesExecutableNamesExactlyAndIgnoresCase()
    {
        var list = new MoveProtection("  ExeFile.EXE\r\nmy.app, Other； test.exe ");
        Assert.That(list.Matches(@"C:\EVE\bin64\exefile.exe"), Is.True);
        Assert.That(list.Matches("my.app.exe"), Is.True);
        Assert.That(list.Matches("OTHER"), Is.True);
        Assert.That(list.Matches("test"), Is.True);
        Assert.That(list.Matches("exefile-helper.exe"), Is.False);
        Assert.That(new MoveProtection(null).Matches("exefile"), Is.True);
        Assert.That(new MoveProtection("").Matches("exefile.exe"), Is.False);
    }

    [Test]
    public void ReadsActualExecutableAndSkipsUnknownProcesses()
    {
        var desktop = new WindowsDesktop();
        var pid = (uint)Environment.ProcessId;
        Assert.That(desktop.IsMoveProtected(pid), Is.False);
        desktop.SetProtectedProcesses(Environment.ProcessPath!);
        Assert.That(desktop.IsMoveProtected(pid), Is.True);
        Assert.That(desktop.IsMoveProtected(uint.MaxValue), Is.True);
    }

    [Test, Explicit("Read-only check for locally running EVE clients")]
    public void VerifyRunningClients()
    {
        var desktop = new WindowsDesktop();
        var clients = Process.GetProcessesByName("exefile");
        try
        {
            Assert.That(clients, Is.Not.Empty);
            foreach (var client in clients)
            {
                Assert.That(desktop.IsMoveProtected((uint)client.Id), Is.True);
                Assert.That(new MoveProtection("unrelated.exe").Blocks((uint)client.Id), Is.False);
            }
            TestContext.Progress.WriteLine($"Matched {clients.Length} EVE clients");
        }
        finally { foreach (var client in clients) client.Dispose(); }
    }

    [TestCase("send")]
    [TestCase("move")]
    [TestCase("transfer")]
    [TestCase("swap")]
    [TestCase("rescue")]
    public void ProtectedWindowNeverMoves(string action)
    {
        var mock = new DesktopTests.MockDesktop();
        var desktop = new Desktop(mock);
        if (action == "rescue") mock.Visible[0] = mock.Visible[0] with { Offscreen = true };
        var original = mock.Visible[0];
        mock.Protected.Add(original.Id.Process);
        var result = action switch
        {
            "send" => desktop.Execute(Command.Send, "B", active: original.Id),
            "move" => desktop.Execute(Command.Move, "B"),
            "transfer" => desktop.Execute(Command.Move, "B", "A"),
            "swap" => desktop.Execute(Command.Swap, "B", "A"),
            _ => desktop.Execute(Command.Rescue)
        };
        Assert.That(result.Skipped, Is.EqualTo(1));
        Assert.That(result.Failed, Is.Zero);
        Assert.That(mock.Visible[0], Is.EqualTo(original));
        Assert.That(result.Changed, Is.EqualTo(action switch { "swap" => 2, "move" => 1, _ => 0 }));
        desktop.Execute(Command.Undo);
        Assert.That(mock.Visible[0], Is.EqualTo(original));
    }

    [Test]
    public void NewlyProtectedClientsSkipUndoAndStillSupportHideRestore()
    {
        var mock = new DesktopTests.MockDesktop();
        var desktop = new Desktop(mock);
        desktop.Execute(Command.Move, "B");
        mock.Protected.UnionWith(mock.Visible.Select(w => w.Id.Process));
        var before = mock.Visible.ToArray();
        Assert.That(desktop.Execute(Command.Toggle, "B").Changed, Is.EqualTo(4));
        Assert.That(desktop.Execute(Command.Undo), Is.EqualTo(new Outcome(0, 0, Skipped: 2)));
        Assert.That(desktop.Execute(Command.Restore).Changed, Is.EqualTo(4));
        mock.Protected.Clear();
        Assert.That(desktop.Execute(Command.Undo).Changed, Is.Zero);
        Assert.That(mock.Visible, Is.EqualTo(before));
    }
}
