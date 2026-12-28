using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

[Apartment(ApartmentState.STA)]
public class ProtectionWindowTests
{
    [Test]
    public void CombinesClientsAndKeepsOfflineSelections()
    {
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "exefile.exe", "offline.exe" };
        var rows = ProtectionWindow.Group(
            [("EXEFILE.exe", "A"), ("browser.exe", "B"), ("exefile.exe", "C")], selected);
        Assert.That(rows.Length, Is.EqualTo(3));
        Assert.That(rows[0].Titles, Is.EqualTo(new[] { "A", "C" }));
        Assert.That(rows[1].Titles, Is.Empty);
        Assert.That(rows[2].Exe, Is.EqualTo("browser.exe"));
    }

    [Test]
    public void SettingsOpensManagerWithoutExecutingAWindowCommand()
    {
        var pet = new PetWindow(new(), new DesktopTests.MockDesktop(), _ => false,
            (_, _, _, _) => throw new InvalidOperationException(), () => { }, () => { });
        bool called = false;
        pet.ManageProtection += () => called = true;
        try
        {
            pet.OpenSettings();
            var canvas = (Canvas)pet.Content;
            canvas.Children.OfType<PetWindow.TileButton>().ElementAt(1).Invoke();
            Assert.That(called, Is.True);
            Assert.That(canvas.Children.OfType<PetWindow.TileButton>(), Is.Empty);
        }
        finally { pet.Close(); }
    }

    [Test, Explicit("Checks the local window picker without changing Flow settings")]
    public void RealProtectionPicker()
    {
        var open = WindowsDesktop.OpenWindows();
        TestContext.Progress.WriteLine($"EVE windows: {open.Count(w => w.Exe.Equals("exefile.exe", StringComparison.OrdinalIgnoreCase))}");
        Assert.That(open, Is.Not.Empty);
        string? saved = null;
        var picker = new ProtectionWindow("exefile.exe\noffline-test.exe", value => { saved = value; return true; })
            { ShowActivated = false };
        try
        {
            picker.Show();
            picker.UpdateLayout();
            var root = (DockPanel)picker.Content;
            var header = (StackPanel)root.Children[0];
            var filters = header.Children.OfType<DockPanel>().Single();
            var search = filters.Children.OfType<TextBox>().Single();
            var footer = (DockPanel)root.Children[1];
            var list = (StackPanel)((ScrollViewer)root.Children[2]).Content;
            search.Text = "offline-test.exe";
            var box = list.Children.OfType<CheckBox>().Single();
            Assert.That(box.IsChecked, Is.True);
            box.IsChecked = false;
            box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            search.Text = "exefile.exe";
            filters.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(list.Children.OfType<CheckBox>().Single().IsChecked, Is.True);
            footer.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(saved, Is.EqualTo("exefile.exe").IgnoreCase);
        }
        finally { if (picker.IsVisible) picker.Close(); }
    }
}
