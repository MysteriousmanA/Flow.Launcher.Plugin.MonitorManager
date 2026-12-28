using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

[Apartment(ApartmentState.STA)]
public class MenuLayoutTests
{
    [Test]
    public void OldSettingsKeepDefaultsAndUnknownIdsAreIgnored()
    {
        var settings = JsonSerializer.Deserialize<PetSettings>("{}")!;
        Assert.That(PetShortcut.Resolve(settings.LeftMenu), Is.EqualTo(PetShortcut.All));
        Assert.That(PetShortcut.Resolve(["unknown"]), Is.EqualTo(PetShortcut.All));
        Assert.That(PetShortcut.Resolve(["undo", "bad", "undo", "swap"]).Select(x => x.Id),
            Is.EqualTo(new[] { "undo", "swap" }));
    }

    [Test]
    public void EditorAddsNumberedToggleAndSingleClickRestoresOnlyItsMonitor()
    {
        var mock = new DesktopTests.MockDesktop();
        var desktop = new Desktop(mock);
        var settings = new PetSettings { LeftMenu = ["undo"] };
        var editor = new MenuLayoutWindow(settings.LeftMenu, ids => { settings.LeftMenu = ids; return true; }, mock.Screens);
        var root = (DockPanel)editor.Content;
        var rows = (StackPanel)root.Children.OfType<ScrollViewer>().Single().Content;
        var toggle = PetShortcut.Available(mock.Screens).Single(i => i.Command == Command.Toggle && i.Target?.Number == 2);
        var box = rows.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<CheckBox>())
            .Single(b => ((TextBlock)b.Content).Text == toggle.Label);
        box.IsChecked = true;
        box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        var footer = root.Children.OfType<DockPanel>().Single();
        ((Button)footer.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var restored = JsonSerializer.Deserialize<PetSettings>(JsonSerializer.Serialize(settings))!;
        Assert.That(restored.LeftMenu, Is.EqualTo(new[] { "undo", toggle.Id }));
        var pet = new PetWindow(restored, mock, desktop.HasSession, (command, target, source, active) =>
        {
            desktop.Execute(command, target, source, active);
            return System.Threading.Tasks.Task.FromResult(true);
        }, () => { }, () => { });
        try
        {
            var canvas = (Canvas)pet.Content;
            void Invoke()
            {
                pet.OpenMenu();
                canvas.Children.OfType<PetWindow.TileButton>().Last().Invoke();
                Assert.That(canvas.Children.OfType<PetWindow.TileButton>(), Is.Empty);
            }
            Invoke();
            Assert.That(desktop.HasSession("B"), Is.True);
            Assert.That(mock.Hidden.Count, Is.EqualTo(3));
            Invoke();
            Assert.That(mock.Hidden.Count, Is.EqualTo(1));
            mock.Screens[1] = mock.Screens[1] with { Device = "Replacement" };
            Invoke();
            Assert.That(mock.Hidden.Count, Is.EqualTo(1));
        }
        finally { pet.Close(); }
    }

    [Test]
    public void BoundShortcutsKeepDeviceAndDirectionAndNeverRedirect()
    {
        var mock = new DesktopTests.MockDesktop();
        var options = PetShortcut.Available(mock.Screens).Where(i => i.Target != null).ToArray();
        Assert.That(options.Length, Is.EqualTo(18));
        mock.ActiveWindow = mock.Visible[0].Id;
        foreach (var item in options)
        {
            Assert.That(PetShortcut.Resolve([item.Id]).Single(), Is.EqualTo(item));
            int calls = 0;
            var pet = new PetWindow(new PetSettings { LeftMenu = [item.Id] }, mock, _ => false,
                (cmd, target, source, active) =>
                {
                    calls++;
                    Assert.That((cmd, target, source), Is.EqualTo((item.Command, item.Target!.Device, item.Source?.Device)));
                    Assert.That(active, Is.EqualTo(cmd == Command.Send ? mock.ActiveWindow : null));
                    return System.Threading.Tasks.Task.FromResult(true);
                }, () => { }, () => { });
            try
            {
                void Click() => ((Canvas)pet.Content).Children.OfType<PetWindow.TileButton>().Single().Invoke();
                pet.OpenMenu();
                Click();
                Assert.That(calls, Is.EqualTo(1));
                pet.OpenMenu();
                var screens = mock.Screens;
                var removed = item.Source ?? item.Target!;
                mock.Screens = screens.Where(s => s.Device != removed.Device).ToArray();
                Click();
                pet.OpenMenu();
                Click();
                Assert.That(calls, Is.EqualTo(1));
                mock.Screens = screens;
            }
            finally { pet.Close(); }
        }
    }

    [Test]
    public void SavedOrderDispatchesCorrectActionsAndSettingsStayAvailable()
    {
        var settings = new PetSettings { LeftMenu = ["undo", "transfer"] };
        var restored = JsonSerializer.Deserialize<PetSettings>(JsonSerializer.Serialize(settings))!;
        Command? called = null;
        var pet = new PetWindow(restored, new DesktopTests.MockDesktop(), _ => false,
            (command, _, _, _) => { called = command; return System.Threading.Tasks.Task.FromResult(true); },
            () => { }, () => { });
        var canvas = (Canvas)pet.Content;
        PetWindow.TileButton[] Buttons() => canvas.Children.OfType<PetWindow.TileButton>().ToArray();
        try
        {
            pet.OpenMenu();
            Assert.That(Buttons(), Has.Length.EqualTo(2));
            Buttons()[0].Invoke();
            Assert.That(called, Is.EqualTo(Command.Undo));
            pet.OpenMenu();
            Buttons()[1].Invoke();
            Buttons()[1].Invoke();
            Assert.That(called, Is.EqualTo(Command.Undo)); // Transfer still needs a destination.
            Buttons()[1].Invoke();
            Assert.That(called, Is.EqualTo(Command.Move));
            bool opened = false;
            pet.CustomizeMenu += () => opened = true;
            pet.OpenSettings();
            Assert.That(Buttons(), Has.Length.EqualTo(4));
            Buttons().Last().Invoke();
            Assert.That(opened, Is.True);
        }
        finally { pet.Close(); }
    }

    [Test]
    public void EditorPreviewsSelectionSkipsHiddenItemsAndPersistsOnlyOnSave()
    {
        string[]? saved = null;
        var editor = new MenuLayoutWindow(null, ids => { saved = ids; return true; });
        var root = (DockPanel)editor.Content;
        var footer = root.Children.OfType<DockPanel>().Single();
        var rows = (StackPanel)root.Children.OfType<ScrollViewer>().Single().Content;
        var preview = (Canvas)root.Children.OfType<Viewbox>().Single().Child;
        DockPanel Row(int index) => (DockPanel)rows.Children[index];
        void Toggle(int index)
        {
            var box = Row(index).Children.OfType<CheckBox>().Single();
            box.IsChecked = !box.IsChecked;
            box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        }
        void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var reset = (Button)footer.Children[0];
        var apply = (Button)footer.Children[1];
        for (int i = 0; i < 8; i++) Toggle(i);
        Assert.That(apply.IsEnabled, Is.False);
        Click(reset);
        Assert.That(preview.Children.OfType<PetWindow.TileButton>().Count(), Is.EqualTo(8));
        for (int i = 1; i < 7; i++) Toggle(i);
        Click(Row(0).Children.OfType<Button>().First());
        Assert.That(preview.Children.OfType<PetWindow.TileButton>().Count(), Is.EqualTo(2));
        Assert.That(saved, Is.Null);
        Click(apply);
        Assert.That(saved, Is.EqualTo(new[] { "undo", "toggle" }));
    }
}
