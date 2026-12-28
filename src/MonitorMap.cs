using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using static Flow.Launcher.Plugin.MonitorManager.Main;

namespace Flow.Launcher.Plugin.MonitorManager;

// Draw the same hit-testable map on every display, including a single remotely visible display.
internal sealed class MonitorMap(MonitorLayout layout, int physical, bool move) : FrameworkElement
{
    private Rect[] tiles = [];

    internal int Target(Point p) => MonitorLayout.Hit(tiles, p, physical);

    private static SolidColorBrush Brush(uint rgb, byte opacity = 255) =>
        new(Color.FromArgb(opacity, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 10) return;
        var accent = Brush(0x6DE4D0);
        var ink = Brush(0x10272C);
        var muted = Brush(0xB9C5D5);
        var selected = layout.Screens[layout.Selected];
        bool here = physical == layout.Selected;
        dc.DrawRectangle(Brush(0x071120, here ? (byte)50 : (byte)95), null, new Rect(0, 0, w, h));
        if (here)
            dc.DrawRectangle(null, new Pen(accent, 6), new Rect(3, 3, w - 6, h - 6));

        // Keep the center of the physical screen clear for cross-monitor pointing.
        var scale = Math.Min(1, Math.Min(w / 550, h / 460));
        var cx = w / 2;
        var cy = Math.Min(h * 0.71, h - 169 * scale);
        var card = new Rect(cx - 248 * scale, cy - 146 * scale, 496 * scale, 292 * scale);
        dc.DrawRoundedRectangle(Brush(0x060B13, 55), null,
            new Rect(card.X - 4, card.Y + 3, card.Width + 8, card.Height + 5), 23, 23);
        dc.DrawRoundedRectangle(Brush(0x141E2C), new Pen(Brush(0x425064), 1), card, 19, 19);

        void Label(string text, double x, double y, double size, Brush color, bool bold = false)
        {
            var font = new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),
                FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            var line = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                font, Math.Max(1, size * scale), color, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(line, new Point(x - line.Width / 2, y - line.Height / 2));
        }

        var local = layout.Screens[physical].Number;
        double badge = Math.Min(78, h * .12);
        dc.DrawRoundedRectangle(here ? accent : Brush(0x141E2C), null,
            new Rect(cx - 68 * scale, badge - 20 * scale, 136 * scale, 40 * scale), 20, 20);
        Label(Text($"本屏  {local}", $"This screen  {local}"), cx, badge, 16, here ? ink : Brushes.White, true);

        string heading = move
            ? Text($"集中窗口到 {selected.Number} 号屏", $"Gather windows on monitor {selected.Number}")
            : Text($"收起或恢复 {selected.Number} 号屏的窗口", $"Hide or restore windows on monitor {selected.Number}");
        Label(heading, cx, cy - 111 * scale, 21, Brushes.White, true);
        var details = $"{selected.Width} × {selected.Height}" + (selected.Primary ? Text("   ·   主屏", "   ·   Primary") : "");
        Label(details, cx, cy - 82 * scale, 14, muted);

        tiles = layout.Tiles(new Rect(cx - 219 * scale, cy - 55 * scale, 438 * scale, 116 * scale));
        for (int i = 0; i < tiles.Length; i++)
        {
            var box = tiles[i];
            var gap = Math.Min(4 * scale, Math.Min(box.Width, box.Height) * .1);
            box.Inflate(-gap, -gap);
            bool active = i == layout.Selected;
            dc.DrawRoundedRectangle(active ? accent : Brush(0x26364A),
                new Pen(active ? accent : Brush(0x56677C), 1.5), box, 8, 8);
            double size = Math.Min(32, Math.Min(box.Width, box.Height) * .48 / scale);
            Label(layout.Screens[i].Number.ToString(), box.X + box.Width / 2, box.Y + box.Height / 2,
                size, active ? ink : Brushes.White, true);
        }

        Label(Text("点击屏幕或上方编号选择", "Click a screen or a numbered tile"), cx,
            cy + 89 * scale, 15, Brushes.White, true);
        Label(Text("方向键 / Tab  切换     Enter  确认     Esc / 右键  取消",
            "Arrows / Tab   Select      Enter   Confirm      Esc / right-click   Cancel"),
            cx, cy + 117 * scale, 13, muted);
    }
}
