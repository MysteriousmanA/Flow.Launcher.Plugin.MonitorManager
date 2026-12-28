using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Interop;
using Flow.Launcher.Plugin.MonitorManager;
using NUnit.Framework;

namespace MonitorManager.Tests;

[Apartment(ApartmentState.STA)]
public class PetTests
{
    private static PetWindow.TileButton[] Tiles(PetWindow pet) =>
        ((Canvas)pet.Content).Children.OfType<PetWindow.TileButton>().ToArray();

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

    [Test, Explicit("Opens a non-activating WPF pet in an interactive session")]
    public void RealPetWindow()
    {
        var mock = new DesktopTests.MockDesktop();
        var pet = new PetWindow(new(), mock, _ => false, (_, _, _, _) => Task.FromResult(true),
            () => { }, () => { });
        var previous = GetForegroundWindow();
        try
        {
            pet.Show();
            pet.OpenMenu();
            pet.UpdateLayout();
            Assert.That(GetForegroundWindow(), Is.EqualTo(previous));
            Assert.That(GetWindowLongW(new WindowInteropHelper(pet).Handle, -20) & 0x08000000, Is.Not.Zero);
            Assert.That(Tiles(pet).All(t => t.ActualWidth > 0 && t.ActualHeight > 0), Is.True);
        }
        finally { pet.Close(); }
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
}
