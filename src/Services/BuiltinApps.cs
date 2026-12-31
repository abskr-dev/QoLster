partial class Launcher
{
    const string AppPrefix = @"shell:AppsFolder\";
    const string BuiltinRoot = "Windows 標準アプリ";
    sealed record Builtin(string Category, string Name, string Keywords, params string[] Candidates);
    sealed record Detected(Builtin App, string Target, bool Registered);
    static readonly Builtin[] Builtins =
    [
        new("日常ツール", "電卓", "calc dentaku 電卓", @"%SystemRoot%\System32\calc.exe", @"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
        new("日常ツール", "メモ帳", "note notepad メモ帳", @"%SystemRoot%\System32\notepad.exe", @"shell:AppsFolder\Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"),
        new("日常ツール", "付箋", "sticky fusen 付箋", @"shell:AppsFolder\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe!App"),
        new("日常ツール", "クロック", "clock timer alarm 時計", @"shell:AppsFolder\Microsoft.WindowsAlarms_8wekyb3d8bbwe!App"),
        new("日常ツール", "エクスプローラー", "explorer folder ファイル", @"%SystemRoot%\explorer.exe"),
        new("日常ツール", "文字コード表", "charmap moji 文字", @"%SystemRoot%\System32\charmap.exe"),
        new("画像・音声", "ペイント", "paint mspaint ペイント", @"%LOCALAPPDATA%\Microsoft\WindowsApps\mspaint.exe", @"shell:AppsFolder\Microsoft.Paint_8wekyb3d8bbwe!App"),
        new("画像・音声", "フォト", "photo photos フォト", @"shell:AppsFolder\Microsoft.OneDrive.Photos_8wekyb3d8bbwe!OneDrive.App", @"shell:AppsFolder\Microsoft.Windows.Photos_8wekyb3d8bbwe!App"),
        new("画像・音声", "Snipping Tool", "snip ss capture スクショ", @"shell:AppsFolder\Microsoft.ScreenSketch_8wekyb3d8bbwe!App"),
        new("画像・音声", "カメラ", "camera カメラ", @"shell:AppsFolder\Microsoft.WindowsCamera_8wekyb3d8bbwe!App"),
        new("画像・音声", "メディア プレーヤー", "media player 動画", @"shell:AppsFolder\Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic"),
        new("画像・音声", "サウンド レコーダー", "rec recorder 録音", @"shell:AppsFolder\Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe!App"),
        new("画像・音声", "音量ミキサー", "vol mixer 音量", @"%SystemRoot%\System32\sndvol.exe"),
        new("ターミナル・開発", "Windows ターミナル", "wt terminal ターミナル", @"shell:AppsFolder\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App"),
        new("ターミナル・開発", "コマンド プロンプト", "cmd prompt コマンド", @"%SystemRoot%\System32\cmd.exe"),
        new("ターミナル・開発", "Windows PowerShell", "ps powershell", @"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"),
        new("ターミナル・開発", "Windows PowerShell ISE", "ise", @"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell_ise.exe"),
        new("ターミナル・開発", "WSL", "wsl linux", @"%SystemRoot%\System32\wsl.exe"),
        new("ターミナル・開発", "WSL 設定", "wslset wslsettings", @"%ProgramFiles%\WSL\wslsettings\wslsettings.exe"),
        new("設定・管理", "Windows 設定", "settings set 設定", @"shell:AppsFolder\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel"),
        new("設定・管理", "コントロール パネル", "control conpane コンパネ", @"%SystemRoot%\System32\control.exe"),
        new("設定・管理", "タスク マネージャー", "task taskmgr タスク", @"%SystemRoot%\System32\taskmgr.exe"),
        new("設定・管理", "リソース モニター", "res resmon リソース", @"%SystemRoot%\System32\resmon.exe"),
        new("設定・管理", "システム情報", "info msinfo32 情報", @"%SystemRoot%\System32\msinfo32.exe"),
        new("設定・管理", "Windows バージョン情報", "winver version", @"%SystemRoot%\System32\winver.exe"),
        new("設定・管理", "DirectX 診断ツール", "dx dxdiag", @"%SystemRoot%\System32\dxdiag.exe"),
        new("設定・管理", "ディスク クリーンアップ", "clean cleanmgr", @"%SystemRoot%\System32\cleanmgr.exe"),
        new("設定・管理", "Microsoft Store", "store ストア", @"shell:AppsFolder\Microsoft.WindowsStore_8wekyb3d8bbwe!App"),
        new("サポート・補助", "リモート デスクトップ接続", "rdp mstsc リモート", @"%SystemRoot%\System32\mstsc.exe"),
        new("サポート・補助", "クイック アシスト", "assist quickassist", @"shell:AppsFolder\MicrosoftCorporationII.QuickAssist_8wekyb3d8bbwe!App"),
        new("サポート・補助", "拡大鏡", "zoom magnify 拡大鏡", @"%SystemRoot%\System32\magnify.exe"),
        new("サポート・補助", "スクリーン キーボード", "osk keyboard キーボード", @"%SystemRoot%\System32\osk.exe"),
    ];

    const string InstalledRoot = "インストール済みアプリ";
    sealed record ShellEntry(string Id, string Name, string Executable = null);
    static List<ShellEntry> ShellApps()
    {
        var entries = new List<ShellEntry>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
        dynamic folder = shell.NameSpace("shell:AppsFolder");
        foreach (dynamic entry in folder.Items())
        {
            try
            {
                if (entry.Path is not string id || string.IsNullOrWhiteSpace(id) ||
                    entry.Name is not string name || string.IsNullOrWhiteSpace(name)) continue;
                string exe = null;
                try
                {
                    // 引数付きショートカットはシェルの起動方法を維持する。
                    if (entry.ExtendedProperty("System.Link.TargetParsingPath") is string path &&
                        path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && Path.IsPathFullyQualified(path) &&
                        !path.StartsWith(@"\\") && string.IsNullOrWhiteSpace(entry.ExtendedProperty("System.Link.Arguments") as string) &&
                        File.Exists(path)) exe = path;
                }
                catch (COMException) { }
                entries.Add(new ShellEntry(id,name.Trim(),exe));
            }
            catch (COMException) { }
        }
        return entries;
    }

    static List<Detected> DetectApps(Catalog catalog, HashSet<string> ids, Func<string,bool> exists)
    {
        var known = catalog.Items.Select(i=>SameKey(i.Target)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<Detected>();
        foreach (var app in Builtins)
        {
            var paths = app.Candidates.Select(Environment.ExpandEnvironmentVariables).ToArray();
            var target = paths.FirstOrDefault(s => s.StartsWith(AppPrefix,StringComparison.OrdinalIgnoreCase)
                ? ids.Contains(s[AppPrefix.Length..]) : exists(s));
            if (target != null)
                result.Add(new Detected(app,target,paths.Any(p=>known.Contains(SameKey(p)))));
        }
        return result;
    }

    static List<Entry> AddBuiltins(Catalog catalog, IEnumerable<Detected> selected)
    {
        Folder Group(string name,string parent)
        {
            var group = catalog.Groups.FirstOrDefault(g => g.ParentId == parent && g.Name.Trim() == name);
            if (group != null) return group;
            group = new Folder { Name = name, ParentId = parent, Order = catalog.Groups.Where(g=>g.ParentId==parent).Select(g=>g.Order).DefaultIfEmpty(-1).Max()+1 };
            catalog.Groups.Add(group);
            return group;
        }
        var added = new List<Entry>();
        var known = catalog.Items.Select(i=>SameKey(i.Target)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var row in selected)
        {
            if (row.Registered || !known.Add(SameKey(row.Target))) continue;
            var group = row.App.Category == InstalledRoot ? Group(InstalledRoot,null) : Group(row.App.Category, Group(BuiltinRoot,null).Id);
            var siblings = catalog.Items.Where(i=>i.GroupId==group.Id);
            var name = row.App.Name;
            for (int n=2; siblings.Any(i=>i.Key.Trim()==name); n++) name = $"{row.App.Name} ({n})";
            var item = new Entry { Key=name, Keyword=row.App.Keywords, Target=row.Target, GroupId=group.Id,
                Order=siblings.Select(i=>i.Order).DefaultIfEmpty(-1).Max()+1 };
            catalog.Items.Add(item);
            added.Add(item);
        }
        return added;
    }

    bool scanningApps;
    void RegisterWindowsApps() => RegisterWindowsApps(false);

    async void RegisterWindowsApps(bool firstRun)
    {
        if (scanningApps || Busy) return;
        scanningApps = true;
        string prior = status.Text;
        status.Text = "アプリを確認中…";
        try
        {
            var completion = new TaskCompletionSource<List<ShellEntry>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new System.Threading.Thread(() =>
            {
                try { completion.SetResult(ShellApps()); }
                catch (Exception ex) { completion.SetException(ex); }
            }) { IsBackground = true };
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            List<ShellEntry> entries;
            bool partial = false;
            try { entries = await completion.Task.WaitAsync(TimeSpan.FromSeconds(12)); }
            catch (Exception ex) { Debug.WriteLine(ex); entries = new(); partial = true; }
            if (quitting || Busy || !IsVisible) return;
            var ids = entries.Select(x=>x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var found = DetectApps(data,ids,File.Exists);
            var installed = InstalledApps(data,entries,found);
            if (found.Count + installed.Count == 0) { Notice("登録できるアプリが見つかりませんでした。"); return; }
            ChooseBuiltins(found,partial,installed,firstRun);
        }
        catch (Exception ex) { Warn(ex); }
        finally
        {
            scanningApps = false;
            if (status.Text == "アプリを確認中…") status.Text = prior;
        }
    }


    static List<Detected> InstalledApps(Catalog catalog,List<ShellEntry> entries,List<Detected> standard)
    {
        var aliases = new Dictionary<string,Detected>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in standard)
            foreach (var path in row.App.Candidates)
                aliases[Environment.ExpandEnvironmentVariables(path)] = row;
        var known = catalog.Items.Select(i=>SameKey(i.Target)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<Detected>();
        foreach (var entry in entries.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase))
        {
            var shell = AppPrefix + entry.Id;
            var target = entry.Executable ?? shell;
            if (!aliases.TryGetValue(shell,out var match))
                aliases.TryGetValue(target,out match);
            if (entry.Id.Equals("Microsoft.WSL",StringComparison.OrdinalIgnoreCase))
                match = standard.FirstOrDefault(x=>x.App.Name=="WSL");
            if (match != null) target = match.Target;
            string word = entry.Name.ToLowerInvariant() switch
            {
                "chatgpt" => "gpt chatgpt ai",
                "claude" => "claude cl ai",
                "muse" => "muse ai",
                "visual studio code" => "code vscode visual studio code",
                _ => entry.Name.ToLowerInvariant()
            };
            bool exists = match?.Registered == true || known.Contains(SameKey(shell)) || known.Contains(SameKey(target));
            result.Add(new Detected(new Builtin(InstalledRoot,entry.Name,match?.App.Keywords ?? word,target),target,exists));
        }
        var registered = result.Where(x=>x.Registered).Select(x=>x.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i=0;i<standard.Count;i++)
            if (registered.Contains(standard[i].Target)) standard[i] = standard[i] with { Registered=true };
        return result.DistinctBy(x=>x.Target,StringComparer.OrdinalIgnoreCase)
            .Select(x=>x with { Registered=registered.Contains(x.Target) }).ToList();
    }

    void ChooseBuiltins(List<Detected> found, bool incomplete, List<Detected> installed=null, bool firstRun=false)
    {
        installed ??= new();
        var form = new Form(this,"アプリの一括登録",620,acceptText:"登録");
        form.FixedHeight(640);
        var chosen = new Dictionary<string,Detected>(StringComparer.OrdinalIgnoreCase);
        if (firstRun)
            foreach (var row in found.Where(r => !r.Registered &&
                Path.GetFileName(r.Target).ToLowerInvariant() is "cmd.exe" or "powershell.exe" or "taskmgr.exe"))
                chosen.TryAdd(row.Target, row);
        var boxes = new List<(CheckBox Box,Detected Row)>();
        var sections = new List<Expander>();
        var counter = new TextBlock { VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(6) };
        var message = new TextBlock { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(3,4,3,8) };
        var search = new TextBox { Height=32,Padding=new Thickness(8,3,8,3) };
        System.Windows.Automation.AutomationProperties.SetName(search,"アプリ名・キーワードで検索");
        var emptyMessage = new TextBlock { Text="一致するアプリがありません",Margin=new Thickness(8) };
        bool other = found.Count==0;
        bool batching = false;
        Button native=null, apps=null, selectAll=null, clearAll=null;
        native = Btn("Windows 標準",()=>ShowTab(false));
        apps = Btn("インストール済み",()=>ShowTab(true));
        var top = new DockPanel { Margin=new Thickness(4,0,4,6) };
        var tabs = new StackPanel { Orientation=Orientation.Horizontal };
        tabs.Children.Add(native);
        tabs.Children.Add(apps);
        Attach(top,tabs,Dock.Top);
        var find = new DockPanel { Margin=new Thickness(3,4,3,2) };
        Attach(find,new TextBlock { Text="アプリ検索",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0) },Dock.Left);
        Attach(find,Btn("クリア",()=>{ search.Clear(); search.Focus(); }),Dock.Right);
        find.Children.Add(search);
        Attach(top,find,Dock.Top);
        selectAll = Btn("全選択",()=>Mark(true));
        clearAll = Btn("全解除",()=>Mark(false));
        selectAll.ToolTip="現在のタブの検索結果を選択";
        clearAll.ToolTip="両方のタブの選択をすべて解除";
        Attach(top,clearAll,Dock.Right);
        Attach(top,selectAll,Dock.Right);
        top.Children.Add(counter);
        DockPanel.SetDock(top,Dock.Top);
        form.Children.Insert(form.Children.Count-1,top);

        void Count()
        {
            if (batching) return;
            int shown = boxes.Count(x=>x.Box.Visibility==Visibility.Visible);
            counter.Text = $"表示 {shown} 件　選択 {chosen.Count} 件（両タブ合計）";
            emptyMessage.Visibility = shown==0 ? Visibility.Visible : Visibility.Collapsed;
            form.Confirm.IsEnabled = clearAll.IsEnabled = chosen.Count>0;
            selectAll.IsEnabled = boxes.Any(x=>x.Box.Visibility==Visibility.Visible && x.Box.IsEnabled && x.Box.IsChecked!=true);
        }
        void Mark(bool value)
        {
            batching=true;
            if (!value) chosen.Clear();
            foreach (var x in boxes)
                if (!x.Row.Registered && (!value || x.Box.Visibility==Visibility.Visible)) x.Box.IsChecked=value;
            batching=false;
            Count();
        }
        void Filter()
        {
            var words = search.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            foreach (var (box,row) in boxes)
            {
                var text = row.App.Name + " " + row.App.Keywords;
                box.Visibility = words.All(w=>text.Contains(w,StringComparison.OrdinalIgnoreCase)) ? Visibility.Visible : Visibility.Collapsed;
            }
            foreach (var section in sections)
            {
                bool any = ((StackPanel)section.Content).Children.Cast<CheckBox>().Any(b=>b.Visibility==Visibility.Visible);
                section.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                if (words.Length>0 && any) section.IsExpanded=true;
            }
            Count();
            form.ScrollToStart();
        }
        void ShowTab(bool installedTab)
        {
            other = installedTab;
            native.SetResourceReference(StyleProperty,other ? typeof(Button) : "Primary");
            apps.SetResourceReference(StyleProperty,other ? "Primary" : typeof(Button));
            form.body.Children.Clear();
            boxes.Clear();
            sections.Clear();
            message.Text = (other ? "選択したアプリは「インストール済みアプリ」に追加します。" :
                "「Windows 標準アプリ」の下に、選んだ項目を分類ごとに登録します。") +
                (incomplete ? "\nWindows のアプリ一覧を取得できませんでした。画面を開き直してください。" : "");
            form.body.Children.Add(message);
            form.body.Children.Add(emptyMessage);
            foreach (var category in (other ? installed : found).GroupBy(x=>x.App.Category))
            {
                var area = new StackPanel { Margin = new Thickness(other ? 4 : 20,3,4,5) };
                if (other) form.body.Children.Add(area);
                else
                {
                    var section = new Expander { Header=$"{category.Key} （{category.Count()}）", IsExpanded=true, Content=area, Margin=new Thickness(0,10,0,0) };
                    section.SetResourceReference(Control.ForegroundProperty,"Ink");
                    form.body.Children.Add(section);
                    sections.Add(section);
                }
                foreach (var row in category)
                {
                    var label = new DockPanel();
                    var word = new TextBlock { Text = row.App.Keywords.Split(' ')[0], MaxWidth=155, TextTrimming=TextTrimming.CharacterEllipsis, Margin = new Thickness(12,0,0,0) };
                    word.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
                    Attach(label,word,Dock.Right);
                    label.Children.Add(new TextBlock { Text=row.App.Name, TextTrimming=TextTrimming.CharacterEllipsis });
                    var box = new CheckBox { Content=label, IsChecked=row.Registered || chosen.ContainsKey(row.Target), IsEnabled=!row.Registered, Opacity=row.Registered ? .65 : 1, ToolTip=row.Target, Margin=new Thickness(2,5,2,5) };
                    System.Windows.Automation.AutomationProperties.SetName(box,row.Registered ? row.App.Name + "（登録済み）" : row.App.Name);
                    box.Checked += (_,_)=>{ chosen.TryAdd(row.Target,row); Count(); };
                    box.Unchecked += (_,_)=>{ chosen.Remove(row.Target); Count(); };
                    boxes.Add((box,row));
                    area.Children.Add(box);
                }
            }
            Filter();
        }
        search.TextChanged += (_,_)=>Filter();
        search.PreviewKeyDown += (_,e)=>{ if(e.Key==Key.Enter) e.Handled=true; };
        ShowTab(other);
        form.commit = () =>
        {
            var copy = Store.Clone(data);
            var added = AddBuiltins(copy,chosen.Values);
            if (added.Count == 0) throw new Exception("登録するアプリを選択してください。");
            SaveChange(copy, added[0].Id);
            foreach (var item in added)
            {
                closed.Remove(item.GroupId);
                if (copy.Groups.First(g=>g.Id==item.GroupId).ParentId is string parent) closed.Remove(parent);
            }
            query.Clear();
            Render(added[0].Id);
            status.Text = $"{added.Count} 件を登録しました";
        };
        form.Open();
    }
}


