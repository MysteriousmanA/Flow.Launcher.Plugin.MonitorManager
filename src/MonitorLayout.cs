using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class MonitorLayout(MonitorInfo[] screens)
{
    public MonitorInfo[] Screens { get; } = screens;
    public int Selected { get; private set; } = Math.Max(0, Array.FindIndex(screens, m => m.AtCursor));

    // Workspace.Location is the physical origin of the monitor, including negative offsets.
    private static Rect Bounds(MonitorInfo m) => new(m.Workspace.X, m.Workspace.Y, m.Width, m.Height);

    public static bool Unchanged(MonitorInfo[] before, MonitorInfo[] after) =>
        before.Length == after.Length && before.All(m => after.Any(n =>
            n.Device == m.Device && n.Number == m.Number && Bounds(n) == Bounds(m)));

    public Rect[] Tiles(Rect area)
    {
        var desktop = Screens.Select(Bounds).Aggregate(Rect.Union);
        double scale = Math.Min(area.Width / desktop.Width, area.Height / desktop.Height);
        var x = area.Left + (area.Width - desktop.Width * scale) / 2;
        var y = area.Top + (area.Height - desktop.Height * scale) / 2;
        return Screens.Select(m =>
        {
            var r = Bounds(m);
            return new Rect(x + (r.X - desktop.X) * scale, y + (r.Y - desktop.Y) * scale,
                r.Width * scale, r.Height * scale);
        }).ToArray();
    }

    public static int Hit(Rect[] tiles, Point point, int physicalMonitor)
    {
        int index = Array.FindIndex(tiles, r => r.Contains(point));
        return index < 0 ? physicalMonitor : index;
    }

    public bool Select(int index)
    {
        if (index == Selected) return false;
        Selected = index;
        return true;
    }

    public bool Navigate(Key key, bool reverse)
    {
        if (key == Key.Tab)
            return Select((Selected + (reverse ? -1 : 1) + Screens.Length) % Screens.Length);

        Vector direction = key switch
        {
            Key.Left => new(-1, 0), Key.Right => new(1, 0),
            Key.Up => new(0, -1), Key.Down => new(0, 1),
            _ => default
        };
        if (direction.LengthSquared == 0) return false;

        static Point Center(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        var origin = Center(Bounds(Screens[Selected]));
        int best = Selected;
        double distance = double.PositiveInfinity;
        for (int i = 0; i < Screens.Length; i++)
        {
            var delta = Center(Bounds(Screens[i])) - origin;
            double forward = delta * direction;
            if (forward <= 0) continue;
            double side = Math.Abs(Vector.CrossProduct(delta, direction));
            // Prefer aligned screens but still allow a staggered physical layout.
            double cost = forward + 2 * side;
            if (cost < distance) (best, distance) = (i, cost);
        }
        return Select(best);
    }
}
