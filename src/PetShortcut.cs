using System;
using System.Linq;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed record PetShortcut(string Id, string Icon, string Chinese, string English, Command Command,
    bool Transfer = false)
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

    public static PetShortcut[] Resolve(string[]? ids)
    {
        if (ids == null) return All;
        var valid = ids.Select(id => Array.Find(All, item => item.Id == id))
            .OfType<PetShortcut>().Distinct().ToArray();
        return valid.Length == 0 ? All : valid;
    }
}
