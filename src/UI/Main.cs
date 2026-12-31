global using System.Windows.Threading;
global using System.Windows.Interop;
global using System.Windows.Media.Imaging;
global using System.Runtime.InteropServices;

partial class Launcher : Window
{
    const string Links = "links.yaml", Settings = "settings.yaml";
    static readonly string AppTitle = $"{ProductInfo.Name} {ProductInfo.Version}";
    string raw, prefs;
    Options opt;
    Catalog data;
    HashSet<string> closed = new();
    TextBox query = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
    TextBlock prompt = new() { Text = "キーワードで検索", IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) };
    TextBlock empty = new() { IsHitTestVisible = false, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24) };
    ListView list = new() { FocusVisualStyle = null, SelectionMode = SelectionMode.Single, AllowDrop = true, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(12, 0, 12, 0) };
    TextBlock status = new() { TextAlignment = TextAlignment.Right, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    F.NotifyIcon tray;
    DispatcherTimer monitor = new() { Interval = TimeSpan.FromMilliseconds(850) };
    readonly DockPanel home = new();
    StackPanel enterHint, placeHint;
    // 検索欄が @ で始まるときは、リンクではなく置いてある場所を開く。日本語入力中の ＠ も同じに扱う。
    bool Placing => query.Text.TrimStart() is ['@' or '＠', ..];
    bool quitting, editing, testing;
    (DateTime, long) lastStamp;
    Row Current => (list.SelectedItem as ListViewItem)?.Tag as Row;
    [STAThread]
    static void Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
#if DEBUG
        if (args is ["--test-update",var oldZip,var newZip,var result])
        {
            CheckUpdates(oldZip,newZip,result);
            return;
        }
        if (args.Contains("--test"))
        {
            Tests.Run();
            return;
        }
#endif
        if (args is ["--apply-update", var parent, var count] && int.TryParse(parent,out int pid) && int.TryParse(count,out int keep))
        {
            ApplyUpdate(pid,keep);
            return;
        }
        var files = args.SkipWhile(x => x != "--add").Skip(1).ToArray();
        using var mutex = new System.Threading.Mutex(true, @"Local\QoLster", out bool first);
        if (!first)
        {
            if (files.Length > 0)
            {
                Try(() => SendFiles(files));
                return;
            }
            MessageBox.Show("起動済みです。トレイから開いてください。");
            return;
        }
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var initial = new Options();
            bool firstRun = args.Length == 0 && DataLocation.IsNew(HomeDir);
            bool startup = false;
            if (firstRun && !Welcome(initial: initial, startupChoice: value => startup = value)) return;
            Directory.SetCurrentDirectory(Directory.CreateDirectory(DataLocation.Resolve(HomeDir)).FullName);
            bool setup = firstRun && !SettingsFile.HasBackup(Directory.GetCurrentDirectory()) && !File.Exists(Settings) && !File.Exists(Links);
            if (setup) Store.Write(Settings, initial, null);
            if (firstRun && startup) Try(() => SetStartup(true));
            DiagnosticsLog.Configure(SettingsFile.Enabled(Store.Raw(Settings)));
            DiagnosticsLog.Write(DiagnosticsLog.Event.Start);
            app.ShutdownMode = ShutdownMode.OnLastWindowClose;
            app.DispatcherUnhandledException += (_, e) => { Warn(e.Exception); e.Handled = true; };
            var main = new Launcher();
            app.MainWindow = main;
            main.SaveOnSessionEnd(app);
            bool silent = args.Contains("--startup");
            void Start()
            {
                main.StartResident(silent);
                main.Receive(files);
                main.UpdateStartup(args);
                if (setup) main.Dispatcher.InvokeAsync(() => main.RegisterWindowsApps(true), DispatcherPriority.ContextIdle);
            }
            if (silent)
            {
                // Run(main) は暗黙に Show する。ログオン時は HWND だけ作成する。
                app.Startup += (_, _) => Start();
                app.Run();
            }
            else
            {
                main.Loaded += OnFirstLoad;
                void OnFirstLoad(object sender, RoutedEventArgs e)
                {
                    main.Loaded -= OnFirstLoad;
                    Start();
                }
                app.Run(main);
            }
        }
        catch (Exception ex)
        {
            if (args is ["--updated", var token] && Guid.TryParseExact(token,"N",out _))
            {
                DiagnosticsLog.Write(DiagnosticsLog.Event.UpdateFailure, ex);
                Environment.ExitCode = 1;
                try { File.WriteAllText(Path.Combine(HomeDir,StagePrefix+token,"startup-error.txt"),ex.GetBaseException().Message); }
                catch (Exception writeError) { Debug.WriteLine(writeError); }
            }
            else Warn(ex);
        }
        finally
        {
            DiagnosticsLog.Write(DiagnosticsLog.Event.Exit);
        }
    }
    static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) { Warn(e); }
    }
    static Button Btn(string text, Action act)
    {
        var b = new Button { Content = text, Margin = new Thickness(3) };
        b.Click += (_, _) => Try(act);
        return b;
    }
    static void Add(ItemsControl menu, string title, Action action)
    {
        var parts = title.Split("   ");
        var m = new MenuItem { Header = parts[0], InputGestureText = parts.ElementAtOrDefault(1) ?? "" };
        m.Click += (_, _) => Try(action);
        menu.Items.Add(m);
    }
    static void Attach(DockPanel p, UIElement c, Dock side)
    {
        DockPanel.SetDock(c, side);
        p.Children.Add(c);
    }
    Launcher(bool test = false)
    {
        testing = test;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        opt = SettingsFile.Load(Settings, out prefs, () => !testing && MessageBox.Show(
            "設定を読み込めず、正常な控えもありません。元のファイルを退避し、初期設定で起動しますか？",
            ProductInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes,
            out var recovered);
        DiagnosticsLog.Configure(opt.Diagnostics);
        if (recovered) DiagnosticsLog.Write(DiagnosticsLog.Event.SettingsRecovered);
        data = SettingsFile.LoadLinks(Links, out raw, out var linksRecovered);
        if (recovered || linksRecovered)
        {
            var subject = recovered && linksRecovered ? "設定とリンク" : recovered ? "設定" : "リンク";
            ContentRendered += (_, _) => status.Text = subject + "を復旧しました。";
        }
        ResetFolders();
        LoadUsage();
        Title = AppTitle;
        FontFamily = new FontFamily("Yu Gothic UI");
        FontSize = 13;
        LoadTheme();
        ApplyTheme();
        Skin(this);
        // 行の位置を画素にそろえる。小数の位置だと、動かしたあとに文字がぼやける。
        UseLayoutRounding = true;
        MinWidth = 245;
        MinHeight = 175;
        Place(this, opt.Geometry);
        SourceInitialized += (_, _) => PositionLauncher();
        ApplyFrame();
        MouseLeftButtonDown += (_, e) => DragBy(this, e);
        PreviewMouseLeftButtonDown += PressButton;
        StateChanged += (_, _) => FitFrame();
        var panel = home;
        Content = new Grid { ClipToBounds = true, Children = { wallLayer, home } };
        windowPoll.Tick += (_,_)=>PollWindows();
        home.IsVisibleChanged += (_,_)=> RefreshRunningMarks();
        StateChanged += (_,_)=>RefreshRunningMarks();
        IsVisibleChanged += (_, _) => Topmost = IsVisible && opt.KeepOnTop;
        SetupMedia();
        var menu = MotionMenu();
        var menuBindings = new Dictionary<string, MenuItem>();
        void Bound(string id, string title, Action callback)
        {
            Add(menu, title, callback);
            menuBindings[id] = (MenuItem)menu.Items[menu.Items.Count - 1];
        }
        Bound("group", "新規グループ", () => Group(null));
        Add(menu, "アプリの一括登録…", RegisterWindowsApps);
        Bound("editor", "一覧編集", EditAll);
        Add(menu, "選択中のWebアイコンを取得", () => Manual(Current?.Item));
        Bound("preferences", "設定", Preferences);
        Bound("reload", "再読込", Reload);
        Add(menu, "設定・リンクをエクスポート…", ExportData);
        Add(menu, "設定・リンクをインポート…", ImportData);
        Add(menu, "更新を確認", () => CheckUpdate());
        Add(menu, "ZIP から更新…", () => ChooseUpdate(false));
        Add(menu, "以前のバージョンに戻す…", () => ChooseUpdate(true));
        Bound("help", "ヘルプ", Help);
        Add(menu, "隠す   Esc", Dismiss);
        Bound("quit", "終了", Quit);
        var top = new DockPanel { Margin = new Thickness(12, 10, 12, 10) };
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
        var groupButton = Tool(AddIcon, "新規グループ", () => Group(null));
        var editorButton = Tool(EditIcon, "一覧編集", EditAll);
        var settingsButton = Tool(SettingsIcon, "設定", Preferences);
        tools.Children.Add(groupButton);
        tools.Children.Add(editorButton);
        tools.Children.Add(settingsButton);
        Button more = null;
        more = Tool(MoreIcon, "その他の操作", () => { menu.PlacementTarget = more; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.IsOpen = true; });
        ((System.Windows.Shapes.Path)more.Content).StrokeThickness = 2.6;
        tools.Children.Add(more);
        Attach(top, tools, Dock.Right);
        var box = new DockPanel { Margin = new Thickness(12, 0, 10, 0) };
        var glass = Glyph(SearchIcon);
        glass.Margin = new Thickness(0, 0, 8, 0);
        Attach(box, glass, Dock.Left);
        var entry = new Grid();
        entry.Children.Add(prompt);
        entry.Children.Add(query);
        box.Children.Add(entry);
        var search = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1, 1, 1, 2), MinHeight = 42, Child = box };
        search.SetResourceReference(Border.BackgroundProperty, "Surface");
        search.SetResourceReference(Border.BorderBrushProperty, "Line");
        search.IsKeyboardFocusWithinChanged += (_, _) => search.SetResourceReference(Border.BorderBrushProperty, search.IsKeyboardFocusWithin ? "Accent" : "Line");
        top.Children.Add(search);
        Attach(panel, top, Dock.Top);
        prompt.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        empty.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        status.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var bottom = new DockPanel { Margin = new Thickness(16, 9, 16, 10) };
        var hints = new StackPanel { Orientation = Orientation.Horizontal };
        hints.Children.Add(enterHint = Hint("Enter", "開く"));
        hints.Children.Add(placeHint = Hint("@", "場所を開く"));
        var editHint = Hint("", "編集");
        hints.Children.Add(editHint);
        updateKeyLabels = () =>
        {
            foreach (var (id, entryItem) in menuBindings) entryItem.InputGestureText = Shortcut(id);
            groupButton.ToolTip = "新規グループ（" + Shortcut("group") + "）";
            editorButton.ToolTip = "一覧編集（" + Shortcut("editor") + "）";
            settingsButton.ToolTip = "設定（" + Shortcut("preferences") + "）";
            ((TextBlock)((Border)editHint.Children[0]).Child).Text = Shortcut("edit");
        };
        updateKeyLabels();
        Attach(bottom, hints, Dock.Left);
        bottom.Children.Add(status);
        dropBanner.Child = dropHint;
        var footer = new Grid();
        footer.Children.Add(bottom);
        footer.Children.Add(dropBanner);
        Attach(panel, footer, Dock.Bottom);
        // 幅が狭いときは検索欄を優先する。隠れた操作は「その他」から使える。
        SizeChanged += (_, _) =>
        {
            for (int i = 0; i < 3; i++)
                tools.Children[i].Visibility = ActualWidth < 400 ? Visibility.Collapsed : Visibility.Visible;
            hints.Visibility = ActualWidth < 460 ? Visibility.Collapsed : Visibility.Visible;
        };
        var body = new Grid();
        body.Children.Add(list);
        defaultLayout = list.ItemsPanel;
        body.Children.Add(empty);
        panel.Children.Add(body);
        query.TextChanged += (_, _) => Render();
        query.PreviewKeyDown += (_, e) => { if (e.Key == Key.Down || e.Key == Key.Up) { MoveFocus(e.Key == Key.Down ? 1 : -1); e.Handled = true; } };
        list.PreviewTextInput += (_, e) => { if (e.Text is "@" or "＠" && Current?.Item != null) { LocationOf(); } else if (e.Text.Length > 0 && !char.IsControl(e.Text[0])) { query.Focus(); query.SelectedText = e.Text; query.CaretIndex = query.Text.Length; } e.Handled = true; };
        list.ContextMenuOpening += (_, e) => { list.ContextMenu = Popup(Current); };
        list.ContextMenu = new ContextMenu();
        list.PreviewMouseRightButtonDown += (_, e) => { list.SelectedItem = Under(e.OriginalSource); };
        list.MouseDoubleClick += (_, e) => { if (e.ChangedButton == MouseButton.Left && Under(e.OriginalSource) != null) OpenSelected(); };
        list.PreviewMouseLeftButtonDown += (_, e) => { dragPoint = e.GetPosition(list); dragRow = opt.LockMainOrder ? null : Under(e.OriginalSource)?.Tag as Row; };
        list.MouseMove += (_, e) => { if (!opt.LockMainOrder && e.LeftButton == MouseButtonState.Pressed && dragRow != null && (e.GetPosition(list) - dragPoint).Length > 6) { var r = dragRow; dragRow = null; try { DragDrop.DoDragDrop(list, r, DragDropEffects.Move); } finally { ClearDrop(); } } };
        foreach (var control in new Control[] { list, query })
        {
            control.AllowDrop = true;
            control.PreviewDragEnter += PreviewTarget;
            control.PreviewDragOver += PreviewTarget;
            control.PreviewDragLeave += (_, _) => ClearDrop();
            control.PreviewDrop += DropOn;
        }
        PreviewKeyDown += Keys;
        PreviewMouseWheel += (_, e) => { if (Keyboard.Modifiers == ModifierKeys.Control && pages.Count == 0) { opt.FontSize = Math.Clamp(opt.FontSize + Math.Sign(e.Delta), 8, 24); Render(Current?.Id); e.Handled = true; } };
        Closing += (_, e) => { if (!quitting) { e.Cancel = true; if (pages.Count > 0) pages[^1].Close(); else Dismiss(); } };
        if (test)
            return;
        SourceInitialized += (_, _) => { InitializeHotkey(); };
        monitor.Tick += (_, _) => { if (!Busy) try { var info = new FileInfo(Links); var stamp = (info.LastWriteTimeUtc, info.Exists ? info.Length : -1); if (stamp != lastStamp) { if (Store.Raw(Links) != raw) Reload(); lastStamp = stamp; } } catch (Exception ex) { status.Text = ex.Message; } };
    }
    void StartResident(bool silent)
    {
        if (silent)
            new WindowInteropHelper(this).EnsureHandle();
        if (!testing)
        {
            running = true;
            Tray();

            monitor.Start();
            Listen();
        }
        Render();
        if (silent) return;
        Float();
        query.Focus();
        if (File.Exists(StartupFile) && !StartupState())
            status.Text = "自動起動は別の登録です。設定から確認してください。";
    }

    void Place(Window w, string geo)
    {
        var m = Regex.Match(geo, @"^(\d+)x(\d+)([+-]\d+)?([+-]\d+)?");
        var a = SystemParameters.WorkArea;
        w.Width = Math.Min(a.Width, m.Success ? int.Parse(m.Groups[1].Value) : 480);
        w.Height = Math.Min(a.Height, m.Success ? int.Parse(m.Groups[2].Value) : 320);
        if (w != this)
        {
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            return;
        }
        Left = a.Left + (a.Width - Width) / 2;
        Top = a.Top + (a.Height - Height) / 2;
        if (opt.RememberPosition && m.Groups[4].Success)
        {
            double x = int.Parse(m.Groups[3].Value), y = int.Parse(m.Groups[4].Value);
            if (x + Width > SystemParameters.VirtualScreenLeft && x < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth && y >= SystemParameters.VirtualScreenTop && y < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 30)
            {
                Left = x;
                Top = y;
            }
        }
    }
    void ResetFolders() => closed = data.Groups.Where(g => !g.Expanded).Select(g => g.Id).ToHashSet();
    void Reload()
    {
        var text = Store.Raw(Links) ?? throw new Exception("links.yaml がありません。");
        var d = Store.Read<Catalog>(text);
        SettingsFile.Remember(Links, text);
        data = d;
        raw = text;
        previousChange = null;
        ResetFolders();
        Render(Current?.Id);
    }
    void Save(Catalog d, string select = null)
    {
        d.Check();
        var text = Store.Write(Links, d, raw, protectLinks: true);
        raw = text;
        data = d;
        previousChange = null;
        Render(select);
    }
    // 外部で変更された内容を別名で残してから上書きし、その控えの名前を返す。
    string Overwrite(Catalog d)
    {
        string prior = raw, current = Store.Raw(Links), backup = null;
        if (current != null)
            File.WriteAllText(backup = $"{Links}.external-{DateTime.Now:yyyyMMdd-HHmmssfff}", current);
        raw = current;
        try { Save(d); }
        catch { raw = prior; throw; }
        return backup;
    }
    void Change(Action<Catalog> edit, string select = null)
    {
        var copy = Store.Clone(data);
        edit(copy);
        SaveChange(copy, select);
    }
    void SaveChange(Catalog copy, string select)
    {
        var before = (data, Current?.Id);
        Save(copy, select);
        previousChange = before;
    }
    ListViewItem Under(object src) => src is DependencyObject obj ? ItemsControl.ContainerFromElement(list, obj) as ListViewItem : null;

    void Render(string select = null)
    {
        try { RenderList(select); }
        catch (Exception ex) { DiagnosticsLog.Write(DiagnosticsLog.Event.Rendering, ex); throw; }
    }
    void RenderList(string select)
    {
        list.FontSize = opt.FontSize * 1.25;
        query.FontSize = prompt.FontSize = list.FontSize + 1;
        prompt.Visibility = query.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        var previous = OldPositions();
        previousHighlight = null;
        list.Items.Clear();
        runningMarks.Clear();
        var tiles = data.Groups.Where(g=>g.IconView).Select(g=>g.Id).ToHashSet();
        bool mixed = query.Text.Trim().Length==0 && tiles.Count>0;
        list.ItemsPanel = mixed ? tileLayout : defaultLayout;
        // 行の高さ（文字サイズに対する倍率）と、上下の余白。
        var (height, gap) = opt.RowSpacing switch { "tight" => (1.7, 0), "narrow" => (2.2, 1), "wide" => (3.4, 4), _ => (2.8, 3) };
        bool placing = Placing;
        var term = placing ? query.Text.Trim()[1..].Trim() : query.Text.Trim();
        ((TextBlock)enterHint.Children[1]).Text = placing ? "場所を開く" : "開く";
        placeHint.Visibility = placing ? Visibility.Collapsed : Visibility.Visible;
        foreach (var r in data.Rows(opt, term, closed, used, placing ? x => Kind(x.Target) == "file" : null))
        {
            bool tile = mixed && r.Item != null && tiles.Contains(r.Parent);
            var image = new Image { Width = opt.FontSize * 1.55, Height = opt.FontSize * 1.55, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var panel = new DockPanel { Margin = new Thickness(r.Depth * 22, 0, 0, 0), Tag = image };
            if (r.Group != null)
            {
                AddLabel(panel,r.Group);
                var arrow = new Border { Width = image.Width, Margin = image.Margin, Background = Brushes.Transparent, Child = new System.Windows.Shapes.Path { Data = Geometry.Parse(r.Open ? "M 0,0 L 4.5,4.5 L 9,0" : "M 0,0 L 4.5,4.5 L 0,9"), StrokeThickness = 1.6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                ((System.Windows.Shapes.Path)arrow.Child).SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Muted");
                arrow.MouseLeftButtonDown += (_, e) => { e.Handled = true; Toggle(r); };
                Attach(panel, arrow, Dock.Left);
            }
            else
            {
                if (tile)
                {
                    panel.Margin = new Thickness(0);
                    image.Width = image.Height = opt.FontSize * 3.2;
                    image.Margin = new Thickness(0);
                }
                var iconBox = IconBox(image,r.Item);
                iconBox.Margin = tile ? new Thickness(0,5,0,7) : new Thickness(0);
                Attach(panel,iconBox,tile ? Dock.Top : Dock.Left);
            }
            var word = new TextBlock { Text = r.Keyword, FontSize = list.FontSize * .87, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 2, 0), MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
            word.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            var keyword = r.Keyword;
            int start = term.Length == 0 ? -1 : keyword.IndexOf(term, opt.CaseSensitiveSearch ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            if (start >= 0)
            {
                word.Inlines.Clear();
                word.Inlines.Add(keyword[..start]);
                var match = new System.Windows.Documents.Run(keyword.Substring(start, term.Length)) { FontWeight = FontWeights.Bold };
                match.SetResourceReference(System.Windows.Documents.TextElement.BackgroundProperty, "Soft");
                match.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Ink");
                word.Inlines.Add(match);
                word.Inlines.Add(keyword[(start + term.Length)..]);
            }
            if (!tile) Attach(panel, word, Dock.Right);
            panel.Children.Add(new TextBlock { Text = r.Name, TextAlignment = tile ? TextAlignment.Center : TextAlignment.Left, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = r.Group == null ? FontWeights.Normal : FontWeights.SemiBold });
            ListViewItem li = tile ? new TileItem() : new ListViewItem();
            if (tile) li.SetResourceReference(StyleProperty, typeof(ListViewItem));
            li.Tag = r;
            li.Content = panel;
            li.MinHeight = opt.FontSize*height;
            li.Padding = tile ? new Thickness(5,6,5,8) : new Thickness(10,gap,10,gap);
            li.ToolTip = opt.ShowTips ? r.Item?.Target : null;
            RowEffects(li, image, r);
            list.Items.Add(li);
            if (r.Id == select)
                li.IsSelected = true;
            if (r.Item != null && !testing)
                Decorate(li, image, r.Item);
        }
        if (term != "" && list.SelectedItem == null)
        {
            var found = list.Items.Cast<ListViewItem>().Where(v => ((Row)v.Tag).Item != null).ToList();
            var best = Catalog.Best(found.Select(v => ((Row)v.Tag).Item), opt, term, used);
            list.SelectedItem = found.FirstOrDefault(v => ((Row)v.Tag).Item == best);
        }
        if (list.SelectedItem != null)
            list.ScrollIntoView(list.SelectedItem);
        status.Text = $"{list.Items.Cast<ListViewItem>().Count(v => ((Row)v.Tag).Item != null)} 件";
        RefreshRunningMarks();
        AnimateRows(previous);
        empty.Text = list.Items.Count > 0 ? "" : placing ? $"「{term}」で始まるファイル・フォルダーはありません" : term != "" ? $"「{term}」に一致するリンクはありません" : "ファイルやURLをここにドロップするか、Ctrl+V で登録できます";
    }
    void MoveFocus(int step)
    {
        if (list.Items.Count == 0)
            return;
        list.SelectedIndex = Math.Clamp(list.SelectedIndex + step, 0, list.Items.Count - 1);
        ((ListViewItem)list.SelectedItem).Focus();
        list.ScrollIntoView(list.SelectedItem);
    }
    void Toggle(Row r)
    {
        if (!closed.Add(r.Id))
            closed.Remove(r.Id);
        Render(r.Id);
    }
    void OpenSelected()
    {
        if (Current is { } r)
        {
            if (r.Group != null)
                Toggle(r);
            else if (Placing)
                LocationOf();
            else
                Launch(r.Item);
        }
    }
    // 次に起動したときの大きさ。サイズを記憶しない場合は、設定で決めた大きさのまま。
    (int, int) StartSize()
    {
        var m = Regex.Match(opt.Geometry, @"^(\d+)x(\d+)");
        if (m.Success && (!opt.RememberSize || RestoreBounds.IsEmpty))
            return (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        return ((int)Math.Round(RestoreBounds.Width), (int)Math.Round(RestoreBounds.Height));
    }
    string Geo(int w, int h) => $"{w}x{h}" + (RestoreBounds.IsEmpty ? "" : $"{RestoreBounds.X:+0;-0;+0}{RestoreBounds.Y:+0;-0;+0}");
    void Resize(int w, int h)
    {
        WindowState = WindowState.Normal;
        Width = w;
        Height = h;
        // 広げた結果、画面の外にはみ出さないようにする。
        Left = Math.Max(SystemParameters.VirtualScreenLeft, Math.Min(Left, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - w));
        Top = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(Top, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - h));
    }
    void Dismiss()
    {
        dismissals++;
        ClearDrop();
        Hide();
        if (query.Text != "")
            query.Clear();
        else if (opt.SortMode is "frequent" or "recent")
            Render();
        list.SelectedIndex = -1;
    }
    void Reveal()
    {
        bool hidden = !IsVisible || WindowState == WindowState.Minimized;
        if (hidden && (opt.AppearanceMode == "system" || opt.AccentColor == "system"))
            ApplyTheme();
        if (hidden)
            Float();
        Show();
        WindowState = WindowState.Normal;
        PositionLauncher();
        base.Activate();
        FocusPage();
    }

    void SaveSession()
    {
        if (!RestoreBounds.IsEmpty && (opt.RememberPosition || opt.RememberSize))
        {
            var (w, h) = StartSize();
            opt.Geometry = Geo(w, h);
        }
        prefs = Store.Write(Settings, opt, prefs);
        if (opt.PreserveGroupExpansion)
            Change(d => d.Groups.ForEach(g => g.Expanded = !closed.Contains(g.Id)));
    }
    // サインアウトやシャットダウンでは QuitCore を通らない。終了を妨げないよう、失敗しても確認画面は出さない。
    void SaveOnSessionEnd(Application app) => app.SessionEnding += (_, _) =>
    {
        if (quitting) return;
        try { SaveSession(); }
        catch (Exception e) { DiagnosticsLog.Write(DiagnosticsLog.Event.Error, e); }
    };
    void Quit() => QuitCore(null);
    void QuitCore(Action beforeClose)
    {
        if (editing || !IsEnabled)
            return;
        try
        {
            SaveSession();
        }
        catch (Exception e) { if (!Ask(e.Message + "\n保存せず終了しますか？")) return; }
        beforeClose?.Invoke();
        quitting = true;
        running = false;
        monitor.Stop();
        tray?.Dispose();
        UnregisterHotKey(handle, 1);
        Close();
    }
}














