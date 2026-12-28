using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Flow.Launcher.Plugin.MonitorManager;

public sealed class Main : IPlugin
{
    private readonly IDesktop windows;
    private readonly Desktop desktop;
    private IPublicAPI? api;

    public Main() : this(new WindowsDesktop()) { }

    internal Main(IDesktop windows)
    {
        this.windows = windows;
        desktop = new Desktop(windows);
    }

    public void Init(PluginInitContext context) => api = context.API;

    private static string Text(string zh, string en) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? zh : en;

    public List<Result> Query(Query query) => Results(query.ActionKeyword, (query.Search ?? "").Trim());

    internal List<Result> Results(string keyword, string input)
    {
        if (input.Equals("restore", StringComparison.OrdinalIgnoreCase))
            return [Entry(Text("恢复所有屏幕上由插件收起的窗口", "Restore windows on all monitors"),
                Text("只恢复本次运行中由插件最小化的窗口", "Only windows minimized by this plugin in this session"),
                $"{keyword} restore", Command.Restore)];

        if (input.Equals("all", StringComparison.OrdinalIgnoreCase))
            return [Entry(Text("显示所有屏幕的桌面", "Show the desktop on all monitors"),
                Text($"用 {keyword} restore 恢复窗口", $"Restore with {keyword} restore"),
                $"{keyword} all", Command.All)];

        if (input.Equals("undo", StringComparison.OrdinalIgnoreCase))
            return [Entry(Text("撤销窗口集中，恢复原布局", "Undo window moves"),
                Text("仅还原本次运行中由插件移动的窗口", "Restore only windows moved by this plugin"),
                $"{keyword} undo", Command.Undo)];

        var move = input.Equals("move", StringComparison.OrdinalIgnoreCase)
            || input.StartsWith("move ", StringComparison.OrdinalIgnoreCase);
        if (move) input = input[4..].Trim();
        var screens = windows.Monitors();
        var results = new List<Result>();
        foreach (var screen in screens.OrderByDescending(s => s.AtCursor))
        {
            if (input.Length != 0 && input != screen.Number.ToString(CultureInfo.InvariantCulture))
                continue;

            if (move)
            {
                string cmd = $"{keyword} move {screen.Number}";
                var info = $"{cmd}  ·  {screen.Width} × {screen.Height}";
                if (screen.Primary) info += Text("  ·  主屏", "  ·  Primary");
                if (screen.AtCursor) info += Text("  ·  鼠标所在屏幕", "  ·  Cursor");
                info += Text($"  ·  {keyword} undo 可还原", $"  ·  {keyword} undo to restore");
                results.Add(Entry(Text($"将其他屏幕的窗口集中到 {screen.Number} 号屏",
                    $"Gather windows on monitor {screen.Number}"), info, cmd, Command.Move,
                    screen.Device, screen.AtCursor ? 1000 : 500 - screen.Number));
                continue;
            }

            var restore = desktop.HasSession(screen.Device);
            var number = screen.Number;
            var title = restore
                ? Text($"恢复 {number} 号屏的窗口", $"Restore windows on monitor {number}")
                : Text($"显示 {number} 号屏的桌面", $"Show desktop on monitor {number}");
            var details = $"{keyword} {number}  ·  {screen.Width} × {screen.Height}";
            if (screen.Primary) details += Text("  ·  主屏", "  ·  Primary");
            if (screen.AtCursor) details += Text("  ·  鼠标所在屏幕", "  ·  Cursor");
            details += restore ? Text("  ·  仅恢复插件收起的窗口", "  ·  Only windows minimized by this plugin")
                               : Text("  ·  再次执行可恢复", "  ·  Run again to restore");

            results.Add(Entry(title, details, $"{keyword} {number}", Command.Toggle, screen.Device,
                screen.AtCursor ? 1000 : 500 - number));
        }

        if (results.Count == 0)
        {
            string available = string.Join(", ", screens.Select(s => s.Number));
            results.Add(new Result
            {
                Title = Text($"可用屏幕编号：{available}", $"Available monitors: {available}"),
                SubTitle = $"{keyword} <N>  ·  {keyword} move <N>  ·  {keyword} undo  ·  {keyword} restore",
                IcoPath = "monitor.png",
                Action = _ => false
            });
        }
        return results;
    }

    private Result Entry(string title, string subtitle, string completion, Command command,
        string? device = null, int score = 500) => new()
    {
        Title = title,
        SubTitle = subtitle,
        IcoPath = "monitor.png",
        AutoCompleteText = completion,
        RecordKey = completion,
        AddSelectedCount = false,
        Score = score,
        AsyncAction = async _ =>
        {
            try
            {
                var result = await Task.Run(() => desktop.Execute(command, device));
                if (result.Missing)
                    api?.ShowMsgError(Text("屏幕已断开，请重新搜索", "Monitor disconnected. Search again."));
                else if (command == Command.Undo && result.Failed > 0)
                    api?.ShowMsgError(Text($"仍有 {result.Failed} 个窗口待还原", $"{result.Failed} window(s) still pending"),
                        Text("请确认原屏幕已连接、窗口未最小化，再重试", "Reconnect the original monitor and unminimize the windows, then retry."));
                else if (result.Failed > 0)
                    api?.ShowMsgError(Text($"有 {result.Failed} 个窗口未能切换", $"Could not switch {result.Failed} window(s)"));
                else if (result.Changed == 0)
                    api?.ShowMsg(Text("没有需要切换的窗口", "No eligible windows"));
                else if (command == Command.Move)
                    api?.ShowMsg(Text($"已集中 {result.Changed} 个窗口", $"Moved {result.Changed} window(s)"));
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
    };
}
