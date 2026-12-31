#if DEBUG
partial class Launcher
{
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr window);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, nint wParam, nint lParam);

    public static void CheckUI()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var defaults = new Options();
        if (defaults.Geometry != "480x320" || defaults.EditorGeometry != "1280x720" || defaults.RememberSize ||
            !defaults.KeepOnTop || defaults.FontSize != 10 || defaults.AnimationSpeed != "fast" ||
            !defaults.CaseSensitiveSearch || defaults.IncludeGroupNamesInSearch || !defaults.PreserveGroupExpansion ||
            defaults.RunningAction != "focus") throw new Exception("new profile defaults");
        var guideHome = Directory.CreateDirectory("guide-test").FullName;
        bool keyRejected = false;
        app.Dispatcher.InvokeAsync(() => {
            var popup = app.Windows.Cast<Window>().Single();
            var language = Parts<ComboBox>(popup).Single(c => c.Items.Contains("English"));
            var key = Parts<ComboBox>(popup).Single(c => c.Items.Contains("Space"));
            var startup = Parts<CheckBox>(popup).Single(c => c.Content as string is not ("Ctrl" or "Alt" or "Shift"));
            var apply = Parts<Button>(popup).Single(b => b.Style == popup.FindResource("Primary"));
            language.SelectedIndex = 0;
            startup.IsChecked = true;
            Parts<RadioButton>(popup).Last().IsChecked = true;
            language.SelectedIndex = 1;
            // Ctrl+Q は「アプリの終了」と重なるため、案内を閉じてもガイドに残る。
            key.SelectedItem = "Q";
            var notice = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            notice.Tick += (_, _) =>
            {
                var hwnd = new WindowInteropHelper(popup).Handle;
                var box = GetLastActivePopup(hwnd);
                if (box == hwnd || box == IntPtr.Zero) return;
                keyRejected = true;
                notice.Stop();
                PostMessage(box, 0x10, 0, 0);
            };
            notice.Start();
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            notice.Stop();
            keyRejected &= popup.IsVisible;
            key.SelectedItem = "J";
            if (popup.IsVisible) apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }, DispatcherPriority.ApplicationIdle);
        bool startupRequested = false;
        if (!Welcome(home: guideHome, initial: defaults, startupChoice: value => startupRequested = value) ||
            !startupRequested || !keyRejected || defaults.HotkeyKey != "J" || !DataLocation.PerUser(guideHome)) throw new Exception("first launch");
        app.ShutdownMode = ShutdownMode.OnLastWindowClose;
        var w = new Launcher(test: true) { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        bool displayed = false;
        w.IsVisibleChanged += (_, _) => displayed |= w.IsVisible;
        w.StartResident(silent: true);
        if (displayed || w.playing || new WindowInteropHelper(w).Handle == IntPtr.Zero)
            throw new Exception("silent startup");
        w.Reveal();
        w.UpdateLayout();
        if (!w.home.IsVisible || !w.playing || w.list.Items.Count == 0)
            throw new Exception("first reveal");
        var tips = w.opt.ShowTips;
        foreach (bool enabled in new[] { true, false })
        {
            w.opt.ShowTips = enabled;
            w.Render();
            foreach (ListViewItem li in w.list.Items)
                if (!Equals(li.ToolTip, enabled ? ((Row)li.Tag).Item?.Target : null))
                    throw new Exception("link target tooltip");
        }
        w.opt.ShowTips = tips;
        w.Render();
        w.query.Text = "kin";
        w.UpdateLayout();
        if (w.Current?.Keyword != "kintai" || w.list.Items.Count != 2)
            throw new Exception("selection");
        IEnumerable<string> Visible(DependencyObject obj)
        {
            if (obj is TextBlock t)
                yield return t.Text;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
                foreach (var s in Visible(VisualTreeHelper.GetChild(obj, i)))
                    yield return s;
        }
        var words = Visible(w.list).ToList();
        if (!words.Contains("勤怠") || !words.Contains("kintai"))
            throw new Exception(string.Join(",", words));
        w.query.Text = "勤怠";
        if (w.list.Items.Count != 0)
            throw new Exception("display name");
        w.NavigateTab(false);
        if (w.Current != null) throw new Exception("empty result");
        w.query.Text = "kin";
        w.NavigateTab(true);
        if (w.Current?.Keyword != "kintai") throw new Exception("single result");
        var exe = new Entry { Key = "エディタ", Target = @"C:\Apps\Editor.EXE" };
        var targetRow = new Row(null, exe, 0, false);
        if (DropApp(targetRow, true, 0) != exe ||
            DropApp(targetRow, true, DragDropKeyStates.ControlKey) != null ||
            DropApp(targetRow, false, 0) != null || DropApp(null, true, 0) != null ||
            DropApp(w.Current, true, 0) != null)
            throw new Exception("drop routing");
        string[] paths = [@"C:\資料\a b.txt", @"C:\資料\二 & 三.txt"];
        var startInfo = DropStart(exe.Target, paths);
        if (startInfo.UseShellExecute || !paths.SequenceEqual(startInfo.ArgumentList))
            throw new Exception("drop arguments");
        var original = w.data;
        w.data = Store.Clone(original);
        var child = w.data.Groups[1];
        w.data.Items.Add(new Entry { Key = "Copilot", Keyword = "AI", GroupId = child.Id });
        w.data.Items.Add(new Entry { Key = "全体会議", Keyword = "zentaikaigi" });
        w.query.Text = "ai";
        if (w.list.Items.Cast<ListViewItem>().Any(x => ((Row)x.Tag).Item?.Key == "Copilot"))
            throw new Exception("default case sensitivity");
        w.opt.CaseSensitiveSearch = false;
        w.Render();
        var expected = w.list.Items.Cast<ListViewItem>().Select(x => (Row)x.Tag).Where(x => x.Item != null).ToArray();
        if (expected.Length != 3) throw new Exception("fixture");
        foreach (int step in new[] { 1, 2, 0, 2, 1, 0 })
        {
            w.NavigateTab(step == (Array.IndexOf(expected, w.Current) + 2) % 3);
            if (w.Current != expected[step] || w.query.Text != "ai") throw new Exception("Tab traversal");
        }
        w.opt.CaseSensitiveSearch = true;
        w.data = original;
        w.query.Clear();
        Exception failed = null;
        void Modal(Action start, Action<Window> exercise)
        {
            w.Dispatcher.InvokeAsync(() =>
            {
                var popup = w.OwnedWindows.Cast<Window>().FirstOrDefault();
                try
                {
                    if (popup == null)
                        throw new Exception("missing dialog");
                    popup.UpdateLayout();
                    exercise(popup);
                }
                catch (Exception e) { failed = e; }
                finally { popup?.Close(); }
            }, DispatcherPriority.ApplicationIdle);
            start();
            if (failed != null)
                throw failed;
        }
        Modal(() => w.Edit(w.data.Items[0]), win => { if (win.Title != "リンクを修正") throw new Exception("edit"); });
        Modal(() => Welcome(w), popup => {
            var language = Parts<ComboBox>(popup).Single();
            foreach (int index in new[]{ 1, 0 })
            {
                language.SelectedIndex = index;
                if (Parts<RadioButton>(popup).Count() != 2 ||
                    !Parts<TextBlock>(popup).Any(t => t.Text == Translate("Guide", System.Globalization.CultureInfo.GetCultureInfo(index == 1 ? "en" : "ja"))))
                    throw new Exception("welcome language");
            }
        });
        var originalPrefs=Store.Raw(Settings);
        bool originalTheme=dark;
        w.testing=false;
        try
        {
            Modal(w.Preferences,win=>{
                if(!win.Title.Contains(ProductInfo.Name))throw new Exception("settings title");
                var page=(Form)win.Content;
                page.FindSetting.Text="配色";
                var theme=page.Fields.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<ComboBox>()).Single(c=>c.Items.Contains("ダーク"));
                theme.SelectedIndex=originalTheme?1:2;
                if(dark==originalTheme || !page.ChangeCount.Text.Contains("1 項目"))throw new Exception("theme preview");
            });
        }
        finally { w.testing=true; }
        if(w.settingsHost!=null||dark!=originalTheme||Store.Raw(Settings)!=originalPrefs)throw new Exception("settings cancel");
        if (!w.opt.LockMainOrder) throw new Exception("default order lock");
        var lockItem = new Row(null,w.data.Items[0],0,false);
        var lockGroup = new Row(w.data.Groups[0],null,0,true);
        var priorLinks = Store.Raw(Links);
        w.Reorder(lockItem,null);
        if (Store.Raw(Links)!=priorLinks) throw new Exception("locked reorder");
        foreach (bool locked in new[]{false,true})
        {
            w.Preferences();
            var settingsPage=w.pages.Single();
            settingsPage.Fields.OfType<CheckBox>().Single(c=>System.Windows.Automation.AutomationProperties.GetName(c).Contains("並べ替え・移動")).IsChecked=locked;
            settingsPage.Accept();
            if (Store.Read<Options>(Store.Raw(Settings)).LockMainOrder!=locked) throw new Exception("lock persistence");
            foreach(var row in new[]{lockItem,lockGroup})
                if (w.Popup(row).Items.OfType<MenuItem>().Any(m=>m.Header as string=="グループへ移動")==locked)
                    throw new Exception("locked menu");
            Modal(()=>w.Edit(lockItem.Item),popup=>
            {
                var groupChoice=((Form)popup.Content).Fields.OfType<DockPanel>().SelectMany(d=>d.Children.OfType<ComboBox>()).First();
                if (groupChoice.IsEnabled==locked) throw new Exception("locked edit");
            });
        }
        Modal(w.EditAll, win =>
        {
            var grid = (DataGrid)((DockPanel)win.Content).Children.OfType<Border>().Single().Child;
            if (grid.Items.Count != 3 || grid.Columns.Count != 4)
                throw new Exception("editor");
        });
        // 設定と外部コマンドは同じ設定ウィンドウ内で切り替わる。
        w.Preferences();
        w.Preferences();
        if (w.pages.Count != 1 || w.settingsHost.Content != w.pages[0] || w.pages[0].Title != "設定" || w.OwnedWindows.Count != 1)
            throw new Exception("settings");
        var draft = Store.Clone(w.opt);
        w.Commands(draft);
        if (w.pages.Count != 2 || w.pages[1].Title != "外部コマンド" || w.settingsHost.Content != w.pages[1])
            throw new Exception("commands");
        w.settingsHost.Width=580;
        w.settingsHost.Height=420;
        w.settingsHost.UpdateLayout();
        var view = (ScrollViewer)w.pages[1].Children.OfType<Border>().Single().Child;
        var area = (DockPanel)view.Content;
        var last = area.Children.OfType<WrapPanel>().Single();
        if (view.ScrollableHeight > 0 || last.TranslatePoint(new Point(0, last.ActualHeight), view).Y > view.ActualHeight + 1 || area.Children.OfType<ListBox>().Single().ActualHeight < 80)
            throw new Exception("command buttons");
        w.pages[1].Accept();
        w.Close();
        if (w.pages.Count != 0 || w.home.Parent != w.Content || !w.IsVisible)
            throw new Exception("back");
        var before = Store.Raw(Links);
        try
        {
            Store.Write(Links, w.data, "outdated");
            throw new Exception("write protection");
        }
        catch (Exception ex) when (ex.Message.StartsWith("外部")) { }
        if (before != Store.Raw(Links))
            throw new Exception("changed");
        void ChangeFields(Window popup, string key, string word)
        {
            var dialog = (Form)popup.Content;
            var fields = dialog.body.Children.OfType<DockPanel>().SelectMany(p => p.Children.OfType<TextBox>()).ToArray();
            fields[0].Text = key;
            fields[1].Text = word;
            dialog.commit();
        }
        Modal(() => w.Edit(null, "https://example.org/new"), popup => ChangeFields(popup, "追加", "testnew"));
        w.query.Text = "testnew";
        var added = w.Current.Item;
        if (added.Key != "追加")
            throw new Exception("register");
        Modal(() => w.Edit(added), popup => ChangeFields(popup, "修正", "newword"));
        w.Reload();
        w.query.Text = "newword";
        if (w.Current.Item.Key != "修正")
            throw new Exception("F2");
        var snapshot = Store.Clone(w.data);
        snapshot.Groups[0].ParentId = snapshot.Groups[0].Id;
        try
        {
            snapshot.Check();
            throw new Exception("cycle");
        }
        catch (Exception ex) when (ex.Message.Contains("階層")) { }
        var o = new Options { CaseSensitiveSearch = false };
        var one = new Entry { Key = "A", Keyword = "kintai" };
        var two = new Entry { Key = "B", Keyword = "web KI", Order = 1 };
        var log = new Dictionary<string, Usage> { [two.Id] = new() { Count = 5, Last = 1 }, [one.Id] = new() { Count = 1, Last = 9 } };
        var pair = new Catalog { Items = { one, two } };
        string Sorted(string mode) { o.SortMode = mode; return string.Concat(pair.Rows(o, "", new(), log).Select(x => x.Name)); }
        if (Catalog.Best(pair.Items, o, "ki", log) != two || Catalog.Best(pair.Items, o, "k", log) != one)
            throw new Exception("exact match");
        if (Sorted("manual") != "AB" || Sorted("frequent") != "BA" || Sorted("recent") != "AB" || Catalog.Best(pair.Items, new Options { SortMode = "frequent" }, "k", log) != two)
            throw new Exception("usage order");
        const string legacy = "history.yaml";
        File.WriteAllText(legacy, "unused: {count: 99, last: 10}");
        w.LoadUsage();
        if (w.used.Count != 0 || File.Exists(UsageHistory.FileName)) throw new Exception("empty history");
        const string stale = "削除済み'テスト";
        UsageHistory.Save(stale, new Usage { Count = 3, Last = 1234567890123 }, []);
        w.LoadUsage();
        if (w.used[stale].Last != 1234567890123) throw new Exception("history UTF-8 or timestamp");
        w.Used(w.data.Items[0]);
        w.Used(w.data.Items[0]);
        w.used = new();
        w.LoadUsage();
        if (w.used[w.data.Items[0].Id].Count != 2 || w.used.ContainsKey(stale) ||
            File.ReadAllText(legacy) != "unused: {count: 99, last: 10}" ||
            !File.ReadAllBytes(UsageHistory.FileName).AsSpan().StartsWith("SQLite format 3"u8))
            throw new Exception("history");
        try
        {
            UsageHistory.Save(stale, new Usage { Count = 0 }, []);
            throw new Exception("expected failed write");
        }
        catch (IOException) { }
        if (UsageHistory.Load().Count != 1) throw new Exception("history rollback");
        File.Move(UsageHistory.FileName, "saved.db");
        File.WriteAllText(UsageHistory.FileName, "invalid database");
        w.LoadUsage();
        w.Used(w.data.Items[0]);
        if (File.ReadAllText(UsageHistory.FileName) != "invalid database")
            throw new Exception("damaged history overwritten");
        File.Move("saved.db", UsageHistory.FileName, true);
        w.Used(w.data.Items[0]);
        if (UsageHistory.Load()[w.data.Items[0].Id].Count != 3) throw new Exception("history retry");
        // 一覧にないリンクは、最後に開いてから1年で消す。直前の変更で戻せるリンクは残す。
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        UsageHistory.Save("recent", new Usage { Count = 5, Last = now }, []);
        UsageHistory.Save("undoable", new Usage { Count = 7, Last = 1 }, []);
        UsageHistory.Save("expired", new Usage { Count = 9, Last = 1 }, []);
        w.LoadUsage();
        var change = w.previousChange;
        w.previousChange = (new Catalog { Items = { new Entry { Id = "undoable" } } }, null);
        w.Used(w.data.Items[0]);
        w.previousChange = change;
        var kept = UsageHistory.Load();
        if (kept["recent"].Count != 5 || kept["undoable"].Count != 7 || kept.ContainsKey("expired"))
            throw new Exception("removed link history");
        // 初回の保存が中断して空の DB だけが残った状態。
        File.Move(UsageHistory.FileName, "saved.db");
        File.WriteAllBytes(UsageHistory.FileName, []);
        w.LoadUsage();
        if (w.historyUnavailable || w.used.Count != 0) throw new Exception("empty database");
        w.Used(w.data.Items[0]);
        if (UsageHistory.Load()[w.data.Items[0].Id].Count != 1) throw new Exception("empty database save");
        File.Move("saved.db", UsageHistory.FileName, true);
        CheckInterruptedHistory();
        w.LoadUsage();
        if (SameKey(@"C:\Work\") != SameKey("\"c:/work\"") || SameKey("https://EXAMPLE.com") != SameKey("https://example.com/") || SameKey("https://example.com/a") == SameKey("https://example.com/A"))
            throw new Exception("duplicate key");
        var count = w.data.Items.Count;
        Modal(() => w.AddFiles([@"C:\t\一.txt", @"C:\t\二.lnk"], null), popup => ((Form)popup.Content).commit());
        if (w.data.Items.Count != count + 2 || w.data.Items[^2].Key != "一.txt" || w.data.Items[^1].Key != "二")
            throw new Exception("bulk");
        // 設定の「サイズ」。入力欄は 文字サイズ・幅・高さ の順。
        void Sizes(string font, string width, string height, int gap, bool remember)
        {
            w.Preferences();
            var form = w.pages[0];
            var rows = form.Fields.OfType<DockPanel>().SelectMany(x => x.Children.Cast<UIElement>()).ToList();
            var boxes = rows.OfType<TextBox>().ToList();
            (boxes[0].Text, boxes[1].Text, boxes[2].Text) = (font, width, height);
            rows.OfType<ComboBox>().First(x => x.Items.Contains("最小")).SelectedIndex = gap;
            form.Fields.OfType<CheckBox>().First(x => System.Windows.Automation.AutomationProperties.GetName(x).Contains("画面サイズ")).IsChecked = remember;
            form.Accept();
            if (w.home.Parent != w.Content)
                throw new Exception("saved");
        }
        Sizes("１４", "480", "400", 0, false);
        if (w.opt.FontSize != 14 || w.opt.RowSpacing != "tight" || w.Width != 480 || w.Height != 400 || !w.opt.Geometry.StartsWith("480x400"))
            throw new Exception("sizes");
        double tight = ((ListViewItem)w.list.Items[0]).MinHeight;
        w.Width = 700;
        w.UpdateLayout();
        if (w.StartSize() != (480, 400))
            throw new Exception("fixed size");
        Sizes("14", "480", "400", 3, true);
        if (((ListViewItem)w.list.Items[0]).MinHeight <= tight || Store.Read<Options>(Store.Raw(Settings)).RowSpacing != "wide")
            throw new Exception("row spacing");
        bool rejected = false;
        try { Number(new TextBox { Text = "9999" }, "x", 8, 24); }
        catch (Exception) { rejected = true; }
        if (!rejected)
            throw new Exception("range");
        // どの色でも、ボタンの文字と選択行の文字が読める。
        foreach (var name in accents.Keys)
            foreach (bool night in new[] { false, true })
            {
                var (accent, on, soft) = AccentColors(name, night);
                if (Contrast(accent, on) < 4.5 || Contrast(soft, Hex(night ? "#F1F1F1" : "#1B1B1B")) < 7)
                    throw new Exception("accent " + name);
            }
        foreach (var c in new[] { Colors.Yellow, Colors.Black, Colors.White, Colors.Navy, Colors.Red })
            if (Contrast(Readable(c, false), Colors.White) < 4.5 || Contrast(Readable(c, true), Hex("#1B1B1B")) < 4.5)
                throw new Exception("system accent");
        foreach (bool show in new[] { true, false })
        {
            w.Preferences();
            var form = w.pages[0];
            form.Fields.OfType<CheckBox>().First(x => System.Windows.Automation.AutomationProperties.GetName(x) == "タイトルバー").IsChecked = show;
            form.Fields.OfType<DockPanel>().SelectMany(x => x.Children.OfType<ComboBox>()).First(x => x.Items.Contains("ピンク")).SelectedIndex = 4;
            form.Accept();
            if ((System.Windows.Shell.WindowChrome.GetWindowChrome(w) == null) != show || w.opt.AccentColor != "pink")
                throw new Exception("title bar");
        }
        var picture = Path.GetFullPath("背景.png");
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 2, 3, 4, 255 }, 4)));
        using (var output = File.Create(picture))
            png.Save(output);
        w.opt.BackgroundPath = picture;
        w.opt.BackgroundBlur = 10;
        w.ApplyWallpaper(ReadWallpaper(picture));
        w.UpdateLayout();
        var render = new RenderTargetBitmap(100, 100, 96, 96, PixelFormats.Pbgra32);
        render.Render(w.wallLayer);
        var pixel = new byte[4];
        render.CopyPixels(new Int32Rect(50, 50, 1, 1), pixel, 4, 0);
        if (pixel[3] < 40 || pixel[2] > 10) throw new Exception("blurred background missing or white");
        w.opt.BackgroundBlur = 0;
        w.ApplyWallpaper(ReadWallpaper(picture));
        File.Delete(picture);
        foreach (bool enabled in new[] { true, false })
        {
            w.Preferences();
            var form = w.pages[0];
            form.Fields.OfType<CheckBox>().Single(x => System.Windows.Automation.AutomationProperties.GetName(x).Contains("最前面")).IsChecked = enabled;
            if (!enabled)
                form.Fields.OfType<WrapPanel>().SelectMany(p => p.Children.OfType<Button>()).Single(b => b.Content as string == "解除").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            form.Accept();
            var options = Store.Read<Options>(Store.Raw(Settings));
            if (options.KeepOnTop != enabled || w.Topmost != enabled || options.BackgroundPath != (enabled ? picture : "") ||
                (enabled ? w.wallLayer.Background is not ImageBrush { Opacity: .25 } : w.wallLayer.Background != null))
                throw new Exception("wallpaper / topmost settings");
            w.Dismiss();
            if (w.Topmost) throw new Exception("hidden topmost");
            w.Show();

            if (w.Topmost != enabled) throw new Exception("reopen topmost");
        }
        w.Preferences();
        var prefsPage=w.pages.Single();
        var tabs=prefsPage.Categories;
        void ClickHeader(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(tabs.Count!=13)throw new Exception("settings sections");
        foreach(var tab in tabs)
        {
            ClickHeader(tab);
            w.settingsHost.UpdateLayout();
            if(!prefsPage.Fields.Any(x=>x.IsVisible)||prefsPage.Category!=(string)tab.Tag)throw new Exception("settings category");
        }
        ClickHeader(tabs.Single(t => (string)t.Tag == "キーバインド"));
        var keyFields = prefsPage.Fields.OfType<DockPanel>().SelectMany(p => p.Children.OfType<KeyField>()).ToArray();
        if (keyFields.Length != 10) throw new Exception("shortcut fields");
        var callKey = keyFields[0];
        var editKey = keyFields.Single(box => box.Gesture == "F2");
        ClickHeader(callKey);
        if (w.listening != callKey) throw new Exception("capture start");
        callKey.Receive(Key.X, ModifierKeys.None);
        if (w.listening != callKey) throw new Exception("plain call key");
        callKey.Receive(Key.D7, ModifierKeys.Control | ModifierKeys.Alt);
        if (w.listening != null || callKey.Gesture != "Ctrl+Alt+7") throw new Exception("call key");
        ClickHeader(editKey);
        void PressCaptured(Key key)
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w.settingsHost), 0, key)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            editKey.RaiseEvent(e);
            if (!e.Handled) throw new Exception("unhandled capture");
        }
        PressCaptured(Key.Escape);
        if (w.listening != null || editKey.Gesture != "F2") throw new Exception("cancel capture");
        ClickHeader(editKey);
        PressCaptured(Key.F8);
        prefsPage.Accept();
        if (KeyBindings.Global(w.opt) != "Ctrl+Alt+7" || w.Shortcut("edit") != "F8" || w.RunShortcut(Key.F2, ModifierKeys.None) ||
            Store.Read<Options>(Store.Raw(Settings)).Shortcuts["edit"] != "F8") throw new Exception("rebind edit");
        w.Preferences();
        prefsPage = w.pages.Single();
        tabs = prefsPage.Categories;
        ClickHeader(tabs.Single(t => (string)t.Tag == "キーバインド"));
        ClickHeader(prefsPage.ResetCategory);
        prefsPage.Accept();
        if (KeyBindings.Global(w.opt) != "Ctrl+Space" || w.Shortcut("edit") != "F2") throw new Exception("reset edit");
        w.Preferences();
        prefsPage = w.pages.Single();
        tabs = prefsPage.Categories;
        ClickHeader(tabs[1]);
        var prefix=prefsPage.Fields.OfType<CheckBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="先頭一致");
        prefix.IsChecked=true;
        ClickHeader(prefsPage.ResetCategory);
        if(prefix.IsChecked!=false)throw new Exception("category reset");
        if(Environment.GetEnvironmentVariable("QOLSTER_PREVIEW") is string dir)
        {
            foreach(int i in new[]{0,2,4,6,10})
            {
                ClickHeader(tabs[i]);
                prefsPage.body.BeginAnimation(OpacityProperty,null);
                prefsPage.body.RenderTransform=Transform.Identity;
                w.settingsHost.UpdateLayout();
                if (i == 10)
                {
                    ClickHeader(prefsPage.Fields.OfType<DockPanel>().SelectMany(p => p.Children.OfType<KeyField>()).First());
                    w.settingsHost.UpdateLayout();
                }
                var shot=new RenderTargetBitmap((int)prefsPage.ActualWidth+24,(int)prefsPage.ActualHeight+20,96,96,PixelFormats.Pbgra32);
                shot.Render((Visual)VisualTreeHelper.GetParent(prefsPage));
                var enc=new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(shot));
                w.StopCapture();
                using var stream=File.Create(Path.Combine(dir,$"settings{i}.png"));
                enc.Save(stream);
            }
        }
        foreach(string file in new[]{"機能説明書.html","ソフトウェア構造図.html","プライバシー.html","docs.css","YamlDotNet-LICENSE.txt"})
            if(!typeof(Launcher).Assembly.GetManifestResourceNames().Contains(ProductInfo.DocsPrefix+file))throw new Exception("manual "+file);
        prefsPage.FindSetting.Text="鮮やか";
        if(!prefsPage.Fields.OfType<DockPanel>().Any(row=>row.IsVisible && row.Children.OfType<ComboBox>().Any(b=>b.Items.Contains("60%"))))
            throw new Exception("settings description search");
        prefsPage.FindSetting.Text="リンクを開くまで最前面に表示";
        if(!prefsPage.Fields.OfType<CheckBox>().Any(x=>x.IsVisible))throw new Exception("legacy search");
        prefsPage.FindSetting.Text="最前面";
        if(prefsPage.Fields.OfType<CheckBox>().Count(x=>x.IsVisible)!=1)throw new Exception("settings search");
        ClickHeader(tabs[5]);
        if(w.Motion && !prefsPage.body.HasAnimatedProperties)throw new Exception("category animation");
        var motionFlag = prefsPage.Fields.OfType<CheckBox>().Single(x =>
            System.Windows.Automation.AutomationProperties.GetName(x).Contains("UIアニメーション"));
        motionFlag.IsChecked = false;
        var speed = prefsPage.Fields.OfType<DockPanel>().SelectMany(p => p.Children.OfType<ComboBox>())
            .Single(c => c.Items.Contains("速い"));
        speed.SelectedIndex = 2;
        ClickHeader(tabs[0]);
        prefsPage.Accept();
        if (w.Motion || w.MotionMs != 300 ||
            Store.Read<Options>(Store.Raw(Settings)).AnimationSpeed != "slow")
            throw new Exception("motion settings");
        w.Preferences();
        prefsPage = w.pages.Single();
        ClickHeader(prefsPage.Categories[5]);
        if(prefsPage.body.HasAnimatedProperties)throw new Exception("disabled animation");
        prefsPage.Fields.OfType<CheckBox>().Single(x =>
            System.Windows.Automation.AutomationProperties.GetName(x).Contains("UIアニメーション")).IsChecked = true;
        prefsPage.Fields.OfType<DockPanel>().SelectMany(p => p.Children.OfType<ComboBox>())
            .Single(c => c.Items.Contains("速い")).SelectedIndex = 0;
        prefsPage.Accept();
        if (!w.opt.Animate || w.MotionMs != 80 || w.Motion != SystemParameters.ClientAreaAnimation)
            throw new Exception("motion on");
        var work = new System.Drawing.Rectangle(-1920,40,1920,1040);
        foreach (var (anchor,x,y) in new[]{("top_left",-1920,40),("top_right",-480,40),("center",-1200,360),("bottom_left",-1920,680),("bottom_right",-480,680)})
            if (AnchorBounds(work,480,400,anchor) != new System.Drawing.Rectangle(x,y,480,400))
                throw new Exception("display position " + anchor);
        if (AnchorBounds(work,3000,2000,"center") != work) throw new Exception("display fit");
        w.Preferences();
        var locationBoxes = w.pages.Single().Fields.OfType<DockPanel>().SelectMany(p => p.Children.OfType<ComboBox>()).ToArray();
        var monitorBox = locationBoxes.Single(b => b.Items.Contains("メインディスプレイ"));
        var anchorBox = locationBoxes.Single(b => b.Items.Contains("右下"));
        monitorBox.SelectedIndex = 1;
        if (anchorBox.SelectedIndex != 3) throw new Exception("select monitor");
        anchorBox.SelectedIndex = 5;
        w.pages.Single().Accept();
        var location = Store.Read<Options>(Store.Raw(Settings));
        if (location.RememberPosition || location.WindowPosition != "bottom_right" || string.IsNullOrEmpty(location.DisplayDevice))
            throw new Exception("position persistence");
        w.opt.DisplayDevice = "disconnected";
        w.PositionLauncher();
        if (!GetWindowRect(new WindowInteropHelper(w).Handle, out var rect) || rect.Right != F.Screen.PrimaryScreen.WorkingArea.Right || rect.Bottom != F.Screen.PrimaryScreen.WorkingArea.Bottom)
            throw new Exception("monitor fallback");
        w.Preferences();
        w.pages.Single().Fields.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<ComboBox>()).Single(b=>b.Items.Contains("右下")).SelectedIndex = 0;
        w.pages.Single().Accept();
        if (!w.opt.RememberPosition) throw new Exception("remember position");
        // 検索欄の @ は、ファイルとフォルダーだけを先頭一致で探す。
        var saved = w.data;
        w.data = new Catalog { Items = { new Entry { Key = "表", Keyword = "zaseki", Target = @"C:\t\a.xlsx" }, new Entry { Key = "資料", Keyword = "doc kintai", Target = @"C:\t", Order = 1 }, new Entry { Key = "勤怠", Keyword = "kintai", Target = "https://example.com", Order = 2 }, new Entry { Key = "帳票", Keyword = "kin", Target = @"C:\t\b.xlsx", Order = 3 } } };
        string Names(string text) { w.query.Text = text; return string.Concat(w.list.Items.Cast<ListViewItem>().Select(x => ((Row)x.Tag).Name)) + ":" + w.Current?.Name; }
        foreach (var (text, want) in new[] { ("ki", "表資料勤怠帳票:表"), ("@ki", "資料帳票:資料"), ("＠kin", "資料帳票:帳票"), ("@zas", "表:表"), ("@seki", ":"), ("@", "表資料帳票:"), ("kin", "資料勤怠帳票:帳票") })
            if (Names(text) != want)
                throw new Exception("place " + text + " " + Names(text));
        w.data = saved;
        w.query.Clear();
        var emptyApps = new Catalog();
        var fileApps = DetectApps(emptyApps,new(),_=>true);
        if (fileApps.Any(x=>x.App.Name=="フォト") || DetectApps(emptyApps,new(),_=>false).Count!=0)
            throw new Exception("missing applications");
        var ids = Builtins.SelectMany(x=>x.Candidates).Where(x=>x.StartsWith(AppPrefix)).Select(x=>x[AppPrefix.Length..]).ToHashSet();
        var apps = DetectApps(emptyApps,ids,_=>true);
        if (apps.Count!=32 || apps.Select(a=>a.App.Category).Distinct().Count()!=5) throw new Exception("builtin catalog");
        var installed = new Catalog();
        AddBuiltins(installed,apps);
        installed.Check();
        if (installed.Items.Count!=32 || installed.Groups.Count!=6 || AddBuiltins(installed,apps).Count!=0 ||
            DetectApps(installed,ids,_=>true).Any(a=>!a.Registered)) throw new Exception("duplicate detection");
        var beforeApps = w.data.Items.Count;
        Modal(()=>w.ChooseBuiltins(apps,false,firstRun:true), popup=>
        {
            var f = (Form)popup.Content;
            var selected = f.body.Children.OfType<Expander>().SelectMany(e=>((StackPanel)e.Content).Children.OfType<CheckBox>())
                .Where(b=>b.IsChecked==true).Select(b=>Path.GetFileName((string)b.ToolTip)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!f.Confirm.IsEnabled || !selected.SetEquals(["cmd.exe","powershell.exe","taskmgr.exe"]))
                throw new Exception("first app selection");
        });
        Modal(()=>w.ChooseBuiltins(apps,false), popup=>
        {
            var f = (Form)popup.Content;
            var boxes = f.body.Children.OfType<Expander>().SelectMany(e=>((StackPanel)e.Content).Children.OfType<CheckBox>()).ToArray();
            if (boxes.Length!=32 || f.Confirm.IsEnabled) throw new Exception("initial choice");
            var buttons = f.Children.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<Button>()).ToArray();
            foreach(var name in new[]{"全選択","全解除"})
            {
                buttons.Single(b=>b.Content as string==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (boxes.Count(b=>b.IsChecked==true)!=(name=="全選択"?32:0)) throw new Exception("bulk choice");
            }
            boxes[0].IsChecked=true;
            boxes[7].IsChecked=true;
            if (!f.Confirm.IsEnabled) throw new Exception("select apps");
            f.commit();
        });
        if(w.data.Items.Count!=beforeApps+2 || w.data.Items[^2].Key!="電卓" || w.data.Items[^1].Key!="フォト")
            throw new Exception("saved app selection");
        Modal(()=>w.ChooseBuiltins(DetectApps(w.data,ids,_=>true),false),popup=>
        {
            var f=(Form)popup.Content;
            var boxes = f.body.Children.OfType<Expander>().SelectMany(e=>((StackPanel)e.Content).Children.OfType<CheckBox>()).ToArray();
            var buttons = f.Children.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<Button>()).ToArray();
            if (f.Confirm.IsEnabled || boxes.Count(b=>!b.IsEnabled && b.IsChecked==true)!=2)
                throw new Exception("registered checkmarks");
            foreach (var name in new[]{"全選択","全解除"})
                buttons.Single(b=>b.Content as string==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (f.Confirm.IsEnabled || boxes.Any(b=>b.IsChecked!=!b.IsEnabled))
                throw new Exception("registered apps");
        });
        var combined = new Catalog();
        var sample = InstalledApps(combined,[
            new("OpenAI.Codex!App","ChatGPT"),new("Claude!Claude","Claude"),
            new("Muse!App","Muse"),new("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App","電卓")
        ],apps);
        if(sample.Count!=4 || sample.Single(a=>a.App.Name=="電卓").Target!=apps[0].Target)
            throw new Exception("shared target");
        var amount = w.data.Items.Count;
        Modal(()=>w.ChooseBuiltins(DetectApps(w.data,ids,_=>true),false,sample.Where(x=>x.App.Name!="電卓").ToList()),popup=>
        {
            var f=(Form)popup.Content;
            var head=f.Children.OfType<DockPanel>().Single(p=>p.Children.OfType<StackPanel>().Any());
            var tabsRow=head.Children.OfType<StackPanel>().Single();
            var search=head.Children.OfType<DockPanel>().Single().Children.OfType<TextBox>().Single();
            void Tab(string name)=>tabsRow.Children.OfType<Button>().Single(b=>b.Content as string==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            void All()=>head.Children.OfType<Button>().Single(b=>b.Content as string=="全選択").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            CheckBox[] Shown()=>f.body.Children.OfType<StackPanel>().Single().Children.OfType<CheckBox>().Where(x=>x.Visibility==Visibility.Visible).ToArray();
            Tab("インストール済み");
            search.Text="gPt";
            if(Shown().Length!=1) throw new Exception("installed search");
            All();
            search.Text="muse";
            All();
            search.Text="nonexistent";
            if(Shown().Length!=0) throw new Exception("empty search");
            Tab("Windows 標準");
            search.Text="cmd";
            All();
            Tab("インストール済み");
            search.Text="";
            if(Shown().Count(b=>b.IsChecked==true)!=2) throw new Exception("selection lost");
            f.commit();
        });
        if(w.data.Items.Count!=amount+3 || w.data.Items.Any(x=>x.Key=="Claude") ||
            !w.data.Items.Any(x=>x.Key=="ChatGPT" && x.Keyword.Contains("gpt") && w.data.PathOf(x.GroupId)==InstalledRoot))
            throw new Exception("filtered registration");
        if (Environment.GetEnvironmentVariable("QOLSTER_CHECK_APPS")=="1")
        {
            var entries = ShellApps();
            var detected = DetectApps(new Catalog(),entries.Select(x=>x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase),File.Exists);
            var available = InstalledApps(new Catalog(),entries,detected);
            File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("QOLSTER_TEST_DIR"),"available.txt"),available.Count+" "+string.Join(", ",available.Where(x=>x.App.Name is "ChatGPT" or "Claude" or "Muse").Select(x=>x.App.Name)));
            File.WriteAllLines(Path.Combine(Environment.GetEnvironmentVariable("QOLSTER_TEST_DIR"),"detected.txt"),detected.Select(a=>a.App.Name));
        }
        var groupA = new Folder { Name="A" };
        var groupB = new Folder { Name="B", Order=1 };
        var groupC = new Folder { Name="C", Order=2 };
        var sampleGroups = new[]{groupA,groupB,groupC};
        int records=0;
        if (!ShiftRows(sampleGroups,new HashSet<Folder>{groupB,groupC},-1,()=>records++) ||
            groupA.Order!=2 || groupB.Order!=0 || groupC.Order!=1 || records!=1)
            throw new Exception("multi move");
        if (!InsertRow(sampleGroups,groupA,groupB,false,()=>records++) ||
            groupA.Order!=0 || groupB.Order!=1 || records!=2 ||
            InsertRow(sampleGroups,groupB,groupA,true,()=>records++))
            throw new Exception("insert before");
        if (!InsertRow(sampleGroups,groupA,groupC,true,()=>records++) || groupA.Order!=2)
            throw new Exception("insert after");
        var firstLink = new Entry { Key="First",Target="https://example.org/a",GroupId=groupB.Id };
        var secondLink = new Entry { Key="Second",Target="https://example.org/b",GroupId=groupB.Id,Order=1 };
        w.data=new Catalog { Groups={groupA,groupB,groupC},Items={firstLink,secondLink} };
        Modal(w.EditAll,win=>
        {
            var host=(DockPanel)win.Content;
            var table=(DataGrid)host.Children.OfType<Border>().Single().Child;
            var left=host.Children.OfType<DockPanel>().Single(x=>x.Children.OfType<ListBox>().Any());
            var groups=left.Children.OfType<ListBox>().Single();
            var groupBar=left.Children.OfType<DockPanel>().Single();
            var linksBar=host.Children.OfType<WrapPanel>().Last();
            void Press(System.Windows.Controls.Panel bar,string name)
            {
                bar.Children.OfType<Button>().Single(b=>b.Content as string==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                win.UpdateLayout();
            }
            win.Width=740;
            win.Height=420;
            win.UpdateLayout();
            groups.SelectedIndex=1;
            win.UpdateLayout();
            if (Environment.GetEnvironmentVariable("QOLSTER_EDITOR_PREVIEW")=="1")
            {
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)host.ActualWidth,(int)host.ActualHeight,96,96,PixelFormats.Pbgra32);
                bitmap.Render(host);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(Path.Combine(Environment.GetEnvironmentVariable("QOLSTER_TEST_DIR"),"editor.png"));
                encoder.Save(file);
            }
            if (table.Items.Count!=2 || table.RowHeaderActualWidth<24 || linksBar.ActualHeight>50)
                throw new Exception("compact editor");
            try
            {
                var cell = new DataGridCellInfo(table.Items[0],table.Columns[0]);
                table.SelectedCells.Add(cell);
                Press(linksBar,"↓ 下へ");
                if (((Entry)table.Items[0]).Key!="Second" || !table.SelectedCells.Any(c=>((Entry)c.Item).Key=="First"))
                    throw new Exception("link button");
                Press(groupBar,"↓ 下へ");
                if (((KeyValuePair<string,string>)groups.Items[1]).Value!="C" || groups.SelectedIndex!=2)
                    throw new Exception("group button");
            }
            finally { Press(host.Children.OfType<WrapPanel>().First(),"保存"); }
        });
        var reordered=Store.Read<Catalog>(Store.Raw(Links));
        if(reordered.Groups.Single(g=>g.Name=="B").Order!=1 || reordered.Items.Single(i=>i.Key=="Second").Order!=0)
            throw new Exception("saved order");
        var parentGroup = new Folder { Name="Z",Order=0 };
        var childGroup = new Folder { Name="Child",ParentId=parentGroup.Id };
        var otherGroup = new Folder { Name="A",Order=1 };
        var parentLink = new Entry { Key="Z",GroupId=parentGroup.Id,Target="Z" };
        var popular = new Entry { Key="A",GroupId=parentGroup.Id,Target="A",Order=1 };
        w.data = new Catalog { Groups={otherGroup,parentGroup,childGroup},Items={
            new Entry { Key="Root", Target="root" }, parentLink,
            new Entry { Key="Other", Target="other",GroupId=otherGroup.Id },
            popular,new Entry { Key="Nested",Target="child",GroupId=childGroup.Id }
        }};
        w.used[popular.Id]=new Usage { Count=5,Last=10 };
        foreach (var mode in new[]{"manual","name","recent","frequent"})
        {
            w.opt.SortMode=mode;
            w.closed.Clear();
            w.query.Clear();
            w.Render();
            var expectedIds = w.list.Items.Cast<ListViewItem>().Select(x=>(Row)x.Tag)
                .Where(x=>x.Item!=null).Select(x=>x.Id).ToArray();
            Modal(w.EditAll,win=>
            {
                var host=(DockPanel)win.Content;
                var table=(DataGrid)host.Children.OfType<Border>().Single().Child;
                var groups=host.Children.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<ListBox>()).Single();
                string[] Actual()=>table.Items.Cast<Entry>().Select(e=>e.Id).ToArray();
                if (!Actual().SequenceEqual(expectedIds)) throw new Exception("all groups order: "+mode);
                groups.SelectedIndex=groups.Items.Cast<KeyValuePair<string,string>>().ToList().FindIndex(p=>p.Key==parentGroup.Id);
                if (!Actual().SequenceEqual(expectedIds.Where(id=>id==popular.Id||id==parentLink.Id))) throw new Exception("one group: "+mode);
                groups.SelectedItems.Add(groups.Items.Cast<KeyValuePair<string,string>>().Single(p=>p.Key==otherGroup.Id));
                if (!Actual().SequenceEqual(expectedIds.Where(id=>w.data.Items.Any(x=>x.Id==id && (x.GroupId==parentGroup.Id||x.GroupId==otherGroup.Id)))))
                    throw new Exception("multi group: "+mode);
                var tools = host.Children.OfType<WrapPanel>().Last();
                var up = tools.Children.OfType<Button>().First();
                void CheckGrip(bool locked)
                {
                    win.UpdateLayout();
                    if (up.IsEnabled == locked || table.RowHeaderTemplate != win.FindResource(locked ? "EditorLock" : "EditorGrip"))
                        throw new Exception("editor grip " + mode);
                }
                CheckGrip(mode!="manual");
                if ((groups.Tag as string=="Locked")!=(mode=="name")) throw new Exception("folder grip");
                table.Items.SortDescriptions.Add(new System.ComponentModel.SortDescription("Key",System.ComponentModel.ListSortDirection.Ascending));
                CheckGrip(true);
                tools.Children.OfType<Button>().Single(b=>b.Content as string=="手動順").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                CheckGrip(false);
                if(groups.Tag!=null) throw new Exception("folder unlock");
            });
        }
        w.CheckFixes(app, Modal);
        w.CheckExtras();
        w.quitting = true;
        w.Close();
    }
}
static class Tests
{
    static void CheckProtection()
    {
        var root = Directory.CreateDirectory("protection").FullName;
        var links = Path.Combine(root, "links.yaml");
        var settings = Path.Combine(root, "settings.yaml");
        var catalog = new Catalog { Items = { new Entry { Key = "sample", Target = "sample.txt" } } };
        var options = new Options { FontSize = 14 };
        var raw = Store.Write(links, catalog, null, protectLinks: true);
        Store.Write(settings, options, null);
        File.Delete(links);
        File.Delete(settings);
        if (DataLocation.IsNew(root)) throw new Exception("backups ignored");
        var loaded = SettingsFile.Load(settings, out var prefs, () => false, out var restored);
        if (!restored || loaded.FontSize != 14) throw new Exception("missing settings");
        if (SettingsFile.LoadLinks(links, out _, out restored).Items.Count != 1 || !restored)
            throw new Exception("missing links");
        File.WriteAllText(links + ".damaged-user", "keep");
        for (int i = 0; i < 5; i++)
        {
            File.WriteAllText(links, "items: [");
            if (SettingsFile.LoadLinks(links, out _, out restored).Items.Single().Key != "sample" || !restored)
                throw new Exception("damaged links");
        }
        if (Directory.GetFiles(root, "links.yaml.damaged-*").Length != 4 || !File.Exists(links + ".damaged-user"))
            throw new Exception("backup retention");
        File.WriteAllText(links, "version: 99\nitems: []");
        try { SettingsFile.LoadLinks(links, out _, out _); throw new Exception("future links"); }
        catch (NotSupportedException) { }
        File.WriteAllText(links, raw);
        var zip = Path.Combine(root, "data.zip");
        new DataArchive(new Catalog(), new Options { FontSize = 17 }).Export(zip);
        var archive = DataArchive.Read(zip);
        try { archive.Apply(root, "conflict", prefs, options); throw new Exception("import conflict"); }
        catch (ChangedOutsideException) { }
        using (var held = File.Open(settings, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            try { archive.Apply(root, raw, prefs, options); throw new Exception("locked settings"); }
            catch (IOException) { }
        }
        if (Store.Raw(links) != raw || Store.Raw(settings) != prefs) throw new Exception("import rollback");
        archive.Apply(root, raw, prefs, options);
        var before = DataArchive.Read(Directory.GetFiles(Path.Combine(root, "backup", "data")).First());
        if (before.Links.Items.Count != 1 || before.Settings.FontSize != 14 ||
            Store.Read<Options>(Store.Raw(settings)).FontSize != 17 || Store.Read<Catalog>(Store.Raw(links)).Items.Count != 0)
            throw new Exception("import and backup");
        using (var invalid = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Update))
            invalid.CreateEntry("../extra");
        try { DataArchive.Read(zip); throw new Exception("unexpected file"); }
        catch (InvalidDataException) { }
    }
    static void CheckStability()
    {
        CheckProtection();
        try { new Options { Shortcuts = { ["edit"] = "F1" } }.Check(); throw new Exception("duplicate keys"); }
        catch (InvalidDataException) { }
        var home = Directory.CreateDirectory("sample-install").FullName;
        if (!DataLocation.IsNew(home)) throw new Exception("new install");
        var links = Path.Combine(home, "links.yaml");
        File.WriteAllText(links, "sample");
        if (DataLocation.IsNew(home) || DataLocation.Resolve(home) != home) throw new Exception("legacy location");
        DataLocation.Select(home, true);
        if (DataLocation.Resolve(home) != DataLocation.UserFolder) throw new Exception("user location");
        DataLocation.Select(home, false);
        if (DataLocation.Resolve(home) != home || File.ReadAllText(links) != "sample") throw new Exception("portable location");
        const string file = "migration.yaml", old = "font_size: 15\n";
        File.WriteAllText(file, old);
        static bool NoPrompt() => throw new Exception("unexpected reset prompt");
        var options = SettingsFile.Load(file, out var raw, NoPrompt, out _);
        if (options.FontSize != 15 || options.Diagnostics || !options.Animate ||
            Store.Raw(file + ".original") != old || !raw.StartsWith("# settings-schema: 1"))
            throw new Exception("defaults or original backup");
        options.Diagnostics = true;
        var saved = Store.Write(file, options, raw);
        if (!Store.Read<Options>(saved).Diagnostics || Store.Raw(file + ".previous") != raw)
            throw new Exception("diagnostic flag");
        File.WriteAllText(file, "bad: [");
        var restored = SettingsFile.Load(file, out var recoveredText, NoPrompt, out var recovered);
        if (!recovered || !restored.Diagnostics || recoveredText != saved || Store.Raw(file) != saved ||
            Store.Raw(Directory.GetFiles(".", file+".damaged-*").Single()) != "bad: [")
            throw new Exception("last good recovery");
        File.WriteAllText(file, "");
        File.WriteAllText(file + ".lastgood", "# settings-schema: 99\n" + old);
        restored = SettingsFile.Load(file, out _, NoPrompt, out _);
        if (restored.Diagnostics || restored.FontSize != 15) throw new Exception("previous recovery");
        File.WriteAllText(file, "bad: [");
        File.WriteAllText(file + ".lastgood", "bad: [");
        File.WriteAllText(file + ".previous", "bad: [");
        restored = SettingsFile.Load(file, out _, NoPrompt, out _);
        if (restored.FontSize != 15 || Directory.GetFiles(".", file+".damaged-*").Length != 3)
            throw new Exception("original recovery");
        foreach (var suffix in new[] { "", ".lastgood", ".previous", ".original" })
            File.WriteAllText(file + suffix, "bad: [");
        try { SettingsFile.Load(file, out _, () => false, out _); throw new Exception("decline"); }
        catch (OperationCanceledException) { }
        if (Store.Raw(file) != "bad: [") throw new Exception("changed after decline");
        SettingsFile.Load(file, out _, () => true, out recovered);
        if (!recovered || Store.Raw(file) != Store.Raw(file + ".lastgood")) throw new Exception("reset");
        foreach (var invalid in new[] { "font_size: 999", "geometry:", "geometry: 99999999999x320", "editor_geometry:", "accent_color:" })
        {
            File.WriteAllText(file, invalid);
            SettingsFile.Load(file, out _, NoPrompt, out recovered);
            if (!recovered || Store.Raw(file + ".lastgood").Contains("99999999999")) throw new Exception("invalid option recovery: " + invalid);
        }
        new Options { Geometry = "480x320+-1920+5", EditorGeometry = "" }.Check();
        var future = "# settings-schema: 99\n" + old;
        File.WriteAllText(file, future);
        try { SettingsFile.Load(file, out _, NoPrompt, out _); throw new Exception("future schema"); }
        catch (NotSupportedException) { }
        if (Store.Raw(file) != future) throw new Exception("future overwritten");

        DiagnosticsLog.Configure(false);
        DiagnosticsLog.Write(DiagnosticsLog.Event.Start);
        if (Directory.Exists("logs")) throw new Exception("disabled logging");
        DiagnosticsLog.Configure(true);
        DiagnosticsLog.Write(DiagnosticsLog.Event.Error, new IOException("secret-path"));
        var log = Directory.GetFiles("logs").Single();
        if (File.ReadAllText(log).Contains("secret-path")) throw new Exception("private log");
        File.AppendAllText(log, "private-registration\n");
        File.WriteAllText("logs/events-20000101.log", "");
        DiagnosticsLog.Configure(false);
        var report = DiagnosticsLog.Report();
        if (!report.Contains("Error 0x") || report.Contains("private-registration") ||
            File.Exists("logs/events-20000101.log")) throw new Exception("report or retention");
    }

