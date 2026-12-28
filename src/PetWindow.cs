using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Screen = System.Windows.Forms.Screen;
using CursorPoint = System.Windows.Forms.Cursor;
using PixelPoint = System.Drawing.Point;
using static Flow.Launcher.Plugin.MonitorManager.Main;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class PetWindow : Window
{
    internal event Action? ManageProtection;
    internal event Action? CustomizeMenu;
    internal MonitorPreview Preview { get; } = new();
    private readonly PetSettings settings;
    private readonly IDesktop windows;
    private readonly Func<string, bool> hidden;
    private readonly Func<Command, string?, string?, WindowId?, Task<bool>> execute;
    private readonly Action save, disable;
    private readonly Canvas canvas = new();
    private readonly PixelCat cat = new();
    private readonly DispatcherTimer blink = new(), idle = new();
    private nint hwnd;
    private PixelPoint anchor, press, original;
    private bool dragging, expanded, busy;
    private WindowId? active;
    private MonitorInfo[] screens = [];
    private const int Center = 180;

    public PetWindow(PetSettings settings, IDesktop windows, Func<string, bool> hidden,
        Func<Command, string?, string?, WindowId?, Task<bool>> execute, Action save, Action disable)
    {
        this.settings = settings;
        this.windows = windows;
        this.hidden = hidden;
        this.execute = execute;
        this.save = save;
        this.disable = disable;
        Title = "Monitor Manager · Pixel Cat";
        Style = null;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.Transparent;
        AllowsTransparency = Topmost = true;
        ShowActivated = ShowInTaskbar = Focusable = false;
        Width = Height = Center * 2;
        Content = canvas;
        cat.Cursor = Cursors.Hand;
        cat.ToolTip = Text("单击打开菜单 · 拖动换位置 · 右键设置", "Click for menu · Drag to move · Right-click for settings");
        cat.MouseLeftButtonDown += (_, _) =>
        {
            press = CursorPoint.Position;
            original = anchor;
            dragging = false;
            cat.CaptureMouse();
        };
        cat.MouseMove += (_, e) =>
        {
            if (!cat.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
            var p = CursorPoint.Position;
            int dx = p.X - press.X, dy = p.Y - press.Y;
            if (!dragging && Math.Abs(dx) + Math.Abs(dy) < 6) return;
            if (!dragging) Collapse();
            dragging = true;
            anchor = new(original.X + dx, original.Y + dy);
            Position();
        };
        cat.MouseLeftButtonUp += (_, _) =>
        {
            if (!cat.IsMouseCaptured) return;
            cat.ReleaseMouseCapture();
            if (dragging)
            {
                settings.X = anchor.X;
                settings.Y = anchor.Y;
                save();
            }
            else if (expanded) Collapse();
            else if (!busy)
            {
                OpenMenu();
            }
        };
        cat.MouseRightButtonUp += (_, _) =>
        {
            if (busy) return;
            OpenSettings();
        };
        SourceInitialized += (_, _) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            const int exStyle = -20, noActivate = 0x08000000, toolWindow = 0x80;
            SetWindowLongW(hwnd, exStyle, GetWindowLongW(hwnd, exStyle) | noActivate | toolWindow);
            Home();
        };
        Loaded += (_, _) =>
        {
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
            blink.Interval = TimeSpan.FromSeconds(5);
            blink.Start();
            Position();
        };
        Closed += (_, _) =>
        {
            Preview.Clear();
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            blink.Stop();
            idle.Stop();
            hwnd = 0;
        };
        blink.Tick += (_, _) =>
        {
            cat.Blink = !cat.Blink;
            cat.InvalidateVisual();
            blink.Interval = TimeSpan.FromMilliseconds(cat.Blink ? 150 : 5000);
        };
        idle.Interval = TimeSpan.FromSeconds(10);
        idle.Tick += (_, _) => Collapse();
        MouseMove += (_, _) => { if (expanded) RestartIdle(); };
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(Position);
    }

    private void DisplayChanged(object? sender, EventArgs args) => Dispatcher.InvokeAsync(Home);

    internal void Home()
    {
        var area = (Screen.PrimaryScreen ?? Screen.AllScreens[0]).WorkingArea;
        anchor = settings.X is int x && settings.Y is int y ? new(x, y) : new(area.Right - 96, area.Bottom - 88);
        Collapse();
    }

    private void Position()
    {
        if (hwnd == 0) return;
        var area = Screen.FromPoint(anchor).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int half = (int)Math.Round(Center * dpi);
        int margin = expanded ? half : (int)Math.Ceiling(38 * dpi);
        static int Clamp(int value, int start, int size, int margin) =>
            size < margin * 2 ? start + size / 2 : Math.Clamp(value, start + margin, start + size - margin);
        var center = new PixelPoint(Clamp(anchor.X, area.X, area.Width, margin),
            Clamp(anchor.Y, area.Y, area.Height, margin));
        if (!expanded) anchor = center;
        // Move in physical pixels without activation, resizing or changing Z order.
        SetWindowPos(hwnd, 0, center.X - half, center.Y - half, 0, 0, 0x15);
    }

    private void Add(FrameworkElement item, double x = Center, double y = Center)
    {
        Canvas.SetLeft(item, x - item.Width / 2);
        Canvas.SetTop(item, y - item.Height / 2);
        canvas.Children.Add(item);
    }

    internal void Collapse()
    {
        Preview.Clear();
        expanded = false;
        ToolTipService.SetIsEnabled(cat, true);
        idle.Stop();
        // Keep the cat in the tree during a captured drag.
        for (int i = canvas.Children.Count - 1; i >= 0; i--)
            if (canvas.Children[i] != cat) canvas.Children.RemoveAt(i);
        if (!canvas.Children.Contains(cat)) Add(cat);
        Position();
    }

    private void RestartIdle()
    {
        idle.Stop();
        idle.Start();
    }

    private static readonly Brush Night = Frozen(30, 32, 53), Accent = Frozen(119, 240, 210),
        Tile = Frozen(53, 57, 84), Hover = Frozen(73, 83, 115);

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private void Ring(string label)
    {
        Preview.Clear();
        expanded = true;
        ToolTipService.SetIsEnabled(cat, false);
        RestartIdle();
        canvas.Children.Clear();
        var disk = new Ellipse { Width = 338, Height = 338, Fill = Night, Stroke = Tile, StrokeThickness = 2 };
        disk.MouseLeftButtonUp += (_, _) => Collapse();
        Add(disk);
        Add(cat);
        Add(new TextBlock
        {
            Width = 144, Height = 22, Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = Accent, TextAlignment = TextAlignment.Center, IsHitTestVisible = false
        }, Center, Center + 36);
        Position();
    }

    internal sealed class TileButton(Action click) : Border
    {
        internal void Invoke() => click();
    }

    internal static TileButton MakeTile(string icon, string text, Action click)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 19, Foreground = Accent, TextAlignment = TextAlignment.Center });
        panel.Children.Add(new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0), TextAlignment = TextAlignment.Center });
        return new TileButton(click) { Width = 80, Height = 60, Background = Tile, CornerRadius = new CornerRadius(21),
            Child = panel, Cursor = Cursors.Hand };
    }

    private void Chip(string icon, string text, Action click, PreviewMark[]? marks = null)
    {
        var tile = MakeTile(icon, text, click);
        tile.MouseEnter += (_, _) =>
        {
            tile.Background = Hover;
            if (marks == null || !expanded || !canvas.Children.Contains(tile)) return;
            if (!MonitorLayout.Unchanged(screens, windows.Monitors()))
            {
                Collapse();
                return;
            }
            try { Preview.Show(marks, CursorPoint.Position.Y); }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                Collapse();
            }
        };
        tile.MouseLeave += (_, _) =>
        {
            tile.Background = Tile;
            if (marks != null && canvas.Children.Contains(tile)) Preview.Clear();
        };
        tile.MouseLeftButtonDown += (_, e) => { e.Handled = true; tile.CaptureMouse(); };
        tile.MouseLeftButtonUp += (_, e) =>
        {
            if (!tile.IsMouseCaptured) return;
            var point = e.GetPosition(tile);
            tile.ReleaseMouseCapture();
            e.Handled = true;
            if (new Rect(tile.RenderSize).Contains(point)) tile.Invoke();
        };
        canvas.Children.Add(tile);
    }

    private void ArrangeChips(double startAngle = 0) => ArrangeRing(canvas, startAngle);

    internal static void ArrangeRing(Canvas canvas, double startAngle = 0)
    {
        var tiles = canvas.Children.OfType<TileButton>().ToArray();
        const double radius = 120;
        for (int i = 0; i < tiles.Length; i++)
        {
            double angle = startAngle + Math.Tau * i / tiles.Length;
            var tile = tiles[i];
            Canvas.SetLeft(tile, Center + radius * Math.Sin(angle) - tile.Width / 2);
            Canvas.SetTop(tile, Center - radius * Math.Cos(angle) - tile.Height / 2);
        }
    }

    internal void OpenSettings()
    {
        Ring(Text("设置", "Settings"));
        Chip("\uE80F", Text("重置位置", "Reset"), () =>
        {
            settings.X = settings.Y = null;
            Home();
            save();
        });
        Chip("\uEA18", Text("保护名单", "Protection"), () =>
        {
            Collapse();
            ManageProtection?.Invoke();
        });
        Chip("\uED1A", Text("隐藏桌宠", "Hide cat"), disable);
        Chip("\uECA5", Text("自定义布局", "Layout"), () =>
        {
            Collapse();
            CustomizeMenu?.Invoke();
        });
        ArrangeChips();
    }

    internal void OpenMenu()
    {
        active = windows.ActiveWindow;
        screens = windows.Monitors();
        Menu();
    }

    private void Menu()
    {
        Ring(Text("点击收起", "Click to close"));
        foreach (var item in PetShortcut.Resolve(settings.LeftMenu))
        {
            if (item.Target != null)
            {
                var target = item.Target.Find(screens);
                var source = item.Source?.Find(screens);
                if (target == null || item.Source != null && source == null)
                {
                    var missing = target == null ? item.Target : item.Source!;
                    Chip(item.Icon, Text($"屏 {missing.Number} 离线", $"{missing.Number} offline"), Collapse);
                    continue;
                }
                bool restore = item.Command == Command.Toggle && hidden(target.Device);
                var label = item.Command == Command.Toggle
                    ? (restore ? Text("恢复", "Restore") : Text("收起", "Hide")) + $" {target.Number}"
                    : item.Label;
                Chip(item.Icon, label, () =>
                {
                    if (!MonitorLayout.Unchanged(screens, windows.Monitors())) { Collapse(); return; }
                    Run(item.Command, target.Device, source?.Device);
                }, MonitorPreview.Plan(item.Command, target, source, false, restore));
                continue;
            }
            Chip(item.Icon, item.Label, () =>
            {
                if (item.Command is Command.Toggle or Command.Send or Command.Move or Command.Swap)
                    Choose(item.Command, transfer: item.Transfer);
                else Run(item.Command);
            });
        }
        ArrangeChips();
    }

    private void Choose(Command cmd, MonitorInfo? from = null, bool transfer = false, int page = 0)
    {
        bool first = from == null && (cmd == Command.Swap || transfer);
        var list = screens.Where(m => m != from).ToArray();
        if (cmd == Command.Swap && screens.Length == 2)
        {
            from = screens[0];
            first = false;
            list = [screens[1]];
        }
        string prompt = first ? Text("选择来源", "From") :
            from != null ? $"{from.Number} {(cmd == Command.Swap ? "↔" : "→")} ?" :
            cmd == Command.Toggle ? Text("选择屏幕", "Monitor") : Text("移到哪一屏", "Destination");
        Ring((first && list.Length < 2) || list.Length == 0 ? Text("需要更多屏幕", "Need displays") : prompt);
        Chip("\uE72B", Text("返回", "Back"), Menu);
        if (first && list.Length < 2)
        {
            ArrangeChips(Math.PI);
            return;
        }
        const int pageSize = 5;
        foreach (var monitor in list.Skip(page * pageSize).Take(pageSize))
        {
            bool restore = cmd == Command.Toggle && hidden(monitor.Device);
            string label = cmd == Command.Toggle
                ? restore ? Text("恢复", "Restore") : Text("收起", "Hide")
                : cmd == Command.Swap && !first ? Text("交换", "Swap") : Text("屏幕", "Screen");
            Chip("\uE7F4", $"{label} {monitor.Number}", () =>
            {
                if (first) Choose(cmd, monitor, transfer);
                else Run(cmd, monitor.Device, from?.Device);
            }, MonitorPreview.Plan(cmd, monitor, from, first, restore));
        }
        if (cmd == Command.Toggle)
            Chip("\uE8A9", Text("全部收起", "Hide all"), () => Run(Command.All));
        if (list.Length > pageSize)
            Chip("\uE72A", Text("下一页", "Next"), () =>
                Choose(cmd, from, transfer, (page + 1) * pageSize >= list.Length ? 0 : page + 1));
        ArrangeChips(Math.PI); // Keep Back at six o’clock on every page.
    }

    private async void Run(Command cmd, string? target = null, string? source = null)
    {
        if (busy) return;
        Collapse();
        busy = true;
        try { await execute(cmd, target, source, cmd == Command.Send ? active : null); }
        finally { busy = false; }
    }

    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(nint hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
}
