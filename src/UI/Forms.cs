partial class Launcher
{
    // page は設定ウィンドウ内で切り替える。
    partial class Form : DockPanel
    {
        public StackPanel body = new();
        public Action commit;
        public string Title { get; }
        readonly Window owner;
        readonly Window window;
        readonly ScrollViewer scroll;
        readonly Border panel;
        public Button Confirm { get; }
        public Form(Window parent, string title, int width = 480, bool page = false, string acceptText = null)
        {
            Title = title;
            owner = parent;
            var ok = Confirm = Btn(acceptText ?? (page && ((Launcher)parent).pages.Count > 0 ? "決定" : "保存"), Accept);
            ok.IsDefault = true;
            ok.SetResourceReference(StyleProperty, "Primary");
            var cancel = Btn("キャンセル", Close);
            cancel.IsCancel = !page;
            Attach(this, Bottom(ok, cancel), Dock.Bottom);
            if (page)
            {
                Margin = new Thickness(12, 10, 12, 10);
                if (title!="設定") Attach(this, Head(title, Close, true), Dock.Top);
                SizeChanged += (_, _) => Fit();
            }
            else
            {
                window = Host(parent, title, width, this);
                window.Loaded += (_, _) => Start();
            }
            body.Margin = new Thickness(8, 6, 6, 6);
            scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FocusVisualStyle = null };
            Children.Add(panel = Panel(scroll));
            PreviewKeyDown += (_, e) => { if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; Try(Accept); } };
        }
        public void FixedHeight(double height)
        {
            window.SizeToContent = SizeToContent.Manual;
            window.Height = Math.Min(height,window.MaxHeight);
        }
        public void ScrollToStart() => scroll.ScrollToTop();
        public void Open()
        {
            if (window != null)
                window.ShowDialog();
            else
                ((Launcher)owner).OpenPage(this);
        }
        public void Accept()
        {
            commit?.Invoke();
            if (Title == "設定" && owner is Launcher app)
                app.Saved();
            Close();
        }
        public void Close()
        {
            if (window != null)
                window.Close();
            else
                ((Launcher)owner).ClosePage(this);
        }
        // 最初が文字の入力欄ならそこから入力でき、それ以外は矢印キーで画面を送れる。
        public void Start()
        {
            var box = body.Children.Count > 0 ? (body.Children[0] as DockPanel)?.Children.OfType<TextBox>().FirstOrDefault() : null;
            (box ?? main ?? scroll).Focus();
        }
        Control main;
        // 一覧を余った高さいっぱいに置き、操作ボタンは画面を送らなくても常に見えるようにする。
        public void Fill(Control list, params Button[] actions)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var b in actions)
                row.Children.Add(b);
            var area = new DockPanel();
            Attach(area, row, Dock.Bottom);
            area.Children.Add(main = list);
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = area;
            // 一覧が自分の枠を持つので、外側の枠は付けない。
            panel.BorderThickness = panel.Padding = new Thickness(0);
            panel.Background = null;
        }
        // 部品の上でホイールを回したとき、その部品で使わない分は画面を送るのに使う。
        void PassWheel(Control c, Func<int, bool> uses) => c.PreviewMouseWheel += (_, e) =>
        {
            if (uses(e.Delta))
                return;
            e.Handled = true;
            body.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
        };
        // 幅が狭いときは、項目名を入力欄の上に置く。
        void Fit()
        {
            if (Title=="設定") return;
            bool narrow = ActualWidth < 410;
            foreach (var row in Fields.OfType<DockPanel>())
                SetDock(row.Children[0], narrow ? Dock.Top : Dock.Left);
            foreach (var row in Fields.OfType<WrapPanel>())
                row.Margin = new Thickness(narrow ? 0 : (double)row.Tag, row.Margin.Top, 0, row.Margin.Bottom);
        }
        public void Line(string label, Control control)
        {
            var row = new DockPanel { Margin = new Thickness(2, 3, 2, 3) };
            Attach(row, new TextBlock { Text = label, Width = 126, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left }, Dock.Left);
            control.Padding = new Thickness(8, 4, 8, 4);
            row.Children.Add(control);
            body.Children.Add(row);
        }
        public TextBox Text(string title, string value, bool multiline = false)
        {
            var box = new TextBox { Text = value ?? "", AcceptsReturn = multiline, Height = multiline ? 95 : 32, VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden };
            if (multiline)
                PassWheel(box, delta => delta > 0 ? box.VerticalOffset > 0 : box.VerticalOffset + box.ViewportHeight < box.ExtentHeight - 1);
            Line(title, box);
            return box;
        }
        public ComboBox Choice(string title, string[] labels, int index)
        {
            var c = new ComboBox { ItemsSource = labels, SelectedIndex = Math.Max(index, 0), Height = 32 };
            // 画面を送るためのホイールで、選択が変わらないようにする。
            PassWheel(c, _ => c.IsDropDownOpen);
            Line(title, c);
            return c;
        }
        public CheckBox Flag(string label, bool value)
        {
            var c = new CheckBox { Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, IsChecked = value, Margin = new Thickness(2, 4, 2, 4) };
            System.Windows.Automation.AutomationProperties.SetName(c, label);
            body.Children.Add(c);
            return c;
        }
        // 続けて追加したボタンは、直前の入力欄にそろえて横に並べる。
        public void ActionButton(string label, Action action)
        {
            var last = body.Children.Cast<UIElement>().LastOrDefault();
            if (last is not WrapPanel row)
                body.Children.Add(row = Wrap(last is DockPanel ? 125 : 0, 2, 6));
            row.Children.Add(Btn(label, action));
        }
        public void Heading(string text) => body.Children.Add(new TextBlock { Tag = "Section", Text = text, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(2, body.Children.Count == 0 ? 0 : 14, 0, 4) });
        public void Inline(params CheckBox[] flags)
        {
            var row = Wrap(128, 0, 4);
            foreach (var c in flags)
            {
                body.Children.Remove(c);
                c.Margin = new Thickness(0, 4, 22, 4);
                row.Children.Add(c);
            }
            body.Children.Add(row);
        }
        static WrapPanel Wrap(double indent, double top, double bottom) => new() { Tag = indent, Margin = new Thickness(indent, top, 0, bottom) };
    }
    readonly List<Form> pages = new();
    Window settingsHost;
    bool Busy => list.ContextMenu?.IsOpen == true || editing || !IsEnabled || OwnedWindows.Count > 0 || pages.Count > 0;
    void OpenPage(Form page)
    {
        pages.Add(page);
        if (settingsHost != null) { ShowPage(true); return; }
        var host = settingsHost = new Window {
            Owner=this, Title="設定   •   " + AppTitle, FontFamily=FontFamily, FontSize=14,
            Width=940, Height=690, MinWidth=580, MinHeight=380,
            MaxWidth=SystemParameters.WorkArea.Width, MaxHeight=SystemParameters.WorkArea.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner, ShowInTaskbar=false, UseLayoutRounding=true
        };
        Skin(host);
        SyncMedia();
        host.Content=page;
        host.PreviewMouseLeftButtonDown+=PressButton;
        host.Loaded+=(_,_)=>{ page.Start(); EnterView(page,0,10); };
        host.Deactivated += (_, _) => StopCapture();
        host.PreviewMouseDown += (_, _) => { if (listening?.IsMouseOver == false) StopCapture(); };
        host.PreviewKeyDown+=(_,e)=>{
            if (listening != null)
            {
                e.Handled = true;
                if (!e.IsRepeat) listening.Receive(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);
                return;
            }
            if(e.Key==Key.Escape && Keyboard.FocusedElement is not ComboBox { IsDropDownOpen:true })
            { e.Handled=true; pages[^1].Close(); }
        };
        host.Closed+=(_,_)=>{
            StopCapture();
            showCallKeyState = null;
            pages.Clear();
            settingsHost=null;
            SyncMedia();
            ApplyTheme();
            FocusPage();
        };
        if(testing) { host.ShowActivated=false; host.Opacity=0; host.Show(); }
        else
        {
            host.ShowDialog();
            // 設定中に他のアプリがキーを使い始めると、画面内の警告を見ずに閉じることがある。
            if (callKeyFailed && !callKeyNoticed) BindKey();
        }
    }
    void ClosePage(Form page)
    {
        if (pages.Count==0 || pages[^1]!=page) return;
        if (pages.Count==1) { settingsHost.Close(); return; }
        pages.RemoveAt(pages.Count-1);
        ShowPage(false);
    }
    void ShowPage(bool forward)
    {
        settingsHost.Content=pages[^1];
        settingsHost.UpdateLayout();
        FocusPage();
        EnterView(pages[^1],forward ? 20 : -20,0);
    }
    void FocusPage()
    {
        if (pages.Count > 0) pages[^1].Start();
        else query.Focus();
    }
    IEnumerable<string> Destinations(string exclude) =>
        data.Groups.Where(g => exclude == null || !data.Inside(g.Id, exclude))
            .Select(g => g.Id).OrderBy(data.PathOf).Prepend(null);

    Func<string> Choose(Form f, string parent, string exclude = null, bool locked = false)
    {
        var ids = Destinations(exclude).ToArray();
        var cb = f.Choice("グループ", ids.Select(id => id == null ? "（最上位）" : data.PathOf(id)).ToArray(), Array.IndexOf(ids, parent));
        cb.IsEnabled = !locked;
        return () => locked ? parent : ids[cb.SelectedIndex];
    }
    void Group(Folder old) => Group(old, Destination());
    void Group(Folder old, string initialParent)
    {
        var f = new Form(this, old == null ? "新規グループ" : "グループを修正");
        var name = f.Text("グループ名", old?.Name);
        var appearance = GroupLook(f,old);
        var parent = Choose(f, old != null ? old.ParentId : initialParent, old?.Id, old != null && opt.LockMainOrder);
        f.commit = () =>
        {
            var g = old == null ? new Folder { Order = data.Groups.Count } : Store.Clone(old);
            g.Name = name.Text.Trim();
            g.ParentId = parent();
            appearance(g);
            Change(d => { if (old == null) d.Groups.Add(g); else d.Groups[d.Groups.FindIndex(x => x.Id == g.Id)] = g; }, g.Id);
        };
        f.Open();
    }
    static void DropText(TextBox box)
    {
        box.AllowDrop = true;
        box.PreviewDragOver += (_, e) => { e.Handled = true; e.Effects = DragDropEffects.Copy; };
        box.PreviewDrop += (_, e) => { e.Handled = true; box.Text = (e.Data.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault() ?? e.Data.GetData(DataFormats.UnicodeText) as string ?? box.Text; };
    }
    void Edit(Entry old, string target = "", string parent = null)
    {
        var f = new Form(this, old == null ? "リンクの登録" : "リンクを修正", 540);
        var name = f.Text("名称", old?.Key ?? DefaultName(target));
        var word = f.Text("キーワード", old?.Keyword);
        var path = f.Text("リンク先", old?.Target ?? target);
        DropText(path);
        f.ActionButton("ファイルを選択", () => { var dlg = new Microsoft.Win32.OpenFileDialog(); if (dlg.ShowDialog() == true) path.Text = dlg.FileName; });
        f.ActionButton("フォルダーを選択", () => { var dlg = new Microsoft.Win32.OpenFolderDialog(); if (dlg.ShowDialog() == true) path.Text = dlg.FolderName; });
        var dest = Choose(f, old == null ? parent : old.GroupId, locked: old != null && opt.LockMainOrder);
        var image = f.Text("アイコン（任意）", old?.Icon.Source);
        DropText(image);
        f.ActionButton("画像を取り込む", () => { var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "画像|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif;*.webp" }; if (dlg.ShowDialog() == true) image.Text = dlg.FileName; });
        f.ActionButton("自動アイコンに戻す", () => image.Clear());
        int rev = 0;
        string last = "";
        async void TitleLookup()
        {
            var uri = path.Text.Trim();
            int n = ++rev;
            if (old != null || !opt.AllowWebTitles || !Web(uri))
                return;
            await Task.Delay(850);
            if (n != rev || !f.IsVisible)
                return;
            try
            {
                var caption = await WebTitle(uri);
                if (f.IsVisible && n == rev && (name.Text == "" || name.Text == last))
                    name.Text = last = caption;
            }
            catch { }
        }
        path.TextChanged += (_, _) => TitleLookup();
        f.Loaded += (_, _) => TitleLookup();
        f.commit = () =>
        {
            var item = old == null ? new Entry { Order = data.Items.Count } : Store.Clone(old);
            item.Key = name.Text.Trim();
            item.Keyword = word.Text.Trim();
            item.Target = path.Text.Trim().Trim('"');
            item.GroupId = dest();
            if (item.Target != "" && item.Target != old?.Target)
                ConfirmDuplicates([item], data);
            if (image.Text == "")
                item.Icon = new();
            else if (image.Text != old?.Icon.Source)
            {
                var file = Path.GetFullPath(image.Text);
                if (Remote(file) || new FileInfo(file).Length > 16777216)
                    throw new Exception("16 MiB以内のローカル画像を指定してください。");
                var pic = Decode(File.ReadAllBytes(file));
                Directory.CreateDirectory("icons");
                string icon = Path.Combine("icons", Guid.NewGuid() + ".png");
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(pic));
                using (var stream = File.Create(icon))
                    encoder.Save(stream);
                item.Icon = new Symbol { Mode = "custom", Source = icon };
            }
            Change(d => { int index = d.Items.FindIndex(x => x.Id == item.Id); if (index < 0) d.Items.Add(item); else d.Items[index] = item; }, item.Id);
        };
        f.Open();
    }
    static int Number(TextBox box, string name, double min, double max)
    {
        if (!int.TryParse(box.Text.Normalize(System.Text.NormalizationForm.FormKC).Trim(), out int n) || n < min || n > max)
            throw new Exception($"{name}は {min:0}〜{max:0} の数字で入力してください。");
        return n;
    }
    static readonly string[] HotkeyKeys = new[] { "Space" }.Concat("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Select(c => c.ToString())).ToArray();
    void Preferences()
    {
        if (pages.Count > 0)
            return;
        var o = Store.Clone(opt);
        if (KeyBindings.Conflict(o) is string clash)
            Notice($"呼び出しキー {KeyBindings.Global(o)} が「{clash}」と重複しています。\n「キーバインド」でどちらかを変更すると、設定を保存できます。");
        var f = new Form(this, "設定", page: true);
        f.Heading("基本設定");
        bool was = StartupState();
        var startup = f.Flag("Windowsログオン時に自動起動（ショートカット）", was);
        bool shown = ExplorerMenuState();
        var explorer = f.Flag(ProductInfo.ExplorerOption, shown);
        f.Heading("検索");
        var prefix = f.Flag("先頭一致で検索", o.PrefixSearch);
        var groups = f.Flag("グループ名も検索", o.IncludeGroupNamesInSearch);
        var exact = f.Flag("大文字と小文字を区別", o.CaseSensitiveSearch);
        f.Heading("デザイン");
        var font = f.Text("文字サイズ 8〜24", o.FontSize.ToString());
        string[] gaps = ["tight", "narrow", "normal", "wide"];
        var gap = f.Choice("一覧の行間", ["最小", "狭い", "標準", "広い"], Array.IndexOf(gaps, o.RowSpacing));
        f.Heading("ウィンドウ");
        var (oldWidth, oldHeight) = StartSize();
        var width = f.Text("画面の幅", oldWidth.ToString());
        var height = f.Text("画面の高さ", oldHeight.ToString());
        var size = f.Flag("ドラッグで変えた画面サイズを次回も使う", o.RememberSize);
        f.Heading("デザイン");
        var theme = f.Choice("配色", ["システム", "ライト", "ダーク"], Array.IndexOf(new[] { "system", "light", "dark" }, o.AppearanceMode));
        string[] colors = ["blue", "green", "purple", "orange", "pink", "system"];
        var color = f.Choice("アクセントカラー", ["青", "緑", "紫", "オレンジ", "ピンク", "Windowsに合わせる"], Array.IndexOf(colors, o.AccentColor));
        f.Heading("リンク・グループ");
        string[] sorts = ["manual", "name", "frequent", "recent"];
        var sort = f.Choice("リンクの並び順", ["手動", "名称順", "よく使う順", "最近使った順"], Array.IndexOf(sorts, o.SortMode));
        var lockOrder = f.Flag("メイン画面の並べ替え・移動をロック", o.LockMainOrder);
        f.Heading("ウィンドウ");
        var bar = f.Flag("タイトルバーを表示", o.ShowTitleBar);

        f.Heading("リンク・グループ");
        var scan = f.Flag("ローカルのリンク切れを赤字表示", o.ScanLocal);
        var tip = f.Flag("マウスを重ねるとリンク先を表示", o.ShowTips);
        f.Heading("アプリの起動");
        var runningFlag = f.Flag("起動中のアプリに緑の印を表示",o.ShowRunning);
        string[] actions = ["new","focus","toggle"];
        var runningAction = f.Choice("起動済みの場合",["通常どおり起動","前面に表示","最小化／復元"],Array.IndexOf(actions,o.RunningAction));
        f.Heading("ウィンドウ");
        var pin = f.Flag("リンクを開くまで最前面に表示", o.KeepOnTop);
        f.Heading("アニメーション");
        var animate = f.Flag("UIアニメーションを有効にする", o.Animate);
        string[] speeds = ["fast", "normal", "slow"];
        var speed = f.Choice("速度", ["速い", "標準", "遅い"], Array.IndexOf(speeds, o.AnimationSpeed));
        f.Heading("背景");
        var wallpaper = f.Text("ファイル／場所", o.BackgroundPath);
        wallpaper.IsReadOnly = true;
        var image = o.RandomBackground ? null : still ?? (wallLayer.Background as ImageBrush)?.ImageSource as BitmapSource;
        bool random=o.RandomBackground;
        f.ActionButton("画像・動画を選択…", () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "背景画像・動画を選択",
                Filter = "画像・動画|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.mp4;*.webm;*.wmv|動画|*.mp4;*.webm;*.wmv|画像|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp"
            };
            if (dlg.ShowDialog(settingsHost ?? this) != true) return;
            image = Movie(dlg.FileName) || Gif(dlg.FileName) ? null : ReadWallpaper(dlg.FileName);
            random=false;
            wallpaper.Text = dlg.FileName;
            wallpaper.CaretIndex = wallpaper.Text.Length;
        });
        f.ActionButton("ランダム用フォルダー…", () =>
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title="表示のたびに背景を選ぶフォルダー" };
            if (dlg.ShowDialog(settingsHost ?? this)!=true) return;
            random=true;
            image=null;
            wallpaper.Text=dlg.FolderName;
            wallpaper.CaretIndex=wallpaper.Text.Length;
        });
        f.ActionButton("解除", () => { wallpaper.Clear(); image = null; random=false; });
        int[] levels = [10, 25, 40, 60, 80, 100];
        var opacity = f.Choice("背景の濃さ", levels.Select(n => n + "%").ToArray(), Array.IndexOf(levels, o.BackgroundOpacity));
        int[] radii=[0,4,10,20];
        var blur=f.Choice("ぼかし",["なし","弱","中","強"],Array.IndexOf(radii,o.BackgroundBlur));
        double[] rates=[.5,.75,1,1.25,1.5,2];
        var rate=f.Choice("GIF・動画の速度",rates.Select(x=>x+" 倍").ToArray(),Array.IndexOf(rates,o.BackgroundSpeed));

        var applyPlacement = ConfigurePlacement(f, o);
        f.Heading("リンク・グループ");

        var expansion = f.Flag("グループの展開状態を記憶", o.PreserveGroupExpansion);
        f.Heading("ネットワーク");
        var fav = f.Flag("Webアイコンの自動取得（サイトへの通信あり）", o.AllowFavicons);
        var title = f.Flag("Webタイトルを取得（登録前にも通信します）", o.AllowWebTitles);
        f.Heading("アプリの起動");
        f.ActionButton("外部コマンドを編集", () => Commands(o));
        f.Heading("アップデート");
        var source = f.Text("更新元フォルダー", string.IsNullOrEmpty(o.UpdateFolder) ? DefaultSource : o.UpdateFolder);
        f.ActionButton("フォルダーを選択…", () =>
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "更新元フォルダーを選択" };
            if (dlg.ShowDialog(settingsHost ?? this)==true) source.Text = dlg.FolderName;
        });
        var autoCheck = f.Flag("起動時に更新を確認", o.AutoCheckUpdates);
        var retention = f.Choice("バックアップ", Enumerable.Range(1,10).Select(i => i + " 世代").ToArray(), Math.Clamp(o.UpdateBackups,1,10)-1);

        f.Heading("キーバインド");
        var callKey = new KeyField(this, true, KeyBindings.Global(o));
        f.Line("呼び出しキー", callKey);
        var shortcuts = KeyBindings.Actions.ToDictionary(a => a.Id, a =>
        {
            var field = new KeyField(this, false, KeyBindings.Get(o, a.Id));
            f.Line(a.Label, field);
            return field;
        });
        f.Heading("診断");
        var logging = f.Flag("診断ログ", o.Diagnostics);
        f.ActionButton("診断情報を保存…", () => {
            var dialog = new Microsoft.Win32.SaveFileDialog {
                Title = "診断情報を保存", FileName = "diagnostics.txt", Filter = "テキスト|*.txt"
            };
            if (dialog.ShowDialog(settingsHost ?? this) == true)
                File.WriteAllText(dialog.FileName, DiagnosticsLog.Report());
        });
        f.Heading("バージョン情報");
        f.body.Children.Add(new TextBlock { Text=AppTitle, FontSize=20,FontWeight=FontWeights.SemiBold });
        f.body.Children.Add(new TextBlock { Text = Translate("Active") + "　" + Directory.GetCurrentDirectory(), TextWrapping = TextWrapping.Wrap });
        f.ActionButton(Translate("Data"), () => OpenDir(Directory.GetCurrentDirectory()));
        f.ActionButton(Translate("Guide"), () => Welcome(settingsHost ?? this));
        f.ActionButton(Translate("Privacy"), () => OpenManual("プライバシー"));
        f.body.Children.Add(new TextBlock { Text = "資料", FontWeight = FontWeights.SemiBold });
        foreach (var doc in new[]{"機能説明書","ソフトウェア構造図","ライセンス"})
            f.ActionButton(doc,()=>OpenManual(doc));
        f.BuildSettings(o, () => {
            switch(f.Category)
            {
                case "基本設定": startup.IsChecked=explorer.IsChecked=false;break;
                case "検索": prefix.IsChecked=groups.IsChecked=false;exact.IsChecked=true;break;
                case "ウィンドウ": width.Text="480";height.Text="320";size.IsChecked=bar.IsChecked=false;pin.IsChecked=true;f.ResetPosition();break;
                case "デザイン": font.Text="10";gap.SelectedIndex=1;theme.SelectedIndex=color.SelectedIndex=0;break;
                case "背景": image=null;random=false;wallpaper.Clear();opacity.SelectedIndex=1;blur.SelectedIndex=0;rate.SelectedIndex=2;break;
                case "アニメーション": animate.IsChecked=true;speed.SelectedIndex=0;break;
                case "リンク・グループ": sort.SelectedIndex=0;lockOrder.IsChecked=scan.IsChecked=tip.IsChecked=true;expansion.IsChecked=true;break;
                case "アプリの起動": runningFlag.IsChecked=true;runningAction.SelectedIndex=1;break;
                case "ネットワーク": fav.IsChecked=title.IsChecked=false;break;
                case "キーバインド":
                    StopCapture();
                    callKey.Set("Ctrl+Space");
                    foreach (var action in KeyBindings.Actions) shortcuts[action.Id].Set(action.Default);
                    break;
                case "診断": logging.IsChecked=false;break;
                case "アップデート": source.Text=DefaultSource;autoCheck.IsChecked=true;retention.SelectedIndex=2;break;
            }
        },wallpaper,opacity,blur,rate,()=>random,theme,color);
        var warning = new TextBlock {
            Text = $"現在の呼び出しキー {KeyBindings.Global(opt)} を登録できません。ほかのアプリが使用中の可能性があります。別のキーに変更して保存してください。",
            FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0)
        };
        warning.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
        ((DockPanel)callKey.Parent).Children.OfType<StackPanel>().Single().Children.Add(warning);
        showCallKeyState = () => warning.Visibility = callKeyFailed ? Visibility.Visible : Visibility.Collapsed;
        if (callKeyFailed) BindKey(notify: false);
        showCallKeyState();

        f.commit = () =>
        {
            var folder = UpdateSource(source.Text);
            o.UpdateFolder = folder == DefaultSource ? "" : folder;
            o.AutoCheckUpdates = autoCheck.IsChecked == true;
            o.UpdateBackups = retention.SelectedIndex + 1;
            o.Shortcuts = KeyBindings.Actions.Where(a => shortcuts[a.Id].Gesture != a.Default)
                .ToDictionary(a => a.Id, a => shortcuts[a.Id].Gesture);
            KeyBindings.SetGlobal(o, callKey.Gesture);
            o.PrefixSearch = prefix.IsChecked == true;
            o.IncludeGroupNamesInSearch = groups.IsChecked == true;
            o.CaseSensitiveSearch = exact.IsChecked == true;
            o.ScanLocal = scan.IsChecked == true;
            o.AllowFavicons = fav.IsChecked == true;
            o.AllowWebTitles = title.IsChecked == true;
            o.FontSize = Number(font, "文字サイズ", 8, 24);
            o.RowSpacing = gaps[gap.SelectedIndex];
            var (w, h) = (oldWidth, oldHeight);
            bool resized = width.Text != oldWidth.ToString() || height.Text != oldHeight.ToString();
            if (resized)
                (w, h) = (Number(width, "画面の幅", MinWidth, SystemParameters.VirtualScreenWidth), Number(height, "画面の高さ", MinHeight, SystemParameters.VirtualScreenHeight));
            o.Geometry = Geo(w, h);
            o.AppearanceMode = new[] { "system", "light", "dark" }[theme.SelectedIndex];
            o.AccentColor = colors[color.SelectedIndex];
            o.ShowTitleBar = bar.IsChecked == true;
            o.Animate = animate.IsChecked == true;
            o.AnimationSpeed = speeds[speed.SelectedIndex];
            o.ShowRunning = runningFlag.IsChecked == true;
            o.RunningAction = actions[runningAction.SelectedIndex];
            o.KeepOnTop = pin.IsChecked == true;
            o.BackgroundPath = wallpaper.Text;
            o.BackgroundOpacity = levels[opacity.SelectedIndex];
            o.BackgroundBlur = radii[blur.SelectedIndex];
            o.BackgroundSpeed = rates[rate.SelectedIndex];
            o.RandomBackground = random;
            o.ShowTips = tip.IsChecked == true;
            o.SortMode = sorts[sort.SelectedIndex];
            o.LockMainOrder = lockOrder.IsChecked == true;
            applyPlacement();
            o.RememberSize = size.IsChecked == true;
            o.PreserveGroupExpansion = expansion.IsChecked == true;
            o.Check();
            KeyBindings.Check(o, validateGlobal: true);
            CheckCallKey(o);
            if (was != startup.IsChecked)
                SetStartup(startup.IsChecked == true);
            if (shown != explorer.IsChecked)
                SetExplorerMenu(explorer.IsChecked == true);
            o.Diagnostics = logging.IsChecked == true;
            prefs = Store.Write(Settings, o, prefs);
            DiagnosticsLog.Configure(o.Diagnostics);
            if (!opt.Diagnostics && o.Diagnostics) DiagnosticsLog.Write(DiagnosticsLog.Event.Enabled);
            opt = o;
            updateKeyLabels();
            Topmost = IsVisible && opt.KeepOnTop;
            still = image;
            SyncMedia(true);
            BindKey();
            ApplyTheme();
            ApplyFrame();
            if (resized)
                Resize(w, h);
            if (!opt.RememberPosition) WindowState = WindowState.Normal;
            PositionLauncher();
            Render(Current?.Id);
        };
        f.Open();
    }
    void Commands(Options o)
    {
        var f = new Form(this, "外部コマンド", page: true);
        var commands = Store.Clone(o.ExternalCommands);
        var l = new ListBox { ItemsSource = commands, FocusVisualStyle = null };
        void EditCmd(CommandSpec old)
        {
            var e = new Form(this, "コマンド", page: true);
            var spec = old ?? new CommandSpec();
            var name = e.Text("名称", spec.Name);
            var file = e.Text("実行ファイル", spec.Executable);
            DropText(file);
            e.ActionButton("参照", () => { var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "実行ファイル|*.exe" }; if (dlg.ShowDialog() == true) file.Text = dlg.FileName; });
            var types = new[] { "file", "directory", "url", "shell" }.ToDictionary(t => t, t => e.Flag(t, spec.TargetTypes.Contains(t)));
            e.Inline(types.Values.ToArray());
            var enabled = e.Flag("有効", spec.Enabled);
            e.body.Children.Add(new TextBlock { Text = "引数は1行に1つ。{target}  {item_name}  {parent}  {name}  {stem}  {extension}", TextWrapping = TextWrapping.Wrap });
            var args = e.Text("引数", string.Join(Environment.NewLine, spec.Arguments.Select(a => a.Value)), true);
            e.commit = () =>
            {
                spec.Name = name.Text;
                spec.Executable = file.Text;
                spec.Enabled = enabled.IsChecked == true;
                spec.TargetTypes = types.Where(t => t.Value.IsChecked == true).Select(t => t.Key).ToList();
                spec.Arguments = args.Text.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries).Select(v => new Arg { Value = v, Kind = Regex.IsMatch(v, @"^\{(target|item_name|parent|name|stem|extension)\}$") ? "placeholder" : "literal" }).ToList();
                if (old == null)
                    commands.Add(spec);
                l.Items.Refresh();
            };
            e.Open();
        }
        f.Fill(l,
            Btn("追加", () => EditCmd(null)),
            Btn("編集", () => { if (l.SelectedItem is CommandSpec c) EditCmd(c); }),
            Btn("削除", () => { if (l.SelectedItem is CommandSpec c) commands.Remove(c); l.Items.Refresh(); }));
        f.commit = () => o.ExternalCommands = commands;
        f.Open();
    }
}










