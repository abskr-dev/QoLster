using System.Windows.Shell;
partial class Launcher
{
    const string CloseIcon = "M 5.5,5.5 L 14.5,14.5 M 14.5,5.5 L 5.5,14.5";
    static bool frameless; // メイン画面のタイトルバーを隠しているとき、ほかの画面も同じ見た目にする。
    static bool running;   // メイン画面が動いている間だけ、メッセージを自前の画面で出せる。

    // 見出し。メイン画面の中では「戻る」、別ウィンドウでは「閉じる」を付ける。
    static UIElement Head(string title, Action close, bool back)
    {
        var head = new DockPanel { Margin = new Thickness(back ? -4 : 4, 0, 0, 8), MinHeight = 32 };
        Attach(head, back ? Tool(BackIcon, "戻る（Esc）", close) : Tool(CloseIcon, "閉じる（Esc）", close), back ? Dock.Left : Dock.Right);
        head.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(back ? 8 : 0, 0, 0, 0) });
        return head;
    }
    // メイン画面の一覧と同じ枠。
    static Border Panel(UIElement child)
    {
        var panel = new Border { Child = child, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(4) };
        panel.SetResourceReference(Border.BackgroundProperty, "Surface");
        panel.SetResourceReference(Border.BorderBrushProperty, "Line");
        return panel;
    }
    static StackPanel Bottom(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var b in buttons)
            row.Children.Add(b);
        return row;
    }
    // 別ウィンドウの共通の外枠。root には見出し・枠・ボタンを入れる。
    static Window Host(Window owner, string title, double width, DockPanel root)
    {
        root.Margin = new Thickness(12, 10, 12, 10);
        var w = new Window { Title = title, Width = width, MaxHeight = SystemParameters.WorkArea.Height * .88, SizeToContent = SizeToContent.Height, FontSize = 13, FontFamily = new FontFamily("Yu Gothic UI"), UseLayoutRounding = true, ShowInTaskbar = owner == null, Topmost = owner == null, Content = root };
        w.WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        if (owner != null)
            w.Owner = owner;
        if (frameless)
        {
            w.WindowStyle = WindowStyle.None;
            w.ResizeMode = ResizeMode.NoResize;
            WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            root.Children.Insert(0, Head(title, w.Close, false));
            DockPanel.SetDock(root.Children[0], Dock.Top);
            Outline(w);
            w.MouseLeftButtonDown += (_, e) => DragBy(w, e);
        }
        Skin(w);
        return w;
    }
    // メイン画面と重なっても輪郭がわかるように縁を付ける。Windows 11 では角丸に沿う Windows の縁に色を付ける。
    static void Outline(Window w)
    {
        if (Environment.OSVersion.Version.Build < 22000)
        {
            w.BorderThickness = new Thickness(1);
            w.SetResourceReference(BorderBrushProperty, "Scroll");
            return;
        }
        w.SourceInitialized += (_, _) =>
        {
            var c = ((SolidColorBrush)Application.Current.Resources["Scroll"]).Color;
            int color = c.R | c.G << 8 | c.B << 16;
            DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 34, ref color, 4);
        };
    }
    // 押したボタンの番号を返す。最後のボタンは Esc や × と同じ扱い。
    static int Message(string title, string text, params string[] labels)
    {
        var owner = Application.Current.Windows.Cast<Window>().Where(x => x.IsVisible).OrderByDescending(x => x.IsActive).ThenByDescending(x => x.Owner != null).FirstOrDefault();
        int result = labels.Length - 1;
        var root = new DockPanel();
        Window w = null;
        var buttons = labels.Select((label, i) => Btn(label, () => { result = i; w.Close(); })).ToArray();
        buttons[0].IsDefault = true;
        buttons[0].SetResourceReference(StyleProperty, "Primary");
        buttons[^1].IsCancel = true;
        Attach(root, Bottom(buttons), Dock.Bottom);
        root.Children.Add(Panel(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(10, 8, 8, 8) } }));
        w = Host(owner, title, text.Length > 200 ? 480 : 420, root);
        w.Loaded += (_, _) => buttons[0].Focus();
        w.ShowDialog();
        return result;
    }
    static void Notice(string text, string title = "お知らせ")
    {
        if (running)
            Message(title, text, "閉じる");
        else
            MessageBox.Show(text, ProductInfo.Name);
    }
    static bool Ask(string s) => running ? Message("確認", s, "はい", "いいえ") == 0 : MessageBox.Show(s, ProductInfo.Name, MessageBoxButton.YesNo) == MessageBoxResult.Yes;
    static void Warn(Exception ex)
    {
        if (ex is Cancelled)
            return;
        DiagnosticsLog.Write(DiagnosticsLog.Event.Error, ex);
        if (running)
            Message("確認してください", ex.Message, "閉じる");
        else
            MessageBox.Show(ex.Message, ProductInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
    }
    void Missing(Entry item, string path)
    {
        var root = new DockPanel();
        Window w = null;
        var close = Btn("閉じる", () => w.Close());
        close.IsCancel = true;
        Attach(root, Bottom(close), Dock.Bottom);
        var body = new StackPanel { Margin = new Thickness(8, 6, 6, 4) };
        body.Children.Add(new TextBlock { Text = item.Key, FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(3, 0, 3, 2) });
        var place = new TextBlock { Text = path, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(3, 0, 3, 8) };
        place.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        body.Children.Add(place);
        var actions = new WrapPanel();
        actions.Children.Add(Btn("登録を修正", () => { w.Close(); Edit(item); }));
        actions.Children.Add(Btn("代わりのファイルを選択", () => { var file = new Microsoft.Win32.OpenFileDialog(); if (file.ShowDialog() == true) { w.Close(); Change(d => d.Items.First(i => i.Id == item.Id).Target = file.FileName, item.Id); } }));
        actions.Children.Add(Btn("親フォルダーを開く", () => OpenDir(Path.GetDirectoryName(path))));
        actions.Children.Add(Btn("登録を削除", () => { w.Close(); Delete(new Row(null, item, 0, false)); }));
        body.Children.Add(actions);
        root.Children.Add(Panel(body));
        w = Host(this, "リンク先が見つかりません", 480, root);
        w.ShowDialog();
    }
}
