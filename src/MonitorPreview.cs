using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using static Flow.Launcher.Plugin.MonitorManager.Main;

namespace Flow.Launcher.Plugin.MonitorManager;

internal readonly record struct PreviewMark(MonitorInfo Monitor, string Role, bool Source = false);

internal sealed class MonitorPreview
{
    private readonly List<Window> overlays = [];
    internal IReadOnlyList<Window> Overlays => overlays;

    internal static PreviewMark[] Plan(Command command, MonitorInfo hovered, MonitorInfo? from,
        bool choosingSource, bool restore)
    {
        if (choosingSource) return [new(hovered, Text("来源屏", "Source"), true)];
        if (command == Command.Toggle)
            return [new(hovered, restore ? Text("恢复窗口", "Restore") : Text("收起窗口", "Hide"))];
        if (from == null)
            return [new(hovered, command == Command.Send ? Text("单窗移入", "Send here") : Text("集中到此屏", "Gather here"))];
        bool swap = command == Command.Swap;
        return [
            new(from, swap ? Text($"与 {hovered.Number} 号屏交换", $"Swap with {hovered.Number}") :
                Text($"来源 → {hovered.Number} 号屏", $"Source → {hovered.Number}"), true),
            new(hovered, swap ? Text($"与 {from.Number} 号屏交换", $"Swap with {from.Number}") :
                Text($"目标 · 来自 {from.Number} 号屏", $"Target · From {from.Number}"))
        ];
    }

    public void Clear()
    {
        foreach (var overlay in overlays) overlay.Close();
        overlays.Clear();
    }

    public void Show(PreviewMark[] marks, int pointerY)
    {
        Clear();
        try
        {
            foreach (var mark in marks)
            {
                var screen = mark.Monitor;
                var accent = new SolidColorBrush(mark.Source ? Color.FromRgb(255, 182, 82) : Color.FromRgb(92, 242, 209));
                var ink = new SolidColorBrush(Color.FromRgb(25, 29, 48));
                var label = new StackPanel { Orientation = Orientation.Horizontal };
                label.Children.Add(new TextBlock
                {
                    Text = screen.Number.ToString(), FontSize = 42, FontWeight = FontWeights.Bold,
                    Foreground = accent, VerticalAlignment = VerticalAlignment.Center
                });
                var detail = new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                detail.Children.Add(new TextBlock
                {
                    Text = mark.Role, FontSize = 18, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold
                });
                detail.Children.Add(new TextBlock
                {
                    Text = $"{screen.Width} × {screen.Height}" + (screen.Primary ? Text("  ·  主屏", "  ·  Primary") : ""),
                    FontSize = 13, Foreground = Brushes.LightGray
                });
                label.Children.Add(detail);
                var badge = new Border
                {
                    Background = ink, BorderBrush = accent, BorderThickness = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Center, CornerRadius = new CornerRadius(16),
                    VerticalAlignment = pointerY < screen.Workspace.Top + screen.Height / 2
                        ? VerticalAlignment.Bottom : VerticalAlignment.Top,
                    Padding = new Thickness(22, 8, 22, 8), Margin = new Thickness(28), Child = label
                };
                var window = new Window
                {
                    Style = null, Title = $"Monitor Manager · Preview {screen.Number}",
                    WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                    AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false,
                    ShowActivated = false, Focusable = false, IsHitTestVisible = false, Topmost = true,
                    Width = 1, Height = 1,
                    Content = new Border { BorderBrush = accent, BorderThickness = new Thickness(7), Child = badge }
                };
                overlays.Add(window);
                var handle = new WindowInteropHelper(window).EnsureHandle();
                // A layered window needs native click-through even over opaque pixels.
                const int exStyle = -20, transparent = 0x20, toolWindow = 0x80, noActivate = 0x08000000;
                int flags = GetWindowLongW(handle, exStyle) | transparent | toolWindow | noActivate;
                if (SetWindowLongW(handle, exStyle, flags) == 0 && Marshal.GetLastWin32Error() != 0)
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                MonitorOverlay.Show(window, handle, screen);
            }
        }
        catch
        {
            Clear();
            throw;
        }
    }

    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll", SetLastError = true)] private static extern int SetWindowLongW(nint hwnd, int index, int value);
}

internal static class MonitorOverlay
{
    internal static void Show(Window window, nint handle, MonitorInfo screen)
    {
        // Move the hidden 1x1 window first so WPF adopts the destination DPI
        // before receiving the physical dimensions of the full-screen overlay.
        int x = screen.Workspace.X, y = screen.Workspace.Y;
        const uint noActivate = 0x10, noZOrder = 0x04;
        if (!SetWindowPos(handle, 0, x, y, 1, 1, noActivate | noZOrder))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        // WPF may defer its suggested DPI rectangle until the first render.
        // Reassert the physical bounds without raising the overlay or taking focus.
        window.ContentRendered += (_, _) =>
        {
            if (window.IsVisible)
                SetWindowPos(handle, 0, x, y, screen.Width, screen.Height, noActivate | noZOrder);
        };
        window.Show();
        if (!SetWindowPos(handle, -1, x, y, screen.Width, screen.Height, noActivate))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(nint hwnd, nint after,
        int x, int y, int width, int height, uint flags);
}
