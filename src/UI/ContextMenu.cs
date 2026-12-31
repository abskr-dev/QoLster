partial class Launcher
{
    const string CopyIcon = "M7,7H17V18H7Z M4,14H3V3H13V4";
    const string TrashIcon = "M3,5H17 M8,5V2H12V5 M5,6L6,18H14L15,6 M8,8V15 M12,8V15";
    const string OpenIcon = "M8,4H3V17H16V12 M9,11L17,3 M11,3H17V9";
    const string MenuFolderIcon = "M2,5H8L10,7H18V16H2Z M2,9H18";
    const string ShieldIcon = "M10,2L3,5V9Q3,15 10,18Q17,15 17,9V5Z M10,2V18 M3,9H17";
    const string LinkIcon = "M8,12L12,8 M7,9L4,12A3,3 0 0 0 8,16L11,13 M9,7L12,4A3,3 0 0 1 16,8L13,11";
    const string RetryIcon = "M17,9A7,7 0 1 0 16,14 M17,4V9H12";
    const string MoveIcon = "M3,10H17 M11,4L17,10L11,16";
    const string UpIcon = "M10,17V3 M4,9L10,3L16,9";
    const string ExpandIcon = "M5,7L10,2L15,7 M5,13L10,18L15,13";
    const string CollapseIcon = "M5,2L10,7L15,2 M5,18L10,13L15,18";

    static MenuItem Command(ItemsControl menu, string title, string icon, Action action = null, string key = "")
    {
        var item = new MenuItem { Header = title, Icon = Glyph(icon), InputGestureText = key };
        if (action != null)
            item.Click += (_, e) => { e.Handled = true; Try(action); };
        menu.Items.Add(item);
        return item;
    }

    static void Divider(ItemsControl m) => m.Items.Add(new Separator());

    void QuickActions(ContextMenu menu, Row row)
    {
        var bar = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = 3 };
        void Quick(string title, string icon, string tip, Action action)
        {
            var image = Glyph(icon);
            var label = new TextBlock { Text = title, HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12 };
            string color = icon == TrashIcon ? "Danger" : "Ink";
            image.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, color);
            label.SetResourceReference(TextBlock.ForegroundProperty, color);
            var button = Btn("", () => { menu.IsOpen = false; action(); });
            button.SetResourceReference(StyleProperty, "Tool");
            button.Width = double.NaN;
            button.MinWidth = 74;
            button.Height = 52;
            button.Margin = new Thickness(2, 0, 2, 0);
            button.Padding = new Thickness(4);
            button.ToolTip = tip;
            button.Content = new StackPanel { Children = { image, label } };
            System.Windows.Automation.AutomationProperties.SetName(button, title);
            bar.Children.Add(button);
        }
        Quick("編集", EditIcon, "編集（" + Shortcut("edit") + "）", () => EditRow(row));
        Quick("複製", CopyIcon, row.Group == null ? "リンクを複製" : "中身を含めて複製", () => Duplicate(row));
        Quick("削除", TrashIcon, "削除（Delete）", () => Delete(row));
        var strip = new MenuItem { Header = bar, Tag = "QuickActions", StaysOpenOnClick = true, Focusable = false };
        menu.Items.Add(strip);
        Divider(menu);
    }

    ContextMenu Popup(Row row)
    {
        var menu = MotionMenu();
        menu.MinWidth = 270;
        if (row != null) QuickActions(menu, row);
        if (row?.Item is Entry item)
        {
            Command(menu, "開く", OpenIcon, () => Launch(item), "Enter");
            string kind = Kind(item.Target);
            if (kind == "file")
            {
                string path = Resolve(item.Target);
                if (Remote(path)) Run(() => AddLater(menu, item, path, row));
                else FileActions(menu, item, path, Directory.Exists(path), row);
            }
            else LinkActions(menu, item, kind, row);
        }
        else
        {
            Command(menu, row == null ? "新規リンク登録" : "ここにリンクを追加", LinkIcon,
                () => Edit(null, parent: row?.Id));
            if (row != null)
            {
                Command(menu, "サブグループを追加", MenuFolderIcon, () => Group(null, row.Id));
                MoveActions(menu, row);
            }
            Divider(menu);
            Command(menu, "新規グループ", AddIcon, () => Group(null, null), row == null ? Shortcut("group") : "");
            Command(menu, "すべて展開", ExpandIcon, () => Expand(true));
            Command(menu, "すべて折り畳む", CollapseIcon, () => Expand(false));
        }
        if (previousChange != null)
        {
            Divider(menu);
            Command(menu, "直前の変更を元に戻す", BackIcon, UndoChange);
        }
        return menu;
    }

    void MoveActions(ItemsControl m, Row row)
    {
        if (opt.LockMainOrder) return;
        var move = Command(m, "グループへ移動", MoveIcon);
        var choose = new MenuItem { Header = "移動先がありません", IsEnabled = false };
        move.Items.Add(choose);
        move.SubmenuOpened += (_, e) =>
        {
            if (e.OriginalSource != move || !move.Items.Contains(choose)) return;
            foreach (var id in Destinations(row.Group?.Id).Where(id => id != row.Parent))
            {
                var name = id == null ? "（最上位）" : data.PathOf(id);
                var dest = Command(move, name, MenuFolderIcon, () => Reorder(row, id));
                dest.Header = new TextBlock { Text = name, MaxWidth = 330, TextTrimming = TextTrimming.CharacterEllipsis };
                dest.ToolTip = name;
            }
            if (move.Items.Count > 1) move.Items.Remove(choose);
        };
        if (row.Parent != null)
            Command(m, "上のグループへ移動", UpIcon, () => Up(row));
    }

    void FileActions(ItemsControl m, Entry item, string path, bool folder, Row row)
    {
        if (folder)
        {
            var browse = BrowseMenu(path, "フォルダーの中身");
            browse.Icon = Glyph(MenuFolderIcon);
            m.Items.Add(browse);
        }
        else
        {
            Command(m, "場所を開く", MenuFolderIcon, LocationOf, "@");
            if (Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".com" or ".cmd" or ".bat" or ".lnk")
                Command(m, "管理者として実行", ShieldIcon, () => Launch(item, true), Shortcut("admin"));
        }
        LinkActions(m, item, folder ? "directory" : "file", row, path);
    }

    void LinkActions(ItemsControl m, Entry item, string kind, Row row, string path = null)
    {
        Command(m, kind == "url" ? "URLをコピー" : path != null ? "パスをコピー" : "リンク先をコピー",
            LinkIcon, () => Clipboard.SetText(path ?? item.Target));
        Divider(m);
        MoveActions(m, row);
        var other = Command(m, "その他の操作", MoreIcon);
        Command(other, "アイコン・リンク先を再確認", RetryIcon, Refresh, Shortcut("refresh"));
        if (Web(item.Target)) Command(other, "このWebアイコンだけ取得", LinkIcon, () => Manual(item));
        if (kind == "directory" && Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path)) is string parent)
            Command(other, "親フォルダーを開く", MenuFolderIcon, () => OpenDir(parent));
        var commands = opt.ExternalCommands.Where(c => c.Enabled && c.TargetTypes.Contains(kind)).ToList();
        if (commands.Count == 0) return;
        Divider(other);
        foreach (var cmd in commands)
            Command(other, cmd.Name, OpenIcon, () => RunCommand(cmd, item));
    }

    async Task AddLater(ContextMenu m, Entry item, string path, Row row)
    {
        var wait = new MenuItem { Header = Checking, IsEnabled = false };
        m.Items.Add(wait);
        bool folder = await Task.Run(() => Directory.Exists(path));
        var ready = new ContextMenu();
        FileActions(ready, item, path, folder, row);
        int index = m.Items.IndexOf(wait);
        m.Items.Remove(wait);
        foreach (var child in ready.Items.Cast<object>().ToArray())
        {
            ready.Items.Remove(child);
            m.Items.Insert(index++, child);
        }
    }

    // Save と Reload が履歴を破棄する。取り消しも通常の外部変更チェックを通す。
    (Catalog Before, string Selection)? previousChange;
    void UndoChange()
    {
        if (previousChange is { } undo) Save(undo.Before, undo.Selection);
    }

    static string CopyName(string original, IEnumerable<string> siblings)
    {
        var names = siblings.Select(n => n.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string stem = original.Trim() + " のコピー", name = stem;
        for (int i = 2; names.Contains(name); i++) name = $"{stem} ({i})";
        return name;
    }

    void Duplicate(Row row)
    {
        var copy = Store.Clone(data);
        string select;
        if (row.Item != null)
        {
            var item = Store.Clone(row.Item);
            item.Id = select = new Entry().Id;
            var peers = copy.Items.Where(i => i.GroupId == item.GroupId);
            item.Key = CopyName(item.Key, peers.Select(i => i.Key));
            item.Order = peers.Max(i => i.Order) + 1;
            copy.Items.Add(item);
        }
        else
        {
            var children = data.Groups.ToLookup(g => g.ParentId);
            var ids = new Dictionary<string, string>();
            var pending = new Queue<string>();
            pending.Enqueue(row.Id);
            while (pending.TryDequeue(out var id))
            {
                ids.Add(id, new Folder().Id);
                foreach (var child in children[id]) pending.Enqueue(child.Id);
            }
            select = ids[row.Id];
            foreach (var original in data.Groups.Where(g => ids.ContainsKey(g.Id)))
            {
                var group = Store.Clone(original);
                group.Id = ids[original.Id];
                if (original.Id == row.Id)
                {
                    var peers = copy.Groups.Where(g => g.ParentId == row.Parent);
                    group.Name = CopyName(group.Name, peers.Select(g => g.Name));
                    group.Order = peers.Max(g => g.Order) + 1;
                }
                else group.ParentId = ids[original.ParentId];
                copy.Groups.Add(group);
            }
            foreach (var original in data.Items.Where(i => i.GroupId != null && ids.ContainsKey(i.GroupId)))
            {
                var item = Store.Clone(original);
                item.Id = new Entry().Id;
                item.GroupId = ids[original.GroupId];
                copy.Items.Add(item);
            }
        }
        SaveChange(copy, select);
    }
}