    public static void Run()
    {
        var dir = Environment.GetEnvironmentVariable("QOLSTER_TEST_DIR");
        if (dir == null || !Directory.Exists(dir))
            return;
        try
        {
            Directory.SetCurrentDirectory(dir);
            var testPath = Directory.CreateTempSubdirectory("qolster-ui").FullName;
            foreach (var name in new[] { "links.yaml", "settings.yaml" })
                File.Copy(Path.Combine(dir, name), Path.Combine(testPath, name));
            Directory.SetCurrentDirectory(testPath);
            var versions = new[]{"1.0.0-beta.1","1.0.0-beta.9","1.0.0-beta.10","1.0.0-rc.1","1.0.0","1.0.1","1.1.0","2.0.0"};
            if (!versions.Reverse().Select(ReleaseVersion.Parse).Order().Select(v=>v.ToString()).SequenceEqual(versions))
                throw new Exception("release order");
            foreach (var invalid in new[]{"1.0","1.0.0.1","1.0.0-beta.0","1.0.0-beta.01","1.0.0-rc","1.0.0-beta.1x","01.0.0"})
                if (ReleaseVersion.TryParse(invalid, out _)) throw new Exception("invalid version");
            if (ReleaseVersion.Parse("1.1.0-beta.1").CanUpdateFrom(ReleaseVersion.Parse("1.0.0")) ||
                !ReleaseVersion.Parse("1.0.0").CanUpdateFrom(ReleaseVersion.Parse("1.0.0-rc.2")))
                throw new Exception("release channel");
            CheckStability();
            Launcher.CheckUI();
            Directory.SetCurrentDirectory(dir);
            var links = Store.Read<Catalog>(File.ReadAllText(Path.Combine(dir, "links.yaml")));
            var settings = Store.Read<Options>(File.ReadAllText(Path.Combine(dir, "settings.yaml")));
            if (links.Rows(settings, "kin", new()).Count() != 2 || links.Rows(settings, "勤怠", new()).Any())
                throw new Exception("search");
            Store.Write(Path.Combine(dir, "out.yaml"), links, null);
            Store.Write(Path.Combine(dir, "prefs.yaml"), settings, null);
            File.WriteAllText(Path.Combine(dir, "result.txt"), "OK");
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(dir, "result.txt"), e.ToString()); Environment.ExitCode = 1; }
    }
}

#endif




