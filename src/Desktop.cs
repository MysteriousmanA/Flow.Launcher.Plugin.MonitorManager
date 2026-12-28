using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Threading;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed record MonitorInfo(string Device, int Number, int Width, int Height, bool Primary, bool AtCursor)
{
    public Rectangle Workspace { get; init; } = new(0, 0, Width, Height);
}
internal readonly record struct WindowId(nint Handle, uint Process, uint Thread);
internal sealed record WindowInfo(WindowId Id, string Device, bool Maximized, Rectangle Normal = default, bool Offscreen = false);

internal interface IDesktop
{
    WindowId? ActiveWindow { get; }
    MonitorInfo[] Monitors();
    IEnumerable<WindowInfo> Candidates(string device);
    bool Minimize(WindowInfo window);
    bool IsMinimized(WindowId id);
    bool Restore(WindowInfo window);
    bool IsMoveProtected(uint process);
    bool Place(WindowInfo current, WindowInfo destination);
    bool Exists(WindowId id);
}

internal enum Command { Toggle, Restore, All, Move, Send, Swap, Rescue, Undo }
internal readonly record struct Outcome(int Changed, int Failed, bool Missing = false, int Skipped = 0);

internal sealed class Desktop(IDesktop windows)
{
    // Each key is the device captured by the query, never the current position in an array.
    private readonly Dictionary<string, List<WindowInfo>> hidden = new();
    private readonly WindowMoves moves = new(windows);
    private readonly object gate = new();

    public bool HasSession(string device)
    {
        lock (gate)
            return hidden.ContainsKey(device);
    }

    public Outcome Execute(Command command, string? device = null, string? source = null, WindowId? active = null)
    {
        lock (gate)
        {
            if (command == Command.Restore)
                return Restore(hidden.Keys.ToArray());

            var displays = windows.Monitors();
            if (command == Command.Undo)
                return moves.Undo(displays);
            if (command == Command.All)
                return Hide(displays.Select(d => d.Device).Where(d => !hidden.ContainsKey(d)));

            if (command == Command.Rescue)
                return moves.Rescue(displays);
            if (command == Command.Swap && source == null ||
                source != null && (source == device || !displays.Any(d => d.Device == source)))
                return new(0, 0, Missing: true);

            if (device == null || !displays.Any(d => d.Device == device))
                return new(0, 0, Missing: true);

            if (command == Command.Send && active == null)
                return new(0, 0);
            if (command is Command.Move or Command.Send or Command.Swap)
                return moves.Transfer(displays, device, source, command == Command.Swap, active);

            // A second invocation always ends the session, even if the user has
            // already restored or closed every window in it.
            return hidden.ContainsKey(device) ? Restore([device]) : Hide([device]);
        }
    }

    private Outcome Hide(IEnumerable<string> devices)
    {
        int changed = 0, failed = 0;
        foreach (var device in devices)
        {
            // Snapshot first. Changing window state during enumeration changes Z order.
            var candidates = windows.Candidates(device).ToArray();
            var requested = candidates.Where(windows.Minimize).ToList();
            WaitForChanges(requested, minimized: true);
            var confirmed = requested.Where(w => windows.IsMinimized(w.Id)).ToList();
            if (confirmed.Count > 0)
                hidden[device] = confirmed;
            changed += confirmed.Count;
            failed += candidates.Length - confirmed.Count;
        }
        return new(changed, failed);
    }

    private Outcome Restore(string[] devices)
    {
        int changed = 0, failed = 0;
        foreach (var device in devices)
        {
            var pending = hidden[device];
            pending.RemoveAll(w => !windows.IsMinimized(w.Id));
            var requested = pending.AsEnumerable().Reverse().Where(windows.Restore).ToList();
            WaitForChanges(requested, minimized: false);
            changed += pending.RemoveAll(w => !windows.IsMinimized(w.Id));
            // Keep failed restores available for a retry.
            if (pending.Count == 0)
                hidden.Remove(device);
            failed += pending.Count;
        }
        return new(changed, failed);
    }

    private void WaitForChanges(List<WindowInfo> requested, bool minimized)
    {
        // ShowWindowAsync queues work on other threads. Bound the wait per screen,
        // rather than blocking Flow's UI or waiting separately for every window.
        if (requested.Count > 0)
            SpinWait.SpinUntil(() => requested.All(w => windows.IsMinimized(w.Id) == minimized), 800);
    }
}
