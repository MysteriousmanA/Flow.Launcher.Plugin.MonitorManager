using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class FixtureForm : Form
{
    protected override bool ShowWithoutActivation => true;

    [STAThread]
    static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var lifetime = new Timer { Interval = 30000 };
        lifetime.Tick += (_, _) => Application.Exit();
        lifetime.Start();
        foreach (var screen in Screen.AllScreens)
        {
            var area = screen.WorkingArea;
            foreach (var label in new[] { "normal", "maximized", "previous", "pinned", "borderless" })
            {
                var form = new FixtureForm
                {
                    Text = $"Monitor Manager test · {label}",
                    StartPosition = FormStartPosition.Manual,
                    Bounds = new Rectangle(area.Left + 30, area.Top + 40, 330, 120),
                    Opacity = 0.02, TopMost = label == "pinned"
                };
                if (label == "borderless")
                {
                    form.FormBorderStyle = FormBorderStyle.None;
                    form.Bounds = screen.Bounds;
                }
                form.Show();
                if (label == "previous") form.WindowState = FormWindowState.Minimized;
                if (label == "maximized") form.WindowState = FormWindowState.Maximized;
                Console.WriteLine($"{screen.DeviceName}|{label}|{form.Handle}");
            }
        }
        Console.WriteLine("ready");
        Console.Out.Flush();
        Application.Run();
    }
}
