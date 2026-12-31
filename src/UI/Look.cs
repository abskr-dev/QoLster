
using System.Windows.Shell;
partial class Launcher
{
    // アクセントカラー：（ライトの色、選択行、ダークの色、選択行、ダークの色の上の文字）
    static readonly Dictionary<string, (string Light, string LightSoft, string Dark, string DarkSoft, string On)> accents = new()
    {
        ["blue"] = ("#0F5FD0", "#DFEAFB", "#8AB8FF", "#34465F", "#10203A"),
        ["green"] = ("#0F7A4D", "#DCF1E6", "#7FD3A8", "#2C4A3C", "#1B1B1B"),
        ["purple"] = ("#7446C0", "#ECE4FA", "#C3A6F5", "#453A5C", "#1B1B1B"),
        ["orange"] = ("#B4500B", "#FBE8DA", "#F5B27A", "#553F2D", "#1B1B1B"),
        ["pink"] = ("#B8326F", "#FAE2EC", "#F59BC0", "#543643", "#1B1B1B"),
    };
    static Color Hex(string s) => (Color)ColorConverter.ConvertFromString(s);
    static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    static double Contrast(Color a, Color b)
    {
        static double Part(byte v) => v / 255.0 <= .03928 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + .055) / 1.055, 2.4);
        static double Lum(Color c) => .2126 * Part(c.R) + .7152 * Part(c.G) + .0722 * Part(c.B);
        double x = Lum(a), y = Lum(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }
    // Windowsの色は薄すぎたり濃すぎたりするため、文字が読める濃さになるまで寄せる。
    static Color Readable(Color c, bool night)
    {
        var target = night ? Colors.White : Colors.Black;
        var against = night ? Hex("#2A2B2F") : Colors.White;
        for (int i = 0; i < 40 && Contrast(c, against) < (night ? 6 : 4.5); i++)
            c = Mix(c, target, .06);
        return c;
    }
    static (Color Accent, Color On, Color Soft) AccentColors(string name, bool night)
    {
        if (name == "system" && Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int v)
        {
            var c = Readable(Color.FromRgb((byte)v, (byte)(v >> 8), (byte)(v >> 16)), night);
            return (c, night ? Hex("#1B1B1B") : Colors.White, Mix(night ? Hex("#2A2B2F") : Colors.White, c, night ? .22 : .14));
        }
        var a = accents.GetValueOrDefault(name, accents["blue"]);
        return night ? (Hex(a.Dark), Hex(a.On), Hex(a.DarkSoft)) : (Hex(a.Light), Colors.White, Hex(a.LightSoft));
    }

    // タイトルバーを隠しても、影・角丸・端のドラッグでの大きさ変更は Windows のものを使う。
    void ApplyFrame()
    {
        frameless = !opt.ShowTitleBar;
        WindowChrome.SetWindowChrome(this, opt.ShowTitleBar ? null : new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6, 3, 6, 6), GlassFrameThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
        FitFrame();
    }
    // 最大化すると、タイトルバーのない画面は端が少し画面の外に出る。
    void FitFrame() => BorderThickness = new Thickness(!opt.ShowTitleBar && WindowState == WindowState.Maximized ? 7 : 0);
    // 余白のドラッグで画面を動かす。一覧や入力欄の上では動かさない。
    static void DragBy(Window w, MouseButtonEventArgs e)
    {
        if (!frameless || e.ButtonState != MouseButtonState.Pressed || w.WindowState != WindowState.Normal || e.OriginalSource is not DependencyObject o)
            return;
        for (; o != null && o != w; o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o))
            if (o is ItemsControl or ScrollViewer or TextBox or System.Windows.Controls.Primitives.ButtonBase)
                return;
        w.DragMove();
    }
    // 呼び出したときに、中身を少し下から浮き上がらせる。操作は待たせない。
    static BitmapSource ReadWallpaper(string path)
    {
        using var stream = File.OpenRead(path);
        return DecodeStream(stream);
    }

    void ApplyWallpaper(BitmapSource image)
    {
        if (image == null)
        {
            wallLayer.Background = null;
            wallLayer.Effect = null;
            list.ClearValue(Control.BackgroundProperty);
            return;
        }
        PaintBackground(new ImageBrush(image) { Stretch = Stretch.UniformToFill });
    }

    void Float()
    {
        if (Content is FrameworkElement view)
            EnterView(view, 0, 10);
    }
}

