#if DEBUG
partial class Launcher
{
    static IEnumerable<T> Parts<T>(DependencyObject node) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
        {
            if (child is T match) yield return match;
            foreach (var part in Parts<T>(child)) yield return part;
        }
    }
    static void Click(Window window, string label) =>
        Parts<Button>(window).Single(b => b.Content as string == label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    void CheckContextMenu()
    {
        static bool Has(ItemsControl menu, string name) => menu.Items.OfType<MenuItem>()
            .Any(m => (m.Header as string ?? (m.Header as TextBlock)?.Text) == name);
        ContextMenu For(string target) => Popup(new Row(null, new Entry { Key = "test", Target = target }, 0, false));
        var exe = For(Environment.ProcessPath);
        var folder = For(Path.GetFullPath("."));
        var web = For("https://example.org/");
        var file = For(Path.GetFullPath("sample.csv"));
        var blank = Popup(null);
        if (!Has(exe, "管理者として実行") || !Has(exe, "場所を開く") || !Has(file, "パスをコピー")
            || Has(file, "管理者として実行") || !Has(folder, "フォルダーの中身") || Has(folder, "場所を開く")
            || Has(web, "場所を開く") || !Has(web, "URLをコピー") || !Has(blank, "新規リンク登録")
            || Has(blank, "開く") || Has(exe, "すべて展開"))
            throw new Exception("context menu targets");
        var parent = new Folder { Name = "開発", LabelColor = "#0099FF" };
        var child = new Folder { Name = "資料", ParentId = parent.Id };
        var link = new Entry { Key = "仕様", Keyword = "spec", Target = "https://example.org/", GroupId = child.Id };
        Save(new Catalog { Groups = { child, parent }, Items = { link } }, parent.Id);
        var row = new Row(parent, null, 0, true);
        var menu = Popup(row);
        if (!Has(menu, "サブグループを追加") || Has(menu, "開く")
            || Destinations(parent.Id).Any(id => id != null)) throw new Exception("group commands");
        var bar = (System.Windows.Controls.Primitives.UniformGrid)((MenuItem)menu.Items[0]).Header;
        if (bar.Children.Count != 3) throw new Exception("quick actions");
        ((Button)bar.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var clone = data.Groups.Single(g => g.Name == "開発 のコピー");
        var nested = data.Groups.Single(g => g.ParentId == clone.Id);
        if (clone.LabelColor != parent.LabelColor || data.Items.Single(x => x.GroupId == nested.Id).Keyword != "spec"
            || !Has(Popup(null), "直前の変更を元に戻す")) throw new Exception("copy subtree");
        UndoChange();
        if (data.Groups.Count != 2 || previousChange != null) throw new Exception("undo subtree");
        bool locked = opt.LockMainOrder;
        try
        {
            opt.LockMainOrder = false;
            var move = Popup(new Row(null, link, 1, true)).Items.OfType<MenuItem>()
                .Single(m => m.Header as string == "グループへ移動");
            move.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, move));
            if (!Has(move, "（最上位）") || !Has(move, parent.Name) || Has(move, data.PathOf(child.Id)))
                throw new Exception("move destinations");
            var dest = move.Items.OfType<MenuItem>().Single(m => (m.Header as TextBlock)?.Text == parent.Name);
            dest.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            if (data.Items.Single().GroupId != parent.Id) throw new Exception("move from menu");
            UndoChange();
        }
        finally { opt.LockMainOrder = locked; }
        Duplicate(new Row(null, link, 1, true));
        Duplicate(new Row(null, link, 1, true));
        if (data.Items.Count != 3 || data.Items.Last().Key != "仕様 のコピー (2)") throw new Exception("copy suffix");
        Reload();
        if (previousChange != null) throw new Exception("stale undo");
    }

    // 呼び出しキーを他のアプリが使っているときと、メイン操作と重なっているときの案内。
    void CheckCallKeyNotices(Application app, Action<Action, Action<Window>> modal)
    {
        // 設定画面を開いて操作し、閉じた後に案内が出たかを返す。
        bool NotifiedAfterClose(Action<Window> exercise)
        {
            bool shown = false;
            modal(Preferences, popup =>
            {
                exercise(popup);
                Dispatcher.InvokeAsync(() =>
                {
                    var notice = app.Windows.Cast<Window>().FirstOrDefault(x => x.Title == "お知らせ");
                    shown = notice != null;
                    notice?.Close();
                }, DispatcherPriority.ApplicationIdle);
            });
            Dispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
            return shown;
        }
        bool Warned(Window popup) => Parts<TextBlock>(popup).Single(t => t.Text.Contains("Ctrl+Alt+Shift+9 を登録できません")).Visibility == Visibility.Visible;
        bool Notified(Action action)
        {
            bool shown = false, done = false;
            Dispatcher.InvokeAsync(() =>
            {
                var popup = app.Windows.Cast<Window>().FirstOrDefault(x => x.Title == "お知らせ");
                shown = popup != null;
                popup?.Close();
                done = true;
            }, DispatcherPriority.ApplicationIdle);
            action();
            if (!done) Dispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
            return shown;
        }
        var current = opt;
        opt = Store.Clone(opt);
        KeyBindings.SetGlobal(opt, "Ctrl+Alt+Shift+9");
        RegisterHotKey(IntPtr.Zero, 77, 0x4007, '9');
        testing = false;
        try
        {
            if (RegisterCallKey(opt, 2)) throw new Exception("call key is not in use");
            if (!Notified(() => BindKey())) throw new Exception("call key notice");
            listening = new KeyField(this, true, KeyBindings.Global(opt));
            if (Notified(StopCapture) || listening != null) throw new Exception("notice while changing the call key");
            if (NotifiedAfterClose(popup => { if (!Warned(popup)) throw new Exception("call key warning"); }))
                throw new Exception("repeated call key notice");
            // 空いたキーは設定を開くだけで登録し直し、警告も出さない。
            UnregisterHotKey(IntPtr.Zero, 77);
            if (NotifiedAfterClose(popup => { if (Warned(popup) || callKeyFailed) throw new Exception("stale call key warning"); }))
                throw new Exception("needless call key notice");
            // 入力待ちの間に他のアプリが使い始めた場合は、閉じた後にも知らせる。
            if (!NotifiedAfterClose(popup =>
            {
                var field = Parts<KeyField>(popup).First();
                field.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                RegisterHotKey(IntPtr.Zero, 77, 0x4007, '9');
                field.Receive(Key.Escape, ModifierKeys.None);
                if (!Warned(popup)) throw new Exception("lost call key warning");
            })) throw new Exception("lost call key notice");
        }
        finally
        {
            testing = true;
            callKeyFailed = callKeyNoticed = false;
            UnregisterHotKey(handle, 1);
            UnregisterHotKey(handle, 2);
            UnregisterHotKey(IntPtr.Zero, 77);
        }
        foreach (var (key, clash) in new[] { ("Ctrl+Q", true), ("Ctrl+Alt+Q", false) })
        {
            KeyBindings.SetGlobal(opt, key);
            if (Notified(Preferences) != clash) throw new Exception("duplicate call key notice " + key);
            pages.Single().Close();
        }
        opt = current;
    }

    // 保存中に終了した DB。コミット前の内容とジャーナルを写して作る。
    static void CheckInterruptedHistory()
    {
        [DllImport("winsqlite3.dll")] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr db, int flags, IntPtr vfs);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_exec(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, IntPtr callback, IntPtr state, IntPtr error);
        [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
        const string file = UsageHistory.FileName, journal = file + "-journal";
        void Copy(string from, string to)
        {
            using var input = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var output = File.Create(to);
            input.CopyTo(output);
        }
        File.Move(file, "saved.db");
        UsageHistory.Save("first", new Usage { Count = 1, Last = 1 }, []);
        // 開くのに失敗しても接続は作られるため、必ず閉じる。
        int opened = sqlite3_open_v2(Path.GetFullPath(file), out var db, 2, IntPtr.Zero);
        try
        {
            if (opened != 0) throw new Exception("open history");
            foreach (var sql in new[] {
                "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i<2000) INSERT INTO usage SELECT 'id'||i||hex(zeroblob(60)),1,1 FROM n",
                "PRAGMA cache_size=5", "BEGIN IMMEDIATE", "UPDATE usage SET launches=2" })
                if (sqlite3_exec(db, sql, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0) throw new Exception("prepare history");
            Copy(file, "crashed.db");
            Copy(journal, "crashed.db-journal");
        }
        finally { sqlite3_close(db); }
        File.Move("crashed.db", file, true);
        File.Move("crashed.db-journal", journal, true);
        var usage = UsageHistory.Load();
        if (usage.Count != 2001 || usage.Values.Any(x => x.Count != 1) || File.Exists(journal)) throw new Exception("interrupted history");
        File.Move("saved.db", file, true);
    }

    void CheckFixes(Application app, Action<Action, Action<Window>> modal)
    {
        Exception failed = null;
        string external = null;
        // 次に開く確認画面のボタンを押す。
        void Answer(string title, string label) => Dispatcher.InvokeAsync(() =>
        {
            var popup = app.Windows.Cast<Window>().FirstOrDefault(x => x.Title == title);
            try { Click(popup ?? throw new Exception("missing " + title), label); }
            catch (Exception e) { failed = e; popup?.Close(); }
        }, DispatcherPriority.ApplicationIdle);
        void Pump(Func<bool> done, string name)
        {
            var loop = new DispatcherFrame();
            int ticks = 0;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (_, _) => { if (done() || ++ticks > 250) { timer.Stop(); loop.Continue = false; } };
            timer.Start();
            Dispatcher.PushFrame(loop);
            if (!done()) throw new Exception("timeout: " + name);
        }

        var here = Path.GetFullPath(".");
        var lost = new Entry { Key = "Lost", Target = Path.Combine(here, "lost.exe") };
        var keep = new Entry { Key = "Keep", Target = "https://example.com/" };
        opt.SortMode = "manual";
        query.Clear();
        CheckContextMenu();
        Save(new Catalog { Items = { lost, keep } }, keep.Id);
        if (Current?.Id != keep.Id) throw new Exception("selected item");
        running = true;
        try
        {
            modal(() => OpenDropped(lost, ["a.txt"]), popup => { Answer("確認", "はい"); Click(popup, "登録を削除"); });
            if (failed != null) throw failed;
            if (data.Items.Single().Key != "Keep") throw new Exception("deleted another item");

            UndoChange();
            if (data.Items.Count != 2 || !data.Items.Any(i => i.Id == lost.Id)) throw new Exception("undo delete");
            Save(new Catalog { Items = { keep } }, keep.Id);
            external = raw + "# external\n";
            modal(EditAll, popup =>
            {
                File.WriteAllText(Links, external);
                Answer("外部で変更されています", "編集に戻る");
                Click(popup, "保存");
                if (Store.Raw(Links) != external) throw new Exception("overwritten without consent");
                Answer("外部で変更されています", "上書き保存");
                Click(popup, "保存");
            });
            if (failed != null) throw failed;
            CheckCallKeyNotices(app, modal);
        }
        finally { running = false; }
        if (Store.Raw(Links) != raw || raw.Contains("# external") ||
            Store.Raw(Directory.GetFiles(".", Links + ".external-*").Single()) != external)
            throw new Exception("editor conflict");

        var exe = Environment.ProcessPath;
        if (ShellStart(exe, true).WorkingDirectory != Path.GetDirectoryName(exe) || ShellStart("https://example.com/", false).WorkingDirectory != "" ||
            DropStart(exe, []).WorkingDirectory != Path.GetDirectoryName(exe)) throw new Exception("working directory");

        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        var desktop = GetShellWindow();
        if (Desktop(new WindowInteropHelper(this).Handle) || desktop != IntPtr.Zero &&
            (!Desktop(desktop) || WindowMap().Values.Any(x => Desktop(x.Window)))) throw new Exception("desktop window");

        // 先頭が \\ のパスはネットワークと同じ経路を通る。
        // 実際の画面操作と同じく、待機後は画面のスレッドに戻す。
        var context = System.Threading.SynchronizationContext.Current;
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        var share = @"\\?\" + here;
        using (var gate = new System.Threading.ManualResetEventSlim())
        {
            Found Slow(string path) { gate.Wait(5000); return Look(path); }
            var first = Probe(share, Slow);
            if (first.IsCompleted || status.Text != Checking) throw new Exception("blocking probe");
            gate.Set();
            Pump(() => first.IsCompleted, "probe");
            if (first.Result is not { Folder: true, File: false } || status.Text == Checking) throw new Exception("probe result");
            gate.Reset();
            var second = Probe(share, Slow);
            Dismiss();
            gate.Set();
            Pump(() => second.IsCompleted, "cancelled probe");
            if (second.Result != null) throw new Exception("probe after dismiss");
            Show();
        }
        var menu = Popup(new Row(null, new Entry { Key = "Share", Target = share }, 0, false));
        Pump(() => menu.Items.OfType<MenuItem>().Any(m => m.Header is TextBlock { Text: "フォルダーの中身" }), "share menu");
        if (menu.Items.OfType<MenuItem>().Any(m => m.Header as string == Checking)) throw new Exception("share placeholder");
        System.Threading.SynchronizationContext.SetSynchronizationContext(context);

        SaveOnSessionEnd(app);
        opt.FontSize = 17;
        opt.PreserveGroupExpansion = true;
        Save(new Catalog { Groups = { new Folder { Name = "G" } }, Items = { keep } });
        closed = [data.Groups[0].Id];
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var args = Activator.CreateInstance(typeof(SessionEndingCancelEventArgs), flags, null, [ReasonSessionEnding.Logoff], null);
        typeof(Application).GetMethod("OnSessionEnding", flags).Invoke(app, [args]);
        if (Store.Read<Options>(Store.Raw(Settings)).FontSize != 17 || Store.Read<Catalog>(Store.Raw(Links)).Groups[0].Expanded)
            throw new Exception("session end");
        opt.PreserveGroupExpansion = false;
    }
    void CheckExtras()
    {
        var g=new Folder{Name="Tiles",IconView=true,LabelColor="#123abc"};
        var form=new Form(this,"グループ修正",page:true);
        var save=GroupLook(form,g);
        save(g);
        var panel=new DockPanel();
        AddLabel(panel,g);
        if(g.LabelColor!="#123ABC" || panel.Children.Count!=1 || ValidLabel("#00HH00")) throw new Exception("custom label");
        foreach(var p in LabelPalette.Skip(1))
            if(!ValidLabel(p.Hex)) throw new Exception("palette");
        data=new Catalog { Groups={g}, Items={
            new Entry{Key="One",Keyword="one",Target=Environment.ProcessPath,GroupId=g.Id},
            new Entry{Key="Two",Target="two",GroupId=g.Id},
            new Entry{Key="Root",Target="root"}
        }};
        closed.Clear();
        query.Clear();
        opt.SortMode="manual";
        opt.ShowRunning=true;

        Width=600;
        Render();
        UpdateLayout();
        var tiles=list.Items.OfType<TileItem>().ToArray();
        if(tiles.Length!=2 || tiles[1].TranslatePoint(new Point(),list).X<=tiles[0].TranslatePoint(new Point(),list).X)
            throw new Exception("tile layout");
        runningWindows[AppKey(Environment.ProcessPath)]=new LiveWindow((IntPtr)1,123);
        RefreshRunningMarks();
        if(!runningMarks.Keys.Any(m=>m.Visibility==Visibility.Visible)) throw new Exception("running dot");
        query.Text="one";
        Render();
        if(list.Items.OfType<TileItem>().Any() || list.Items.Count==0) throw new Exception("tile search");
        query.Clear();
        var dir=Directory.CreateDirectory(Path.Combine(Environment.GetEnvironmentVariable("QOLSTER_TEST_DIR"),"media")).FullName;
        var file=Path.Combine(dir,"one.gif");
        File.WriteAllBytes(file,Convert.FromHexString("47494638396101000100800000000000FFFFFF21F90400050000002C000000000100010000020244010021F90400050000002C00000000010001000002024C01003B"));
        File.Copy(file,Path.Combine(dir,"two.gif"));
        var menu=new MenuItem();
        FillPage(menu,BrowseEntries(dir),0);
        if(menu.Items.Count!=2) throw new Exception("folder menu");
        opt.BackgroundPath=file;
        opt.RandomBackground=false;
        opt.BackgroundBlur=4;
        SyncMedia(true);
        if(frameCount!=2 || !frames.IsEnabled || wallLayer.Effect is not System.Windows.Media.Effects.BlurEffect || wallLayer.Background != gifBrush) throw new Exception("GIF");
        int index=frameIndex;
        NextGifFrame();
        if(index==frameIndex) throw new Exception("GIF frame");
        Hide();
        if(frames.IsEnabled) throw new Exception("GIF pause");
        Show();
        if(!frames.IsEnabled) throw new Exception("GIF resume");
        void WaitForImage(string previous)
        {
            var loop=new DispatcherFrame();
            int ticks=0;
            var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(20) };
            timer.Tick+=(_,_)=>{
                if(activeBackground!=previous || ++ticks>100) { timer.Stop(); loop.Continue=false; }
            };
            timer.Start();
            Dispatcher.PushFrame(loop);
            if(activeBackground==previous || !frames.IsEnabled) throw new Exception("random background");
        }
        opt.BackgroundPath=dir;
        opt.RandomBackground=true;
        SyncMedia(true);
        WaitForImage(null);
        var first=activeBackground;
        Hide();
        Show();
        WaitForImage(first);
    }
}
#endif



