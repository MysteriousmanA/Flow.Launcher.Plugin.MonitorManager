using System;
using System.Linq;
using System.Collections.Generic;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed record ScreenRef(int Number, string Device)
{
    public MonitorInfo? Find(MonitorInfo[] screens) =>
        Array.Find(screens, s => s.Number == Number && s.Device == Device);
}

internal sealed record PetShortcut(string Id, string Icon, string Chinese, string English, Command Command,
    bool Transfer = false, ScreenRef? Target = null, ScreenRef? Source = null)
{
    public string Label => Main.Text(Chinese, English);

    internal static readonly PetShortcut[] All =
    [
        new("toggle", "\uE7F4", "收起/恢复", "Toggle", Command.Toggle),
        new("send", "\uE8B0", "单窗移动", "Send", Command.Send),
        new("swap", "\uE8AB", "两屏交换", "Swap", Command.Swap),
        new("gather", "\uE896", "集中窗口", "Gather", Command.Move),
        new("transfer", "\uE7C4", "指定来源", "Transfer", Command.Move, Transfer: true),
        new("rescue", "\uE721", "找回窗口", "Rescue", Command.Rescue),
        new("restore", "\uE8A7", "全部恢复", "Restore", Command.Restore),
        new("undo", "\uE7A7", "撤销移动", "Undo", Command.Undo)
    ];

    public const int Limit = 8;

    public static IEnumerable<PetShortcut> Available(MonitorInfo[] screens)
    {
        foreach (var item in All) yield return item;
        foreach (var screen in screens.OrderBy(s => s.Number))
        {
            var target = new ScreenRef(screen.Number, screen.Device);
            foreach (var action in All.Where(a => !a.Transfer && a.Command is (Command.Toggle or Command.Send or Command.Move)))
                yield return action.Bind(target);
        }
        foreach (var from in screens)
        foreach (var to in screens.Where(m => m.Device != from.Device))
        {
            var source = new ScreenRef(from.Number, from.Device);
            var target = new ScreenRef(to.Number, to.Device);
            yield return All.Single(a => a.Transfer).Bind(target, source);
            if (from.Number < to.Number)
                yield return All.Single(a => a.Command == Command.Swap).Bind(target, source);
        }
    }

    private PetShortcut Bind(ScreenRef target, ScreenRef? source = null)
    {
        var id = $"{Id}|{target.Number}|{target.Device}";
        if (source != null) id += $"|{source.Number}|{source.Device}";
        var suffix = source == null ? $" {target.Number}" :
            $" {source.Number}{(Transfer ? "→" : "↔")}{target.Number}";
        return this with
        {
            Id = id, Target = target, Source = source,
            Chinese = (Transfer ? "移动" : Command == Command.Swap ? "交换" : Chinese) + suffix,
            English = (Transfer ? "Move" : English) + suffix
        };
    }

    // Keep disconnected shortcuts editable. Never resolve them to a different
    // device just because Windows assigned it the same display number.
    private static PetShortcut? Parse(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var parts = id.Split('|');
        var item = Array.Find(All, a => a.Id == parts[0]);
        if (parts.Length == 1 || item == null) return item;
        if (parts.Length is not (3 or 5) || !int.TryParse(parts[1], out var n) || n < 1 || parts[2].Length == 0)
            return null;
        var target = new ScreenRef(n, parts[2]);
        if (parts.Length == 3 && !item.Transfer && item.Command is Command.Toggle or Command.Move or Command.Send)
            return item.Bind(target);
        if (parts.Length == 5 && (item.Transfer || item.Command == Command.Swap) &&
            int.TryParse(parts[3], out var from) && from > 0 && from != n &&
            parts[4].Length > 0 && parts[4] != target.Device)
            return item.Bind(target, new ScreenRef(from, parts[4]));
        return null;
    }

    public static PetShortcut[] Resolve(string[]? ids)
    {
        if (ids == null) return All;
        var valid = ids.Select(Parse)
            .OfType<PetShortcut>().Distinct().Take(Limit).ToArray();
        return valid.Length == 0 ? All : valid;
    }
}
