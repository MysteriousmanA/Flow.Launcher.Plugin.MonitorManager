using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class WindowMoves(IDesktop windows)
{
    private sealed record Saved(WindowInfo Original, Rectangle Area, string LastTarget);
    private sealed record Move(WindowInfo Current, WindowInfo Goal, Saved Backup);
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

    public Outcome Gather(MonitorInfo[] monitors, string target)
    {
        ForgetClosed();
        var destination = monitors.Single(m => m.Device == target);
        var pending = new List<Move>();
        foreach (var source in monitors.Where(m => m.Device != target))
        {
            foreach (var current in windows.Candidates(source.Device))
            {
                var backup = saved.TryGetValue(current.Id, out var previous) && previous.LastTarget == current.Device
                    ? previous with { LastTarget = target }
                    : new Saved(current, source.Workspace, target);
                var goal = current with
                {
                    Device = target,
                    Normal = Map(current.Normal, source.Workspace, destination.Workspace)
                };
                pending.Add(new(current, goal, backup));
            }
        }

        int changed = 0;
        foreach (var item in Apply(pending))
        {
            saved[item.Current.Id] = item.Backup;
            changed++;
        }
        return new(changed, pending.Count - changed);
    }

    public Outcome Undo(MonitorInfo[] monitors)
    {
        ForgetClosed();
        var pending = new List<Move>();
        if (saved.Count == 0) return new(0, 0);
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
        return new(changed, saved.Count);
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
                var arrived = windows.Candidates(group.Key).Select(w => w.Id).ToHashSet();
                foreach (var p in group.Where(p => arrived.Contains(p.Current.Id)))
                {
                    sent.Remove(p);
                    yield return p;
                }
            }
        } while (sent.Count > 0 && Environment.TickCount64 < deadline);
    }
}
