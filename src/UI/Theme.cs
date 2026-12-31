using Shape = System.Windows.Shapes.Shape;

partial class Launcher
{
    const string BackIcon = "M 16,10 H 4.5 M 9.5,5 L 4.5,10 L 9.5,15";
    const string AddIcon = "M 10,4 V 16 M 4,10 H 16", EditIcon = "M 4,16 L 5,12.5 L 13,4.5 L 15.5,7 L 7.5,15 Z M 11.5,6 L 14,8.5", SettingsIcon = "M 3,6.5 H 10 M 14,6.5 H 17 M 3,13.5 H 6 M 10,13.5 H 17 M 14,6.5 A 2,2 0 1 1 10,6.5 A 2,2 0 1 1 14,6.5 M 10,13.5 A 2,2 0 1 1 6,13.5 A 2,2 0 1 1 10,13.5", MoreIcon = "M 4.5,10 H 4.6 M 10,10 H 10.1 M 15.5,10 H 15.6", SearchIcon = "M 13.5,8.5 A 5,5 0 1 1 3.5,8.5 A 5,5 0 1 1 13.5,8.5 M 12.2,12.2 L 16.5,16.5";
    static bool dark;
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    static void LoadTheme()
    {
        var all = Application.Current.Resources.MergedDictionaries;
        if (all.Count == 0)
            all.Add(new ResourceDictionary { Source = new Uri($"/{typeof(Launcher).Assembly.GetName().Name};component/src/Resources/Theme.xaml", UriKind.Relative) });
    }
    static bool SystemDark() => Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
    void ApplyTheme(Options preview=null)
    {
        ApplyPalette(preview ?? opt);
        TitleBar(this);
    }
    static void ApplyPalette(Options opt)
    {
        dark = opt.AppearanceMode == "dark" || opt.AppearanceMode == "system" && SystemDark();
        foreach (var (name, light, night) in new[]
        {
            ("Ground", "#F4F4F4", "#202124"), ("Surface", "#FFFFFF", "#2A2B2F"), ("Ink", "#1B1B1B", "#F1F1F1"), ("Muted", "#5C5C5C", "#BDBDC2"),
            ("Line", "#D5D5D5", "#4A4B51"), 
            ("Hover", "#F0F0F0", "#36373C"), ("Stripe", "#FAFAFA", "#2E2F34"), ("Scroll", "#B4B4B4", "#6A6B72"), ("Danger", "#B3261E", "#FF9A90"),
        })
        {
            Paint(name, Hex(dark ? night : light));
        }
        var (accent, on, soft) = AccentColors(opt.AccentColor, dark);
        Paint("Accent", accent);
        Paint("OnAccent", on);
        Paint("Soft", soft);
    }
    static void Paint(string name, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Application.Current.Resources[name] = brush;
    }
    // タイトルバーの色は Windows 11 だけで変わる。未対応の Windows では何もしない。
    static void TitleBar(Window w)
    {
        var h = new WindowInteropHelper(w).Handle;
        if (h == IntPtr.Zero)
            return;
        int mode = dark ? 1 : 0;
        DwmSetWindowAttribute(h, 20, ref mode, 4);
        var c = ((SolidColorBrush)Application.Current.Resources["Ground"]).Color;
        int color = c.R | c.G << 8 | c.B << 16;
        DwmSetWindowAttribute(h, 35, ref color, 4);
        int round = 2;
        DwmSetWindowAttribute(h, 33, ref round, 4);
    }
    static void Skin(Window w)
    {
        w.SetResourceReference(BackgroundProperty, "Ground");
        w.SetResourceReference(ForegroundProperty, "Ink");
        w.SourceInitialized += (_, _) => TitleBar(w);
    }
    static System.Windows.Shapes.Path Glyph(string data, double size = 20)
    {
        var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(data), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        p.SetResourceReference(Shape.StrokeProperty, "Muted");
        return p;
    }
    static Button Tool(string icon, string tip, Action act)
    {
        var b = Btn("", act);
        b.Content = Glyph(icon);
        b.SetResourceReference(StyleProperty, "Tool");
        b.ClearValue(PaddingProperty);
        b.Margin = new Thickness(2, 0, 0, 0);
        b.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        return b;
    }
    static StackPanel Hint(string key, string text)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 16, 0) };
        var cap = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 6, 0), Child = new TextBlock { Text = key } };
        cap.SetResourceReference(Border.BorderBrushProperty, "Line");
        p.Children.Add(cap);
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        p.Children.Add(label);
        return p;
    }
}
