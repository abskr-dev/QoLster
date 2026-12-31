partial class Launcher
{
    Point dragPoint; Row dragRow;
    static bool Web(string s) => Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "http" or "https";
    static string Kind(string s) => Web(s) || s.StartsWith("ftp:", StringComparison.OrdinalIgnoreCase) ? "url" : s.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || s.StartsWith("::") ? "shell" : "file";
    static bool Remote(string s) => s.Replace('/', '\\').StartsWith(@"\\") || Path.IsPathFullyQualified(s) && new DriveInfo(Path.GetPathRoot(s)).DriveType == DriveType.Network;
    static string Resolve(string target)
    {
        string s = target.Trim().Trim('"');
        if (Kind(s) != "file")
            return s;
        if (s.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            s = new Uri(s).LocalPath;
        if (Path.IsPathFullyQualified(s))
            return Path.GetFullPath(s);
        var path = Path.GetFullPath(s);
        return !Path.Exists(path) && Path.Exists(Path.Combine("local", s)) ? Path.GetFullPath(Path.Combine("local", s)) : path;
    }
    sealed record Found(bool File, bool Folder);
    static Found Look(string path) => File.Exists(path) ? new(true, false) : new(false, Directory.Exists(path));
    const string Checking = "接続先を確認中…";
    bool probing;
    int dismissals;
    // 応答しない共有フォルダーで画面を止めない。確認中に画面を隠したときは null を返して中止する。
    async Task<Found> Probe(string path, Func<string, Found> look = null)
    {
        look ??= Look;
        if (!Remote(path)) return look(path);
        if (probing) return null;
        probing = true;
        int started = dismissals;
        string prior = status.Text;
        status.Text = Checking;
        try
        {
            var found = await Task.Run(() => look(path));
            return quitting || Busy || started != dismissals ? null : found;
        }
        finally
        {
            probing = false;
            if (status.Text == Checking) status.Text = prior;
        }
    }
    static async void Run(Func<Task> work)
    {
        try { await work(); }
        catch (Exception e) { Warn(e); }
    }
    // ファイルはエクスプローラーと同じく、置いてあるフォルダーを作業フォルダーにして開く。
    static ProcessStartInfo ShellStart(string path, bool file) =>
        new(path) { UseShellExecute = true, WorkingDirectory = file ? Path.GetDirectoryName(path) : "" };
    void Launch(Entry item, bool admin = false) => Run(() => LaunchAsync(item, admin));
    async Task LaunchAsync(Entry item, bool admin)
    {
        var path = Resolve(item.Target);
        bool local = Kind(item.Target) == "file", file = false;
        if (admin && (!local || Remote(path)))
            throw new Exception("管理者実行はローカルファイルのみです。");
        if (local)
        {
            if (await Probe(path) is not { } found) return;
            if (!found.File && !found.Folder)
            {
                Missing(item, path);
                return;
            }
            file = found.File;
            if (admin && !file)
                throw new Exception("管理者実行はローカルファイルのみです。");
        }
        if (!admin && UseExisting(item)) return;
        var start = ShellStart(path, file);
        if (admin)
            start.Verb = "runas";
        Process.Start(start);
        Used(item);
        Dismiss();
    }
    void LocationOf() => Run(LocationAsync);
    async Task LocationAsync()
    {
        if (Current?.Item is not { } item || Kind(item.Target) != "file")
            return;
        string p = Resolve(item.Target);
        if (await Probe(p) is not { } found)
            return;
        if (found.Folder)
            Process.Start(ShellStart(p, false));
        else if (found.File)
            Process.Start("explorer.exe", "/select,\"" + p + "\"");
        else
        {
            Missing(item, p);
            return;
        }
        Dismiss();
    }
    static void OpenDir(string path)
    {
        if (!Directory.Exists(path))
            throw new Exception("フォルダーがありません。");
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    void RunCommand(CommandSpec cmd, Entry item)
    {
        string path = Resolve(item.Target);
        var map = new Dictionary<string, string> { { "{target}", item.Target }, { "{item_name}", item.Key }, { "{name}", Path.GetFileName(path) }, { "{parent}", Path.GetDirectoryName(path) ?? "" }, { "{extension}", Path.GetExtension(path) }, { "{stem}", Path.GetFileNameWithoutExtension(path) } };
        var p = new ProcessStartInfo(cmd.Executable) { UseShellExecute = false };
        foreach (var a in cmd.Arguments)
            p.ArgumentList.Add(a.Kind == "placeholder" ? map[a.Value] : a.Value);
        Process.Start(p);
        Used(item);
        Dismiss();
    }
    void Expand(bool open)
    {
        closed = open ? new() : data.Groups.Select(g => g.Id).ToHashSet();
        Render();
    }
    string Destination() => Current?.Group?.Id ?? Current?.Parent;
    void Delete() => Delete(Current);
    void Delete(Row r)
    {
        if (r == null || !Ask(r.Name + (r.Group == null ? " の登録を削除しますか？" : " を削除し、中身を親階層に移しますか？")))
            return;
        Change(d =>
        {
            d.Items.RemoveAll(i => i.Id == r.Id);
            d.Groups.RemoveAll(g => g.Id == r.Id);
            foreach (var i in d.Items.Where(i => i.GroupId == r.Id))
                i.GroupId = r.Parent;
            foreach (var g in d.Groups.Where(g => g.ParentId == r.Id))
                g.ParentId = r.Parent;
        });
    }
    void EditCurrent() => EditRow(Current);
    void EditRow(Row row)
    {
        if (row?.Item is { } i)
            Edit(i);
        else if (row?.Group is { } g)
            Group(g);
    }
    void Reorder(Row r, string parent, int position = int.MaxValue)
    {
        if (opt.LockMainOrder) return;
        closed.Remove(parent);
        Change(d =>
        {
            IOrdered moved;
            IEnumerable<IOrdered> siblings;
            if (r.Item != null)
            {
                var item = d.Items.First(i => i.Id == r.Id);
                item.GroupId = parent;
                (moved, siblings) = (item, d.Items.Where(i => i.GroupId == parent));
            }
            else
            {
                var group = d.Groups.First(g => g.Id == r.Id);
                group.ParentId = parent;
                (moved, siblings) = (group, d.Groups.Where(g => g.ParentId == parent));
            }
            var rows = siblings.Where(x => x != moved).OrderBy(x => x.Order).ToList();
            rows.Insert(Math.Clamp(position, 0, rows.Count), moved);
            Renumber(rows);
        }, r.Id);
    }
    static void Renumber(IEnumerable<IOrdered> rows)
    {
        int n = 0;
        foreach (var row in rows)
            row.Order = n++;
    }
    void Up(Row r)
    {
        if (r.Parent != null)
            Reorder(r, data.Groups.First(g => g.Id == r.Parent).ParentId);
    }
    void DropOn(object sender, DragEventArgs e)
    {
        e.Handled = true;
        ClearDrop();
        var dest = Under(e.OriginalSource)?.Tag as Row;
        if (e.Data.GetData(typeof(Row)) is Row r)
        {
            if (opt.LockMainOrder) { e.Effects = DragDropEffects.None; return; }
            if (dest?.Id == r.Id)
                return;
            var parent = dest?.Group?.Id ?? dest?.Parent;
            if (opt.SortMode != "manual" && parent == r.Parent)
            {
                status.Text = "並べ替えは、設定の並び順が「手動」のときに使えます。";
                return;
            }
            if (opt.SortMode == "manual" && dest?.Item != null && r.Item != null)
            {
                var seq = data.Items.Where(x => x.GroupId == dest.Parent && x.Id != r.Id).OrderBy(x => x.Order).ToList();
                int index = seq.FindIndex(x => x.Id == dest.Id);
                var li = Under(e.OriginalSource);
                if (e.GetPosition(li).Y > li.ActualHeight / 2)
                    index++;
                Reorder(r, dest.Parent, index);
            }
            else
                Reorder(r, parent);
        }
        else
        {
            e.Effects = e.AllowedEffects & DragDropEffects.Copy;
            if (e.Effects == DragDropEffects.None)
                return;
            var app = DropApp(dest, e.Data.GetDataPresent(DataFormats.FileDrop), e.KeyStates);
            if (app == null)
                Register(e.Data, dest?.Group?.Id ?? dest?.Parent);
            else if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
                Try(() => OpenDropped(app, files));
        }
    }
    bool Register(IDataObject obj, string group)
    {
        if (obj == null)
            return false;
        if (obj.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
        {
            AddFiles(files, group);
            return true;
        }
        var value = (obj.GetData(DataFormats.UnicodeText) as string)?.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(value) || value.Contains('\n') || Kind(value) == "file" && !Path.Exists(Resolve(value)))
            return false;
        Edit(null, value, group);
        return true;
    }
    void Keys(object s, KeyEventArgs e)
    {
        if (pages.Count > 0)
            return;
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = Keyboard.Modifiers;
        var r = Current;
        e.Handled = true;
        if (RunShortcut(k, mods)) return;
        if (mods == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            switch (k)
            {
                case Key.Right:
                case Key.Left:
                    Expand(k == Key.Right);
                    break;
                default:
                    e.Handled = false;
                    break;
            }
            return;
        }
        if (mods == ModifierKeys.Control)
        {
            switch (k)
            {
                case Key.V:
                    e.Handled = Register(Clipboard.GetDataObject(), Destination());
                    break;
                default:
                    e.Handled = false;
                    break;
            }
            return;
        }
        if (k == Key.Tab && mods is ModifierKeys.None or ModifierKeys.Shift)
        {
            NavigateTab(mods == ModifierKeys.Shift);
            return;
        }
        if (mods != ModifierKeys.None)
        {
            e.Handled = false;
            return;
        }
        switch (k)
        {
            case Key.Enter:
                OpenSelected();
                break;
            case Key.Escape:
                if (query.Text != "")
                    query.Clear();
                else
                    Dismiss();
                break;
            case Key.Delete:
                if (query.IsKeyboardFocusWithin)
                    e.Handled = false;
                else
                    Delete();
                break;
            case Key.Left:
            case Key.Right:
                if (query.IsKeyboardFocusWithin || r == null)
                    e.Handled = false;
                else if (r.Group != null && r.Open != (k == Key.Right))
                    Toggle(r);
                else if (k == Key.Right && r.Group != null)
                    MoveFocus(1);
                else if (k == Key.Left && r.Parent != null)
                    Render(r.Parent);
                break;
            default:
                e.Handled = false;
                break;
        }
    }
    void NavigateTab(bool reverse)
    {
        if (string.IsNullOrWhiteSpace(query.Text))
        {
            if (query.IsKeyboardFocusWithin && list.Items.Count > 0)
                MoveFocus(0);
            else
                query.Focus();
            return;
        }

        int count = list.Items.Count;
        int index = list.SelectedIndex;
        if (index < 0 && reverse)
            index = 0;
        for (int n = 0; n < count; n++)
        {
            index = (index + (reverse ? -1 : 1) + count) % count;
            var candidate = (ListViewItem)list.Items[index];
            if (((Row)candidate.Tag).Item == null)
                continue;
            bool inList = list.IsKeyboardFocusWithin;
            list.SelectedIndex = index;
            list.ScrollIntoView(candidate);
            if (inList)
                candidate.Focus();
            return;
        }
    }

    void Help() => Notice("項目はキーワードで検索します。名称は表示用です。\nTab / Shift+Tab：次へ・前へ　Enter：開く　@：場所を開く\nCtrl+V：登録　Delete：削除　Esc：検索解除・非表示\nCtrl+Shift+左右：全展開・折り畳み　Ctrl+ホイール：拡大縮小\nexe にドロップ：アプリで開く　余白にドロップ：登録\nドラッグ：移動・並べ替え（ロック解除時）\n\n" +
        string.Join("\n", KeyBindings.Actions.Select(a => Shortcut(a.Id) + "　" + a.Label)), "ヘルプ   " + AppTitle);
}



