using System.IO.Pipes;
using System.Text;
using Microsoft.Win32;
partial class Launcher
{
    // 利用者が確認画面で「いいえ」を選んだとき。メッセージは出さず、元の画面に戻る。
    class Cancelled : Exception { }
    Dictionary<string, Usage> used = new();
    bool historyUnavailable;
    void LoadUsage()
    {
        try
        {
            used = UsageHistory.Load();
            historyUnavailable = false;
        }
        catch (Exception) { historyUnavailable = true; }
    }
    // 履歴を保存できなくても、リンクを開く操作は止めない。
    void Used(Entry item)
    {
        if (historyUnavailable)
        {
            LoadUsage();
            if (historyUnavailable)
            {
                status.Text = "履歴を読み込めないため記録を保留しました。";
                return;
            }
        }
        var u = used.TryGetValue(item.Id, out var old) ? old : used[item.Id] = new();
        if (u.Count < int.MaxValue) u.Count++;
        u.Last = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        // 取り消しや取り込み前の ZIP で戻せるよう、一覧にないリンクの履歴も最後に開いてから1年は残す。
        var ids = data.Items.Concat(previousChange?.Before.Items ?? []).Select(x => x.Id).ToHashSet();
        long limit = DateTimeOffset.UtcNow.AddYears(-1).ToUnixTimeMilliseconds();
        var removed = used.Where(x => !ids.Contains(x.Key) && x.Value.Last < limit).Select(x => x.Key).ToArray();
        try
        {
            UsageHistory.Save(item.Id, u, removed);
            foreach (var id in removed) used.Remove(id);
        }
        catch (Exception e) { status.Text = e.Message; }
    }
    static string SameKey(string target)
    {
        try
        {
            return Kind(target) == "url" ? new Uri(target.Trim()).AbsoluteUri : Resolve(target).TrimEnd('\\', '/').ToUpperInvariant();
        }
        catch (Exception) { return target.Trim(); }
    }
    void ConfirmDuplicates(IEnumerable<Entry> changed, Catalog all)
    {
        var known = all.Items.Where(x => !string.IsNullOrWhiteSpace(x.Target)).ToLookup(x => SameKey(x.Target));
        var lines = new List<string>();
        foreach (var x in changed)
            if (known[SameKey(x.Target)].FirstOrDefault(y => y.Id != x.Id) is { } same)
                lines.Add($"{x.Key}  →  登録済み：{same.Key}（{(same.GroupId == null ? "最上位" : all.PathOf(same.GroupId))}）");
        if (lines.Count > 0 && !Ask("同じリンク先が登録されています。\n\n" + string.Join("\n", lines.Take(8)) + (lines.Count > 8 ? $"\nほか {lines.Count - 8} 件" : "") + "\n\nこのまま保存しますか？"))
            throw new Cancelled();
    }
    static string DefaultName(string target)
    {
        if (target == "" || Kind(target) != "file")
            return "";
        var name = Path.GetFileName(target.TrimEnd('\\', '/'));
        return Path.GetExtension(name).ToLowerInvariant() is ".lnk" or ".url" ? Path.GetFileNameWithoutExtension(name) : name == "" ? target : name;
    }
    void AddFiles(string[] paths, string group)
    {
        if (paths.Length == 1)
        {
            Edit(null, paths[0], group);
            return;
        }
        if (paths.Length > 100)
            throw new Exception("一度に登録できるのは100件までです。");
        var f = new Form(this, $"{paths.Length} 件をまとめて登録", 640);
        var dest = Choose(f, group);
        var known = data.Items.Select(x => SameKey(x.Target)).ToHashSet();
        var rows = new List<(CheckBox Use, TextBox Name, TextBox Word, string Target)>();
        Grid Line(params UIElement[] cells)
        {
            var row = new Grid { Margin = new Thickness(2, 3, 2, 3) };
            foreach (var width in new[] { new GridLength(22), new GridLength(3, GridUnitType.Star), new GridLength(2, GridUnitType.Star), new GridLength(76) })
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            for (int i = 0; i < cells.Length; i++)
            {
                Grid.SetColumn(cells[i], i);
                row.Children.Add(cells[i]);
            }
            f.body.Children.Add(row);
            return row;
        }
        TextBlock Title(string text) => new() { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 12, 0, 0) };
        Line(new TextBlock(), Title("名称"), Title("キーワード"));
        foreach (var path in paths)
        {
            bool exists = known.Contains(SameKey(path));
            TextBox Box(string text, string label)
            {
                var box = new TextBox { Text = text, Height = 32, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(8, 0, 0, 0) };
                System.Windows.Automation.AutomationProperties.SetName(box, label);
                return box;
            }
            var use = new CheckBox { IsChecked = !exists, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(use, "登録する");
            var name = Box(DefaultName(path), "名称");
            var word = Box("", "キーワード");
            var note = new TextBlock { Text = exists ? "登録済み" : "", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            Line(use, name, word, note).ToolTip = path;
            rows.Add((use, name, word, path));
        }
        f.commit = () =>
        {
            int order = data.Items.Count;
            var items = rows.Where(r => r.Use.IsChecked == true).Select(r => new Entry { Key = r.Name.Text.Trim(), Keyword = r.Word.Text.Trim(), Target = r.Target, GroupId = dest(), Order = order++ }).ToList();
            if (items.Count == 0)
                throw new Exception("登録する項目にチェックを入れてください。");
            Change(d => d.Items.AddRange(items), items[0].Id);
        };
        f.Open();
    }

    // エクスプローラーの右クリック。現在のユーザーの設定だけを変更する。
    static readonly string[] MenuKeys = [@"Software\Classes\*\shell\QoLster.Add", @"Software\Classes\Directory\shell\QoLster.Add"];
    static string MenuCommand => $"\"{Environment.ProcessPath}\" --add \"%1\"";
    static bool ExplorerMenuState() => MenuKeys.All(k =>
    {
        using var key = Registry.CurrentUser.OpenSubKey(k + @"\command");
        return string.Equals(key?.GetValue(null) as string, MenuCommand, StringComparison.OrdinalIgnoreCase);
    });
    static void SetExplorerMenu(bool enabled)
    {
        foreach (var k in MenuKeys)
        {
            if (!enabled)
            {
                Registry.CurrentUser.DeleteSubKeyTree(k, false);
                continue;
            }
            using var key = Registry.CurrentUser.CreateSubKey(k);
            key.SetValue(null, ProductInfo.ExplorerLabel);
            key.SetValue("Icon", $"\"{Environment.ProcessPath}\"");
            using var command = key.CreateSubKey("command");
            command.SetValue(null, MenuCommand);
        }
    }

    // 右クリックでは選んだファイルごとに1つずつ起動するため、起動中のアプリへ渡して1つの画面にまとめる。
    static string PipeName => "QoLster." + Process.GetCurrentProcess().SessionId;
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    List<string> pending = new();
    DispatcherTimer collect = new() { Interval = TimeSpan.FromMilliseconds(900) };
    static void SendFiles(string[] paths)
    {
        AllowSetForegroundWindow(-1);
        using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        pipe.Connect(8000);
        pipe.Write(Encoding.UTF8.GetBytes(string.Join("\n", paths)));
    }
    void Listen()
    {
        collect.Tick += (_, _) =>
        {
            if (Busy)
                return;
            collect.Stop();
            var paths = pending.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
            pending.Clear();
            Reveal();
            Try(() => AddFiles(paths, null));
        };
        // 同時に届いても待たせないよう、複数の受け口を開いておく。
        for (int i = 0; i < 16; i++)
            Accept();
    }
    async void Accept()
    {
        while (!quitting)
            try
            {
                using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                using var limit = new System.Threading.CancellationTokenSource(3000);
                using var reader = new StreamReader(pipe, Encoding.UTF8);
                Receive((await reader.ReadToEndAsync(limit.Token)).Split('\n'));
            }
            catch (Exception) { await Task.Delay(300); }
    }
    void Receive(IEnumerable<string> paths)
    {
        pending.AddRange(paths.Where(Path.IsPathFullyQualified));
        collect.Stop();
        if (pending.Count > 0)
            collect.Start();
    }
}
