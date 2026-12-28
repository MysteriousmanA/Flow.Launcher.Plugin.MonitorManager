using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Flow.Launcher.Plugin.MonitorManager;

public sealed partial class Main : IPlugin, ISettingProvider, IDisposable
{
    private readonly IDesktop windows;
    private readonly Desktop desktop;
    private readonly Func<MonitorInfo[], bool, Task<string?>> choose;
    private IPublicAPI? api;

    public Main() : this(new WindowsDesktop()) { }

    internal Main(IDesktop windows, Func<MonitorInfo[], bool, Task<string?>>? choose = null)
    {
        this.windows = windows;
        desktop = new Desktop(windows);
        this.choose = choose ?? MonitorPicker.ShowAsync;
    }

    public void Init(PluginInitContext context)
    {
        api = context.API;
        if (windows is WindowsDesktop native)
        {
            native.TrackForeground();
            InitPet();
        }
    }

    public void Dispose()
    {
        DisposePet();
        (windows as IDisposable)?.Dispose();
    }

    internal static string Text(string zh, string en) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? zh : en;

    public List<Result> Query(Query query) => Results(query.ActionKeyword, (query.Search ?? "").Trim());

    internal List<Result> Results(string keyword, string input)
    {
        var parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string verb = parts.Length == 0 ? "" : parts[0].ToLowerInvariant();
        string argument = parts.Length > 1 ? parts[1] : "";
        string hide = $"{keyword} hide";

        Result Picker(bool gather) => Entry(
            gather ? Text("选择目标屏幕，集中窗口", "Choose where to gather windows")
                   : Text("选择屏幕，收起或恢复窗口", "Choose a monitor to hide or restore windows"),
            $"{keyword} {(gather ? "move" : "hide")}  ·  " +
                Text("点击屏幕或布局图，也可用方向键和 Enter 确认", "Click a monitor or tile, or use arrows and Enter"),
            $"{keyword} {(gather ? "move" : "hide")}", gather ? Command.Move : Command.Toggle,
            score: 2000, pick: true);

        Result Restore() => Entry(Text("恢复所有屏幕上由插件收起的窗口", "Restore hidden windows on all monitors"),
            $"{keyword} restore  ·  " + Text("只恢复本次运行中由插件最小化的窗口", "Only windows minimized in this session"),
            $"{keyword} restore", Command.Restore, score: 400);
        Result Undo() => Entry(Text("撤销窗口集中，恢复原布局", "Undo window moves"),
            $"{keyword} undo  ·  " + Text("恢复被移动窗口的位置和大小", "Return moved windows to their original layout"),
            $"{keyword} undo", Command.Undo, score: 300);

        Result Expand(string name, string title, string syntax) => new()
        {
            Title = title, SubTitle = syntax, IcoPath = "monitor.png",
            AutoCompleteText = $"{keyword} {name}",
            Action = _ => { api?.ChangeQuery($"{keyword} {name} "); return false; }
        };
        Result Rescue() => Entry(Text("找回完全移出屏幕的窗口", "Recover off-screen windows"),
            $"{keyword} rescue  ·  " + Text("移回主屏中央，不能撤销", "Center on primary monitor, cannot be undone"),
            $"{keyword} rescue", Command.Rescue);

        if (argument.Length == 0 && verb == "rescue") return [Rescue()];
        if (argument.Length == 0 && verb is not ("send" or "swap"))
        {
            if (verb == "restore") return [Restore()];
            if (verb == "undo") return [Undo()];
            if (verb is not ("move" or "hide"))
            {
                var menu = new List<Result>();
                if ("hide".StartsWith(verb, StringComparison.Ordinal)) menu.Add(Picker(false));
                if ("move".StartsWith(verb, StringComparison.Ordinal)) menu.Add(Picker(true));
                if ("send".StartsWith(verb, StringComparison.Ordinal))
                    menu.Add(Expand("send", Text("移动上一个活动窗口", "Move the previous active window"), $"{keyword} send <N>"));
                if ("swap".StartsWith(verb, StringComparison.Ordinal))
                    menu.Add(Expand("swap", Text("交换两块屏幕的窗口", "Swap windows between monitors"), $"{keyword} swap <A> <B>"));
                if ("rescue".StartsWith(verb, StringComparison.Ordinal)) menu.Add(Rescue());
                if ("restore".StartsWith(verb, StringComparison.Ordinal)) menu.Add(Restore());
                if ("undo".StartsWith(verb, StringComparison.Ordinal)) menu.Add(Undo());
                if (menu.Count != 0) return menu;
            }
        }

        if (verb == "hide" && argument.Equals("all", StringComparison.OrdinalIgnoreCase))
            return [Entry(Text("显示所有屏幕的桌面", "Show the desktop on all monitors"),
                Text($"用 {keyword} restore 恢复窗口", $"Restore with {keyword} restore"),
                $"{hide} all", Command.All)];

        bool move = verb == "move";
        if (!move && verb is not ("hide" or "send" or "swap"))
            return [new Result
            {
                Title = Text("请选择窗口操作", "Choose a window action"),
                SubTitle = $"{keyword} hide  ·  {keyword} move  ·  {keyword} restore  ·  {keyword} undo",
                IcoPath = "monitor.png",
                Action = _ => false
            }];

        var screens = windows.Monitors();
        var results = new List<Result>();
        var numbers = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (verb == "swap" || move && numbers.Length == 2)
        {
            foreach (var a in screens)
            foreach (var b in screens)
            {
                if (a == b || numbers.Length > 2 || numbers.Length == 0 && a.Number > b.Number ||
                    numbers.Length > 0 && numbers[0] != a.Number.ToString(CultureInfo.InvariantCulture) ||
                    numbers.Length == 2 && numbers[1] != b.Number.ToString(CultureInfo.InvariantCulture)) continue;
                string cmd = $"{keyword} {verb} {a.Number} {b.Number}";
                string title = move
                    ? Text($"将 {a.Number} 号屏的窗口移到 {b.Number} 号屏", $"Move windows from monitor {a.Number} to {b.Number}")
                    : Text($"交换 {a.Number} 和 {b.Number} 号屏的窗口", $"Swap windows on monitors {a.Number} and {b.Number}");
                results.Add(Entry(title, $"{cmd}  ·  {keyword} undo", cmd, move ? Command.Move : Command.Swap,
                    b.Device, source: a.Device));
            }
        }
        else if (verb == "send")
        {
            var active = windows.ActiveWindow;
            foreach (var screen in screens.OrderByDescending(s => s.AtCursor))
            {
                if (argument.Length != 0 && argument != screen.Number.ToString(CultureInfo.InvariantCulture)) continue;
                string cmd = $"{keyword} send {screen.Number}";
                results.Add(Entry(Text($"将上一个活动窗口移到 {screen.Number} 号屏", $"Move previous active window to monitor {screen.Number}"),
                    $"{cmd}  ·  {screen.Width} × {screen.Height}", cmd, Command.Send, screen.Device, active: active));
            }
        }
        else
        {
            if (argument.Length == 0 && screens.Length > 0)
                results.Add(Picker(move));

            foreach (var screen in screens.OrderByDescending(s => s.AtCursor))
            {
                if (argument.Length != 0 && argument != screen.Number.ToString(CultureInfo.InvariantCulture))
                    continue;

                var prefix = move ? $"{keyword} move" : hide;
                var cmd = $"{prefix} {screen.Number}";
                var info = $"{cmd}  ·  {screen.Width} × {screen.Height}";
                if (screen.Primary) info += Text("  ·  主屏", "  ·  Primary");
                if (screen.AtCursor) info += Text("  ·  鼠标所在屏幕", "  ·  Cursor");
                bool restore = !move && desktop.HasSession(screen.Device);
                var title = move
                    ? Text($"将其他屏幕的窗口集中到 {screen.Number} 号屏", $"Gather windows on monitor {screen.Number}")
                    : restore
                        ? Text($"恢复 {screen.Number} 号屏的窗口", $"Restore windows on monitor {screen.Number}")
                        : Text($"收起 {screen.Number} 号屏的窗口", $"Hide windows on monitor {screen.Number}");
                info += move ? Text($"  ·  {keyword} undo 可还原", $"  ·  {keyword} undo to restore")
                    : restore ? Text("  ·  仅恢复插件收起的窗口", "  ·  Only windows minimized by this plugin")
                              : Text("  ·  再次执行可恢复", "  ·  Run again to restore");
                results.Add(Entry(title, info, cmd, move ? Command.Move : Command.Toggle,
                    screen.Device, screen.AtCursor ? 1000 : 500 - screen.Number));
            }
        }

        if (results.Count == 0)
        {
            string available = string.Join(", ", screens.Select(s => s.Number));
            results.Add(new Result
            {
                Title = Text($"可用屏幕编号：{available}", $"Available monitors: {available}"),
                SubTitle = verb switch
                {
                    "swap" => $"{keyword} swap <A> <B>",
                    "move" => $"{keyword} move <N>  ·  {keyword} move <A> <B>",
                    _ => $"{keyword} {verb} <N>"
                },
                IcoPath = "monitor.png",
                Action = _ => false
            });
        }
        return results;
    }

