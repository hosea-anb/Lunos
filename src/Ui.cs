using System.Windows.Media.Animation;
namespace Lunos;

static class Ui
{
    public static Brush B(string key) => (Brush)Application.Current.Resources[key];
    public static Color C(string s) => (Color)ColorConverter.ConvertFromString(s);
    public static SolidColorBrush Paint(string s) => new(C(s));
    public static Color Blend(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static void Skin(Palette p)
    {
        var r = Application.Current.Resources;
        r["bg"] = Paint(p.Back);
        r["card"] = Paint(p.Surface);
        r["ink"] = Paint(p.Text);
        r["accent"] = Paint(p.Accent);
        var a = C(p.Accent);
        r["on"] = Paint(a.R * .3 + a.G * .6 + a.B * .1 > 148 ? "#101222" : "#FFFFFF");
        r["chip"] = new SolidColorBrush(Blend(C(p.Surface), C(p.Text), .085));
        r["muted"] = new SolidColorBrush(Blend(C(p.Surface), C(p.Text), .74));
        r["tint"] = new SolidColorBrush(Blend(C(p.Surface), a, .17));
    }
    public static TextBlock T(string s, double size = 14, string key = "ink", bool bold = false) => new() { Text = s, FontSize = size, Foreground = B(key), VerticalAlignment = VerticalAlignment.Center, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
    public static TextBlock I(string s, double size = 17, string key = "ink")
    {
        var t = T(s, size, key);
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        return t;
    }
    public static StackPanel Stack(bool row, params UIElement[] els)
    {
        var p = new StackPanel { Orientation = row ? Orientation.Horizontal : Orientation.Vertical };
        foreach (var e in els)
            p.Children.Add(e);
        return p;
    }
    public static StackPanel H(params UIElement[] e) => Stack(true, e);
    public static StackPanel V(params UIElement[] e) => Stack(false, e);
    public static Border Box(UIElement content, string key = "card", double pad = 14, double radius = 16) => new() { Background = B(key), Child = content, Padding = new(pad), CornerRadius = new(radius), Margin = new(0, 4, 0, 4) };
    public static DockPanel Pair(UIElement left, UIElement right)
    {
        var d = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        d.Children.Add(right);
        d.Children.Add(left);
        return d;
    }
    public static Button Btn(object title, Action action, bool active = false, string tip = null)
    {
        var b = new Button { Content = title, ToolTip = tip, VerticalAlignment = VerticalAlignment.Center };
        if (active)
        {
            b.Background = B("accent");
            b.Foreground = B("on");
            b.FontWeight = FontWeights.SemiBold;
        }
        b.Click += (_, _) => Guard(action);
        return b;
    }
    public static void Guard(Action act)
    {
        try
        {
            act();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Lunos"); }
    }
    public static void Go(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    public static bool Ask(string s) => MessageBox.Show(s, "Lunos", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    public static void Fade(UIElement e, Config c)
    {
        if (c.Motion && !c.Economy && SystemParameters.ClientAreaAnimation)
            e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(18000d / c.Speed)));
    }
    public static DispatcherTimer Every(double seconds, Action act)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        t.Tick += (_, _) => act();
        t.Start();
        return t;
    }
    public static void SaveImage(BitmapSource img, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(img));
        using var s = File.Create(path);
        encoder.Save(s);
    }
}
static class Art
{
    public static string[] Names = ["Lunar ridge", "Coral dusk", "Jade valley"];
    static Dictionary<string, BitmapSource> cache = new();
    public static BitmapSource Picture(string name)
    {
        if (cache.TryGetValue(name, out var old))
            return old;
        int n = Array.IndexOf(Names, name);
        if (n < 0)
        {
            var im = new BitmapImage();
            im.BeginInit();
            im.CacheOption = BitmapCacheOption.OnLoad;
            im.DecodePixelWidth = 2560;
            im.UriSource = new Uri(name);
            im.EndInit();
            im.Freeze();
            return im;
        }
        var colors = new[] { "#111333 #6459AC #E1AAE5 #FFF6EA #36306D #080E25", "#281733 #B65174 #FFC289 #FFF4D3 #793952 #200F28", "#071B34 #227078 #95E4BB #F0FFF6 #14545B #031922" }[n].Split().Select(C).ToArray();
        var v = new DrawingVisual();
        var rand = new Random(31 + n);
        using (var d = v.RenderOpen())
        {
            var sky = new LinearGradientBrush(colors[0], colors[2], 90);
            sky.GradientStops.Add(new(colors[1], .42));
            sky.GradientStops.Add(new(colors[2], .68));
            d.DrawRectangle(sky, null, new Rect(0, 0, 1920, 1080));
            for (int i = 0; i < 450; i++)
            {
                double r = rand.NextDouble() * 1.7;
                d.PushOpacity(.2 + rand.NextDouble() * .7);
                d.DrawEllipse(Brushes.White, null, new(rand.Next(1920), rand.Next(570)), r, r);
                d.Pop();
            }
            var center = new Point(1320, 468);
            var glow = new RadialGradientBrush(colors[3], Colors.Transparent);
            d.PushOpacity(.35);
            d.DrawEllipse(glow, null, center, 365, 365);
            d.Pop();
            d.DrawEllipse(new SolidColorBrush(colors[3]), null, center, 87, 87);
            for (int i = 0; i < 3; i++)
            {
                double x = rand.Next(400, 1700), y = rand.Next(70, 280);
                d.DrawLine(new Pen(new LinearGradientBrush(Brushes.White.Color, Colors.Transparent, 0), 2), new(x, y), new(x + 155, y - 61));
            }
            for (int layer = 0; layer < 7; layer++)
            {
                var brush = new SolidColorBrush(layer < 2 ? Blend(colors[2], colors[4], .48 + layer * .26) : Blend(colors[4], colors[5], (layer - 2) / 4d));
                var path = new StreamGeometry();
                using (var g = path.Open())
                {
                    g.BeginFigure(new(0, 1080), true, true);
                    double jitter = 0;
                    for (int x = 0; x <= 1920; x += 3)
                    {
                        jitter = jitter * .91 + rand.NextDouble() * 9 - 4.5;
                        double y = 525 + layer * 78 + Math.Sin(x * .005 + layer * 2) * 71 + Math.Sin(x * .014 + layer) * 22 + Math.Cos(x * .0026 + 3) * 78 + jitter;
                        g.LineTo(new(x, y), true, false);
                        if (layer >= 4 && rand.Next(4) == 1)
                        {
                            double h = rand.Next(12, 35) * (layer - 3);
                            for (int j = 1; j <= 4; j++)
                            {
                                g.LineTo(new(x - h * j * .045, y - h * (1 - j * .24)), true, false);
                                g.LineTo(new(x, y - h * (1.24 - j * .24)), true, false);
                                g.LineTo(new(x + h * j * .045, y - h * (1 - j * .24)), true, false);
                            }
                            g.LineTo(new(x, y), true, false);
                        }
                    }
                    g.LineTo(new(1920, 1080), true, false);
                }
                d.DrawGeometry(brush, null, path);
            }
        }
        var bmp = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(v);
        bmp.Freeze();
        return cache[name] = bmp;
    }
}
