using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Flow.Launcher.Plugin.MonitorManager.Main;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class MenuLayoutWindow : Window
{
    private readonly List<PetShortcut> order;
    private readonly PetShortcut[] available;
    private readonly MonitorInfo[] monitors;
    private readonly MonitorPreview highlight = new();
    private readonly HashSet<PetShortcut> selected;
    private readonly StackPanel rows = new();
    private readonly Canvas preview = new() { Width = 360, Height = 360, IsHitTestVisible = false };
    private readonly TextBlock status = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Button apply = MakeButton(Text("保存", "Save"));
    private readonly Brush Mint = new SolidColorBrush(Color.FromRgb(119, 240, 210));

    internal MenuLayoutWindow(string[]? saved, Func<string[], bool> save, MonitorInfo[]? screens = null)
    {
        var initial = PetShortcut.Resolve(saved);
        monitors = screens ?? [];
        available = PetShortcut.Available(monitors).ToArray();
        order = initial.Union(available).ToList();
        Closed += (_, _) => highlight.Clear();
        Deactivated += (_, _) => highlight.Clear();
        selected = initial.ToHashSet();
        Title = Text("自定义左键菜单", "Customize left-click menu");
        Style = null;
        Background = new SolidColorBrush(Color.FromRgb(30, 32, 53));
        Foreground = Brushes.White;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = 694;
        Height = 560;
        MinWidth = 535;
        MinHeight = 380;
        var root = new DockPanel { Margin = new Thickness(22, 18, 22, 18) };
        Content = root;
        var title = new TextBlock
        {
            Text = Text("左键快捷功能", "Left-click shortcuts"),
            FontWeight = FontWeights.SemiBold, FontSize = 20
        };
        DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(title);
        var hint = new TextBlock
        {
            Text = Text("勾选 1～8 项，用箭头调整顺时针顺序。带编号的按钮可直接操作指定屏幕，悬停预览目标。",
                "Select 1–8 shortcuts and reorder clockwise. Numbered shortcuts act directly. Hover to preview."),
            Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 14)
        };
        DockPanel.SetDock(hint, Dock.Top);
        root.Children.Add(hint);
        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        var reset = MakeButton(Text("恢复默认", "Reset"));
        var cancel = MakeButton(Text("取消", "Cancel"));
        DockPanel.SetDock(reset, Dock.Left);
        footer.Children.Add(reset);
        foreach (var button in new[] { apply, cancel })
        {
            DockPanel.SetDock(button, Dock.Right);
            footer.Children.Add(button);
        }
        status.Margin = new Thickness(14, 0, 0, 0);
        footer.Children.Add(status);
        var scroll = new ScrollViewer
        {
            Content = rows, Width = 258, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(scroll, Dock.Left);
        root.Children.Add(scroll);
        root.Children.Add(new Viewbox { Child = preview, Stretch = Stretch.Uniform, Margin = new Thickness(10, 0, 0, 0) });
        reset.Click += (_, _) =>
        {
            order.Clear();
            order.AddRange(available);
            selected.Clear();
            selected.UnionWith(PetShortcut.All);
            RefreshRows();
        };
        cancel.Click += (_, _) => Close();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        apply.Click += (_, _) =>
        {
            if (selected.Count is 0 or > PetShortcut.Limit) return;
            if (save(order.Where(selected.Contains).Select(item => item.Id).ToArray())) Close();
            else status.Text = Text("保存失败，请重试", "Save failed, retry");
        };
        RefreshRows();
    }

    private static Button MakeButton(string text) => new()
    {
        Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(4, 0, 0, 0)
    };

    private void RefreshRows()
    {
        highlight.Clear();
        rows.Children.Clear();
        foreach (var item in order)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            foreach (int direction in new[] { 1, -1 })
            {
                var arrow = MakeButton(direction == 1 ? "↓" : "↑");
                arrow.ToolTip = direction == 1 ? Text("下移", "Move down") : Text("上移", "Move up");
                arrow.Padding = new Thickness(8, 4, 8, 4);
                int index = order.IndexOf(item);
                int next = index + direction;
                while (next >= 0 && next < order.Count && !selected.Contains(order[next])) next += direction;
                arrow.IsEnabled = selected.Contains(item) && next >= 0 && next < order.Count;
                arrow.Click += (_, _) =>
                {
                    (order[index], order[next]) = (order[next], order[index]);
                    RefreshRows();
                };
                DockPanel.SetDock(arrow, Dock.Right);
                row.Children.Add(arrow);
            }
            var target = item.Target?.Find(monitors);
            var source = item.Source?.Find(monitors);
            bool offline = item.Target != null && target == null || item.Source != null && source == null;
            if (target != null && !offline)
            {
                row.MouseEnter += (_, _) =>
                {
                    if (!IsActive || !MonitorLayout.Unchanged(monitors, new WindowsDesktop().Monitors())) return;
                    try
                    {
                        highlight.Show(MonitorPreview.Plan(item.Command, target, source, false, false),
                            System.Windows.Forms.Cursor.Position.Y);
                    }
                    catch (Exception ex) { System.Diagnostics.Trace.TraceError(ex.ToString()); }
                };
                row.MouseLeave += (_, _) => highlight.Clear();
            }
            var box = new CheckBox
            {
                IsChecked = selected.Contains(item), VerticalAlignment = VerticalAlignment.Center,
                Content = new TextBlock
                {
                    Text = item.Label + (offline ? Text(" (离线)", " (offline)") : ""),
                    Foreground = offline ? Brushes.Orange : item.Target != null ? Mint : Brushes.White, FontSize = 14
                }
            };
            box.Click += (_, _) =>
            {
                if (box.IsChecked == true) selected.Add(item);
                else selected.Remove(item);
                RefreshRows();
            };
            row.Children.Add(box);
            rows.Children.Add(row);
        }
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        apply.IsEnabled = selected.Count is > 0 and <= PetShortcut.Limit;
        status.Foreground = apply.IsEnabled ? Mint : Brushes.Orange;
        status.Text = selected.Count == 0 ? Text("请至少选择一项", "Select at least one") :
            selected.Count > PetShortcut.Limit ? Text($"请取消 {selected.Count - PetShortcut.Limit} 项", $"Remove {selected.Count - PetShortcut.Limit}") :
            Text($"已选 {selected.Count} / {PetShortcut.Limit} 项", $"{selected.Count} / {PetShortcut.Limit} selected");
        preview.Children.Clear();
        var disk = new Border
        {
            Width = 338, Height = 338, CornerRadius = new CornerRadius(169),
            BorderBrush = new SolidColorBrush(Color.FromRgb(66, 73, 102)), BorderThickness = new Thickness(2),
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new PixelCat { HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = Text("布局预览", "Preview"), TextAlignment = TextAlignment.Center, Foreground = Mint }
                }
            }
        };
        Canvas.SetLeft(disk, 11);
        Canvas.SetTop(disk, 11);
        preview.Children.Add(disk);
        foreach (var item in order.Where(selected.Contains).Take(PetShortcut.Limit))
            preview.Children.Add(PetWindow.MakeTile(item.Icon, item.Label, () => { }));
        PetWindow.ArrangeRing(preview);
    }
}