    private Result Entry(string title, string subtitle, string completion, Command command,
        string? device = null, int score = 500, bool pick = false, string? source = null, WindowId? active = null) => new()
    {
        Title = title,
        SubTitle = subtitle,
        IcoPath = "monitor.png",
        AutoCompleteText = completion,
        RecordKey = completion,
        AddSelectedCount = false,
        Score = score,
        AsyncAction = _ => new ValueTask<bool>(RunAsync(command, device, source, active, pick))
    };

    private async Task<bool> RunAsync(Command command, string? device, string? source, WindowId? active, bool pick = false)
    {
        try
        {
            var target = device;
            if (pick)
            {
                var screens = windows.Monitors();
                if (screens.Length == 0) return false;
                target = await choose(screens, command == Command.Move);
                if (target == null) return true;
                if (!MonitorLayout.Unchanged(screens, windows.Monitors()))
                {
                    api?.ShowMsgError(Text("显示器布局已变化，请重新选择", "Monitor layout changed. Please select again."));
                    return false;
                }
            }
            var result = await Task.Run(() => desktop.Execute(command, target, source, active));
            if (result.Missing)
                api?.ShowMsgError(Text("屏幕已断开，请重新搜索", "Monitor disconnected. Search again."));
            else if (command == Command.Undo && result.Failed > 0)
                api?.ShowMsgError(Text($"仍有 {result.Failed} 个窗口待还原", $"{result.Failed} window(s) still pending"),
                    Text("请确认原屏幕已连接、窗口未最小化，再重试", "Reconnect the original monitor and unminimize the windows, then retry."));
            else if (result.Failed > 0)
                api?.ShowMsgError(Text($"有 {result.Failed} 个窗口未能切换", $"Could not switch {result.Failed} window(s)"));
            else if (result.Skipped > 0)
                api?.ShowMsg(Text($"已移动 {result.Changed} 个窗口，已保护 {result.Skipped} 个窗口",
                    $"Moved {result.Changed}, protected {result.Skipped} window(s)"));
            else if (command == Command.Send && result.Changed == 0)
                api?.ShowMsg(Text("没有可移动的活动窗口，或窗口已在目标屏幕", "No eligible active window, or already on that monitor"));
            else if (result.Changed == 0)
                api?.ShowMsg(Text("没有需要切换的窗口", "No eligible windows"));
            else if (command is Command.Move or Command.Send or Command.Swap or Command.Rescue)
                api?.ShowMsg(Text($"已移动 {result.Changed} 个窗口", $"Moved {result.Changed} window(s)"));
            else if (command == Command.Undo)
                api?.ShowMsg(Text($"已还原 {result.Changed} 个窗口", $"Restored {result.Changed} window(s)"));
            return !result.Missing;
        }
        catch (Exception e)
        {
            api?.LogError(nameof(Main), e.ToString());
            api?.ShowMsgError(Text("未能切换桌面", "Could not switch the desktop"));
            return false;
        }
    }
}
