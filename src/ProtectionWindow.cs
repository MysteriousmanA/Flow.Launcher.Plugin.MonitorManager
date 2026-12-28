using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Flow.Launcher.Plugin.MonitorManager.Main;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class ProtectionWindow : Window
{
    internal sealed record Row(string Exe, string[] Titles);
    private readonly HashSet<string> selected;
    private readonly TextBox search = new() { Padding = new Thickness(8, 5, 8, 5) };
    private readonly StackPanel list = new();
    private readonly TextBlock count = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private Row[] rows = [];

    internal static Row[] Group(IEnumerable<(string Exe, string Title)> open, HashSet<string> selected) =>
        open.GroupBy(w => w.Exe, StringComparer.OrdinalIgnoreCase)
            .Select(g => new Row(g.Key, g.Select(w => w.Title).ToArray()))
            .Concat(selected.Select(name => new Row(name, [])))
            .DistinctBy(r => r.Exe, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(r => selected.Contains(r.Exe))
            .ThenBy(r => r.Exe, StringComparer.OrdinalIgnoreCase).ToArray();

    public ProtectionWindow(string? current, Func<string, bool> save)
    {
        selected = new MoveProtection(current).Executables.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Style = null;
        Title = Text("窗口移动保护名单", "Protected processes");
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = 500;
        Height = 560;
        MinWidth = 380;
        MinHeight = 340;
        Background = new SolidColorBrush(Color.FromRgb(30, 32, 53));
        Foreground = Brushes.White;
        var root = new DockPanel { Margin = new Thickness(20) };
        Content = root;
        var head = new StackPanel();
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);
        head.Children.Add(new TextBlock
        {
            Text = Text("选择要保护的程序", "Choose apps to protect"), FontSize = 20, FontWeight = FontWeights.SemiBold
        });
        head.Children.Add(new TextBlock
        {
            Text = Text("勾选后保存，插件将跳过该程序的所有窗口，包括以后新开的窗口。取消勾选可解除保护。",
                "Save to exclude all current and future windows of checked apps from moves. Uncheck to remove protection."),
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray, Margin = new Thickness(0, 6, 0, 14)
        });
        var filters = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var refresh = MakeButton(Text("刷新", "Refresh"));
        DockPanel.SetDock(refresh, Dock.Right);
        filters.Children.Add(refresh);
        filters.Children.Add(search);
        head.Children.Add(new TextBlock { Text = Text("搜索窗口标题或进程名", "Search titles or processes"),
            Margin = new Thickness(0, 0, 0, 5), Foreground = Brushes.LightGray });
        head.Children.Add(filters);

        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        var apply = MakeButton(Text("保存", "Save"));
        var cancel = MakeButton(Text("取消", "Cancel"));
        foreach (var button in new[] { apply, cancel })
        {
            DockPanel.SetDock(button, Dock.Right);
            footer.Children.Add(button);
        }
        footer.Children.Add(count);
        scroll.Content = list;
        root.Children.Add(scroll);
        search.TextChanged += (_, _) => Render();
        refresh.Click += (_, _) => Refresh();
        cancel.Click += (_, _) => Close();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        apply.Click += (_, _) =>
        {
            if (save(string.Join(Environment.NewLine, selected.Order(StringComparer.OrdinalIgnoreCase)))) Close();
            else count.Text = Text("保存失败，请重试", "Save failed, retry");
        };
        Loaded += (_, _) => { Refresh(); search.Focus(); };
    }

    private static Button MakeButton(string text) => new()
    {
        Content = text, Padding = new Thickness(15, 6, 15, 6), Margin = new Thickness(8, 0, 0, 0)
    };

    private void Refresh()
    {
        rows = Group(WindowsDesktop.OpenWindows(), selected);
        Render();
    }

    private void UpdateCount() => count.Text = Text($"已选 {selected.Count} 个程序", $"{selected.Count} selected");

    private void Render()
    {
        list.Children.Clear();
        string term = search.Text.Trim();
        bool Match(string text) => text.Contains(term, StringComparison.OrdinalIgnoreCase);
        foreach (var row in rows.Where(r => Match(r.Exe) || r.Titles.Any(Match)))
        {
            var description = row.Titles.Length == 0 ? Text("当前未打开", "Not currently open") :
                Text($"{row.Titles.Length} 个窗口", $"{row.Titles.Length} window(s)") + "  ·  " +
                (row.Titles.FirstOrDefault(Match) ?? row.Titles[0]);
            var label = new StackPanel();
            label.Children.Add(new TextBlock { Text = row.Exe, FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis });
            label.Children.Add(new TextBlock { Text = description, Foreground = Brushes.LightGray,
                FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            var box = new CheckBox
            {
                IsChecked = selected.Contains(row.Exe), Content = label,
                VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(9, 6, 0, 6),
                ToolTip = row.Titles.Length == 0 ? row.Exe : string.Join(Environment.NewLine, row.Titles)
            };
            box.Click += (_, _) =>
            {
                if (box.IsChecked == true) selected.Add(row.Exe);
                else selected.Remove(row.Exe);
                UpdateCount();
            };
            list.Children.Add(box);
        }
        if (list.Children.Count == 0)
            list.Children.Add(new TextBlock { Text = Text("未找到匹配的窗口", "No matching windows"), Foreground = Brushes.LightGray });
        scroll.ScrollToTop();
        UpdateCount();
    }
}
