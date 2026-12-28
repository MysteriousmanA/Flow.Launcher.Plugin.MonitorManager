using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class WindowMoves(IDesktop windows)
{
    private sealed record Saved(WindowInfo Original, Rectangle Area, string LastTarget);
    private sealed record Move(WindowInfo Current, WindowInfo Goal, Saved? Backup);
    private readonly Dictionary<WindowId, Saved> saved = new();

    // Position within the available travel, preserving size unless the screen is too small.
    internal static Rectangle Map(Rectangle rect, Rectangle from, Rectangle to)
    {
        static int Offset(int offset, int travel, int available) =>
            travel <= 0 ? available / 2 : (int)Math.Round(Math.Clamp((double)offset / travel, 0, 1) * available);

        int width = Math.Min(rect.Width, to.Width);
        int height = Math.Min(rect.Height, to.Height);
        return new(to.Left + Offset(rect.Left - from.Left, from.Width - rect.Width, to.Width - width),
            to.Top + Offset(rect.Top - from.Top, from.Height - rect.Height, to.Height - height), width, height);
    }

    public Outcome Transfer(MonitorInfo[] monitors, string target, string? from, bool swap, WindowId? active)
    {
        ForgetClosed();
        var pending = new List<Move>();
        var seen = new HashSet<WindowId>();
        // Capture both sides of a swap before changing any window.
        foreach (var source in monitors)
        {
            bool reverse = swap && source.Device == target;
            if (!reverse && (source.Device == target || from != null && source.Device != from)) continue;
            var destination = monitors.Single(m => m.Device == (reverse ? from : target));
            foreach (var current in windows.Candidates(source.Device))
            {
                if (active != null && current.Id != active || !seen.Add(current.Id)) continue;
                var backup = saved.TryGetValue(current.Id, out var previous) && previous.LastTarget == current.Device
                    ? previous with { LastTarget = destination.Device }
                    : new Saved(current, source.Workspace, destination.Device);
                var goal = current with
                {
                    Device = destination.Device, Offscreen = false,
                    Normal = Map(current.Normal, source.Workspace, destination.Workspace)
                };
                pending.Add(new(current, goal, backup));
            }
        }
        return Commit(pending);
    }

    public Outcome Rescue(MonitorInfo[] monitors)
    {
        var primary = monitors.FirstOrDefault(m => m.Primary);
        if (primary == null) return new(0, 0, Missing: true);
        var area = primary.Workspace;
        var pending = new List<Move>();
        foreach (var current in monitors.SelectMany(m => windows.Candidates(m.Device)).DistinctBy(w => w.Id))
        {
            if (!current.Offscreen) continue;
            int width = Math.Min(area.Width, current.Normal.Width);
            int height = Math.Min(area.Height, current.Normal.Height);
            var centered = new Rectangle(area.Left + (area.Width - width) / 2,
                area.Top + (area.Height - height) / 2, width, height);
            // Do not let undo strand the window outside the desktop again.
            pending.Add(new(current, current with { Device = primary.Device, Normal = centered, Offscreen = false }, null));
        }
        return Commit(pending);
    }

    private Outcome Commit(List<Move> pending)
    {
        int skipped = pending.RemoveAll(item => windows.IsMoveProtected(item.Current.Id.Process));
        int changed = 0;
        foreach (var item in Apply(pending))
        {
            if (item.Backup == null) saved.Remove(item.Current.Id);
            else saved[item.Current.Id] = item.Backup;
            changed++;
        }
        return new(changed, pending.Count - changed, Skipped: skipped);
    }

    public Outcome Undo(MonitorInfo[] monitors)
    {
        ForgetClosed();
        var pending = new List<Move>();
        // Protection can be enabled after a move. Retire old undo entries even
        // when the window is minimized or its original display is disconnected.
        var protectedIds = saved.Keys.Where(id => windows.IsMoveProtected(id.Process)).ToArray();
        foreach (var id in protectedIds) saved.Remove(id);
        if (saved.Count == 0) return new(0, 0, Skipped: protectedIds.Length);
        var visible = monitors.SelectMany(m => windows.Candidates(m.Device)).DistinctBy(w => w.Id).ToDictionary(w => w.Id);
        foreach (var (id, entry) in saved.ToArray())
        {
            if (!visible.TryGetValue(id, out var current)) continue;
            // A manual cross-screen move supersedes our stored layout.
            if (current.Device != entry.LastTarget)
            {
                saved.Remove(id);
                continue;
            }

            var original = monitors.FirstOrDefault(m => m.Device == entry.Original.Device);
            if (original == null) continue;
            var goal = entry.Original;
            if (entry.Area != original.Workspace)
                goal = goal with { Normal = Map(goal.Normal, entry.Area, original.Workspace) };
            pending.Add(new(current, goal, entry));
        }

        int changed = 0;
        foreach (var item in Apply(pending))
        {
            saved.Remove(item.Current.Id);
            changed++;
        }
        return new(changed, saved.Count, Skipped: protectedIds.Length);
    }

    private void ForgetClosed()
    {
        foreach (var id in saved.Keys.Where(id => !windows.Exists(id)).ToArray())
            saved.Remove(id);
    }

    private IEnumerable<Move> Apply(List<Move> pending)
    {
        var sent = pending.Where(p => windows.Place(p.Current, p.Goal)).ToList();
        if (sent.Count == 0) yield break;
        var deadline = Environment.TickCount64 + 1000;
        do
        {
            Thread.Sleep(25);
            foreach (var group in sent.GroupBy(p => p.Goal.Device).ToArray())
            {
                var arrived = windows.Candidates(group.Key).Where(w => !w.Offscreen).Select(w => w.Id).ToHashSet();
                foreach (var p in group.Where(p => arrived.Contains(p.Current.Id)))
                {
                    sent.Remove(p);
                    yield return p;
                }
            }
        } while (sent.Count > 0 && Environment.TickCount64 < deadline);
    }
}
