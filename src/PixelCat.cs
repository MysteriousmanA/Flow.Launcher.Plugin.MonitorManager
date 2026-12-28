using System.Windows;
using System.Windows.Media;

namespace Flow.Launcher.Plugin.MonitorManager;

internal sealed class PixelCat : FrameworkElement
{
    private static readonly string[] Sprite =
    [
        "    ##         ##       ",
        "   #oo#       #oo#      ",
        "   #opo#######opo#      ",
        "   #opooobobooopo#      ",
        "   #ooooobobooooo#      ",
        "  #ooooooooooooooo#     ",
        "  #oowwooooooowwoo#     ",
        "  #ooeeoowwwooeeoo#  ## ",
        "  #ooeeowwwwwoeeoo# #ww#",
        "  #oppwwwpwwwwwppo# #ww#",
        "   #wwww#w#wwwwww#  #oo#",
        "    ##wwwwwwwww##  #ooo#",
        "    #tttttyttttt#  #bo# ",
        "    #ooowwywwooo###boo# ",
        "    #boowwwwwoob#oooo#  ",
        "    #ooowwwwwoooboo##   ",
        "   #wwww#www#wwww##     ",
        "   ###############      "
    ];

    internal bool Blink { get; set; }

    public PixelCat()
    {
        Width = 72;
        Height = 60;
        SetValue(RenderOptions.EdgeModeProperty, EdgeMode.Aliased);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        for (int y = 0; y < Sprite.Length; y++)
        for (int x = 0; x < Sprite[y].Length; x++)
        {
            var brush = Sprite[y][x] switch
            {
                '#' => Ink, 'e' => Blink && y == 7 ? Fur : Ink,
                'o' => Fur, 'b' => Stripe, 'w' => Cream, 'p' => Pink,
                't' => Mint, 'y' => Gold, _ => null
            };
            if (brush != null) dc.DrawRectangle(brush, null, new Rect(x * 3, y * 3 + 3, 3, 3));
        }
    }

    private static SolidColorBrush Paint(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static readonly Brush Ink = Paint(46, 32, 49), Fur = Paint(255, 174, 84),
        Stripe = Paint(219, 102, 47), Cream = Paint(255, 248, 224), Pink = Paint(255, 126, 126),
        Mint = Paint(44, 196, 173), Gold = Paint(255, 226, 84);
}
