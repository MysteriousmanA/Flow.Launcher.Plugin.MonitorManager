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
