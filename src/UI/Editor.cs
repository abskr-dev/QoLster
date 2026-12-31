using System.Windows.Data;
partial class Launcher
{
    void EditAll()
    {
        var editor = new Window { Title = "一覧編集   •   " + AppTitle, Owner = this, MinWidth = 740, MinHeight = 420, FontFamily = FontFamily, FontSize = 13, UseLayoutRounding = true };
        Skin(editor);
        Place(editor, opt.EditorGeometry);
        var panel = new DockPanel { Margin = new Thickness(12) };
        editor.Content = panel;
        var top = new WrapPanel();
        Attach(panel, top, Dock.Top);
        var find = new TextBox { Width = 195, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(3), ToolTip = "名称・キーワード・リンク先" };
        top.Children.Add(find);
        var info = new TextBlock { Padding = new Thickness(5) };
        var bottom = new DockPanel();
        Attach(bottom,info,Dock.Right);
        var hint = new TextBlock { Padding = new Thickness(5), TextWrapping = TextWrapping.Wrap,
            Text = "左端をドラッグ / Ctrl＋↑↓ 並べ替え　Ctrl＋Z / Y 戻す・やり直す　Ctrl＋S 保存　F1 ヘルプ" };
        hint.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
        bottom.Children.Add(hint);
        Attach(panel, bottom, Dock.Bottom);
        var left = new DockPanel { Width = 236, Margin = new Thickness(0, 5, 6, 0) };
        Attach(panel, left, Dock.Left);
        var groupTools = new DockPanel { Margin=new Thickness(0,0,0,5) };
        Attach(left,groupTools,Dock.Top);
        var filter = new TextBox { Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 5), ToolTip = "グループ名検索" };
        Attach(left, filter, Dock.Top);
        var folders = new ListBox { SelectionMode = SelectionMode.Extended, ItemTemplate = (DataTemplate)editor.FindResource("EditorFolder") };
        var buttons = new WrapPanel();
        Attach(left, buttons, Dock.Bottom);
        left.Children.Add(folders);
        var linkTools = new WrapPanel { Margin=new Thickness(0,5,0,0) };
        Attach(panel,linkTools,Dock.Top);
        var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, CanUserReorderColumns = false, SelectionMode = DataGridSelectionMode.Extended, SelectionUnit = DataGridSelectionUnit.CellOrRowHeader, RowHeight = 32, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
        const string sortHint = "列でソート中です。リンクの並べ替えは「手動順」を押してから行えます。";
        var standardHint = hint.Text;

        grid.RowHeaderWidth = 28;

        grid.LoadingRow += (_,e)=>e.Row.Header = "移動";
        grid.BorderThickness = grid.Margin = new Thickness(0);
        var table = Panel(grid);
        table.Margin = new Thickness(0, 5, 0, 0);
        panel.Children.Add(table);
        foreach (var pair in new[] { ("名称", "Key", 2), ("キーワード", "Keyword", 1), ("リンク先", "Target", 3) })
            grid.Columns.Add(new DataGridTextColumn { Header = pair.Item1, Binding = new Binding(pair.Item2), Width = new DataGridLength(pair.Item3, DataGridLengthUnitType.Star), MinWidth = 100 });
        var combo = new DataGridComboBoxColumn { Header = "グループ", SelectedValuePath = "Key", DisplayMemberPath = "Value", SelectedValueBinding = new Binding("GroupId"), Width = 160 };
        grid.Columns.Add(combo);
        var d = Store.Clone(data);
        var manual = new Options { SortMode = "manual" };
        bool manualPreview = false;
        bool ManualOrder() => manualPreview || opt.SortMode == "manual";
        IEnumerable<Row> MainRows() => d.Rows(manualPreview ? manual : opt, "", new HashSet<string>(), used);
        void ShowLinks(HashSet<string> ids)
        {
            grid.ItemsSource = MainRows().Where(r => r.Item != null && (ids.Contains(null) || ids.Contains(r.Parent)))
                .Select(r => r.Item).ToList();
            Counts();
        }
        var undo = new Stack<Catalog>();
        var redo = new Stack<Catalog>();
        bool dirty = false, busy = false;
        var collapsed = new HashSet<string>();
        string folder = null;
        int match = -1;
        HashSet<string> SelectedGroups() => folders.SelectedItems.Cast<KeyValuePair<string, string>>().Select(x => x.Key).ToHashSet();
        void Commit()
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            grid.CommitEdit(DataGridEditingUnit.Row, true);
        }
        void Record()
        {
            undo.Push(Store.Clone(d));
            redo.Clear();
            dirty = true;
            Counts();
        }
        void Counts() => info.Text = $"{grid.Items.Count} 件" + (dirty ? "　• 未保存" : "");
        void RefreshGrid()
        {
            busy = true;

            var all = MainRows().Where(r => r.Group != null).Select(r => new KeyValuePair<string, string>(r.Id, d.PathOf(r.Id))).ToList();
            all.Insert(0, new(null, "（最上位）"));
            combo.ItemsSource = all;
            var visible = all.Where(x => x.Key == null || (filter.Text.Length > 0 ? x.Value.Contains(filter.Text, StringComparison.OrdinalIgnoreCase) : !collapsed.Any(a => x.Key != a && d.Inside(x.Key, a)))).Select(x => new KeyValuePair<string, string>(x.Key, (collapsed.Contains(x.Key) ? "▸ " : "") + x.Value)).ToList();
            visible[0] = new(null, "すべて");
            folders.ItemsSource = visible;
            folders.SelectedIndex = Math.Max(0, visible.FindIndex(x => x.Key == folder));
            folder = visible[folders.SelectedIndex].Key;
            ShowLinks([folder]);
            busy = false;
        }
        folders.MouseDoubleClick += (_, _) => { if (folder != null) { if (!collapsed.Add(folder)) collapsed.Remove(folder); RefreshGrid(); } };
        folders.SelectionChanged += (_, _) =>
        {
            if (!busy && folders.SelectedItem is KeyValuePair<string, string> p)
            {
                Commit();
                folder = p.Key;
    
                ShowLinks(SelectedGroups());
            }
        };
        filter.TextChanged += (_, _) => RefreshGrid();
        grid.BeginningEdit += (_, _) => Record();
        List<Entry> Selected() => grid.SelectedCells.Select(c => c.Item).OfType<Entry>().Distinct().ToList();
        void History(bool back)
        {
            Commit();
            var from = back ? undo : redo;
            if (from.Count == 0)
                return;
            (back ? redo : undo).Push(d);
            d = from.Pop();
            dirty = true;
            RefreshGrid();
        }
        void NewRow(bool append)
        {
            Commit();
            Record();
            var item = new Entry { GroupId = folder };
            var rows = d.Items.Where(x => x.GroupId == folder).OrderBy(x => x.Order).ThenBy(x => x.Key).ToList();
            int index = append ? rows.Count : rows.IndexOf(grid.CurrentItem as Entry);
            rows.Insert(index < 0 ? rows.Count : index, item);
            Renumber(rows);
            d.Items.Add(item);
            RefreshGrid();
            grid.CurrentCell = new DataGridCellInfo(item, grid.Columns[0]);
            grid.ScrollIntoView(item);
            grid.Focus();
            grid.BeginEdit();
        }
        void Remove()
        {
            Commit();
            var sel = Selected();
            if (sel.Count > 0 && Ask($"{sel.Count} 件の登録を削除しますか？"))
            {
                Record();
                d.Items.RemoveAll(sel.Contains);
                RefreshGrid();
            }
        }
        void SaveEditor()
        {
            Commit();
            var invalid = d.Items.FirstOrDefault(i => !string.IsNullOrWhiteSpace(i.Key + i.Keyword + i.Target) && (string.IsNullOrWhiteSpace(i.Key) || string.IsNullOrWhiteSpace(i.Target)));
            if (invalid != null)
            {
                folder = null;
                RefreshGrid();
                var col = grid.Columns[string.IsNullOrWhiteSpace(invalid.Key) ? 0 : 2];
                grid.UnselectAllCells();
                grid.CurrentCell = new DataGridCellInfo(invalid, col);
                grid.SelectedCells.Add(grid.CurrentCell);
                grid.ScrollIntoView(invalid, col);
                grid.Focus();
                throw new Exception("名称とリンク先は必須です。選択したセルを確認してください。");
            }
            var copy = Store.Clone(d);
            copy.Items.RemoveAll(x => string.IsNullOrWhiteSpace(x.Key + x.Target + x.Keyword));
            foreach (var item in copy.Items)
            {
                item.Key = item.Key.Trim();
                item.Target = item.Target.Trim();
                item.Keyword = item.Keyword.Trim();
            }
            var before = data.Items.ToDictionary(x => x.Id, x => x.Target);
            ConfirmDuplicates(copy.Items.Where(x => before.GetValueOrDefault(x.Id) != x.Target), copy);
            string saved = "保存しました";
            try { Save(copy); }
            catch (ChangedOutsideException)
            {
                int choice = Message("外部で変更されています", "一覧編集を開いている間に links.yaml が変更されました。\n\n上書きする場合は、外部で変更された内容を別のファイルに残します。\n別名で保存しても、この画面の編集内容は未保存のまま残ります。", "上書き保存", "別名で保存…", "編集に戻る");
                if (choice == 1 && SaveCopy(copy)) info.Text = "別名で保存しました　• 未保存";
                if (choice != 0) return;
                if (Overwrite(copy) is string backup) saved = "保存しました　控え: " + backup;
            }
            dirty = false;
            d = Store.Clone(copy);
            RefreshGrid();
            info.Text = saved;
        }
        bool SaveCopy(Catalog copy)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Title = "編集内容を別名で保存", FileName = "links-edited.yaml", Filter = "YAML|*.yaml" };
            if (dialog.ShowDialog(editor) != true) return false;
            if (string.Equals(Path.GetFullPath(dialog.FileName), Path.GetFullPath(Links), StringComparison.OrdinalIgnoreCase))
                throw new Exception("links.yaml とは別の名前を指定してください。");
            Store.Write(dialog.FileName, copy, Store.Raw(dialog.FileName));
            return true;
        }
        string Get(Entry x, int col) => col == 0 ? x.Key : col == 1 ? x.Keyword : x.Target;
        void Set(Entry x, int col, string value)
        {
            if (col == 0)
                x.Key = value;
            if (col == 1)
                x.Keyword = value;
            if (col == 2)
                x.Target = value;
        }
        void Search(int direction)
        {
            Commit();
            int count = grid.Items.Count * 3;
            if (find.Text == "")
                return;
            for (int j = 0; j < count; j++)
            {
                match = (match + direction + count) % count;
                var item = (Entry)grid.Items[match / 3];
                var col = grid.Columns[match % 3];
                if (!Get(item, match % 3).Contains(find.Text, StringComparison.OrdinalIgnoreCase))
                    continue;
                grid.UnselectAllCells();
                grid.CurrentCell = new DataGridCellInfo(item, col);
                grid.SelectedCells.Add(grid.CurrentCell);
                grid.ScrollIntoView(item, col);
                return;
            }
            info.Text = "一致する項目がありません。";
        }
        find.TextChanged += (_, _) => match = -1;
        find.KeyDown += (_, e) => { if (e.Key == Key.Enter) Search(1); };
        void Replace()
        {
            Commit();
            var f = new Form(editor, "検索と置換");
            var a = f.Text("検索文字", find.Text);
            var b = f.Text("置換後", "");
            var c = f.Choice("置換対象", ["名称", "キーワード", "リンク先", "グループ名"], 0);
            var scope = f.Choice("範囲", ["表示中", "選択中", "すべて"], 0);
            f.commit = () =>
            {
                if (a.Text == "")
                    throw new Exception("検索文字を入力してください。");
                var sel = scope.SelectedIndex == 0 ? grid.Items.Cast<Entry>().ToList() : scope.SelectedIndex == 1 ? Selected() : d.Items;
                var gs = scope.SelectedIndex == 1 ? SelectedGroups() : folders.Items.Cast<KeyValuePair<string, string>>().Select(x => x.Key).ToHashSet();
                var actions = new List<Action>();
                int col = c.SelectedIndex;
                if (col == 3)
                {
                    foreach (var g in d.Groups.Where(g => scope.SelectedIndex == 2 || gs.Contains(g.Id)))
                        if (g.Name.Contains(a.Text))
                            actions.Add(() => g.Name = g.Name.Replace(a.Text, b.Text));
                }
                else
                    foreach (var item in sel)
                        if (Get(item, col).Contains(a.Text))
                            actions.Add(() => Set(item, col, Get(item, col).Replace(a.Text, b.Text)));
                if (actions.Count == 0)
                    throw new Exception("一致する項目がありません。");
                if (Ask($"{actions.Count} 件を置換しますか？"))
                {
                    Record();
                    actions.ForEach(a => a());
                    RefreshGrid();
                }
            };
            f.Open();
        }
        void FolderEdit(bool add)
        {
            Commit();
            if (!add && folder == null)
                return;
            var f = new Form(editor, add ? "グループ作成" : "グループ修正");
            var g = add ? new Folder { ParentId = folder, Order = d.Groups.Count } : d.Groups.First(x => x.Id == folder);
            var name = f.Text("グループ名", g.Name);
            var appearance = GroupLook(f,g);
            f.commit = () => { if (string.IsNullOrWhiteSpace(name.Text)) throw new Exception("名前を入力してください。"); Record(); appearance(g); g.Name = name.Text.Trim(); if (add) d.Groups.Add(g); folder = g.Id; RefreshGrid(); };
            f.Open();
        }
        void RemoveGroups()
        {
            var ids = SelectedGroups();
            ids.Remove(null);
            if (ids.Count == 0 || !Ask("選択したグループを削除し、中身を親へ移しますか？"))
                return;
            Commit();
            Record();
            foreach (var id in ids)
            {
                var g = d.Groups.First(x => x.Id == id);
                foreach (var child in d.Groups.Where(x => x.ParentId == id))
                    child.ParentId = g.ParentId;
                foreach (var x in d.Items.Where(x => x.GroupId == id))
                    x.GroupId = g.ParentId;
                d.Groups.Remove(g);
            }
            folder = null;
            RefreshGrid();
        }
        Button Small(string label,Action action,string tip)
        {
            var b=Btn(label,action);
            b.Padding=new Thickness(9,5,9,5);
            b.ToolTip=tip;
            return b;
        }
        TextBlock Caption(string text) => new() { Text=text, FontWeight=FontWeights.SemiBold, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(5,0,8,0) };
        Attach(groupTools,Small("↓ 下へ",()=>MoveGroups(1),"グループを下へ（Ctrl＋↓）"),Dock.Right);
        Attach(groupTools,Small("↑ 上へ",()=>MoveGroups(-1),"グループを上へ（Ctrl＋↑）"),Dock.Right);
        groupTools.Children.Add(Caption("グループ"));
        buttons.Children.Add(Small("＋ 追加",()=>FolderEdit(true),"グループを追加（Ctrl＋G）"));
        buttons.Children.Add(Small("修正",()=>FolderEdit(false),"グループ名を変更（F2）"));
        buttons.Children.Add(Small("削除",RemoveGroups,"選択グループを削除"));
        linkTools.Children.Add(Caption("リンク"));
        linkTools.Children.Add(Small("↑ 上へ",()=>Order(-1),"リンクを上へ（Ctrl＋↑）"));
        linkTools.Children.Add(Small("↓ 下へ",()=>Order(1),"リンクを下へ（Ctrl＋↓）"));
        linkTools.Children.Add(Small("行追加",()=>NewRow(true),"末尾にリンクを追加"));
        linkTools.Children.Add(Small("行削除",Remove,"選択したリンクを削除"));
        Button sortButton = null;
        sortButton = Small("手動順",()=>
        {
            Commit();
            if (opt.SortMode != "manual" && (!ManualOrder() || !grid.Items.SortDescriptions.Any()))
                manualPreview = !manualPreview;
            UpdateGrips();
            RefreshGrid();
        },"列のソートを解除。自動順の場合は一覧編集だけ手動順に切り替えます。");
        linkTools.Children.Add(sortButton);
        void UpdateGrips()
        {
            bool sorted = grid.Items.SortDescriptions.Any();
            bool linkLocked = sorted || !ManualOrder();
            bool groupLocked = !manualPreview && opt.SortMode == "name";
            grid.Tag = linkLocked ? "Locked" : null;
            folders.Tag = groupLocked ? "Locked" : null;
            grid.RowHeaderTemplate = (DataTemplate)editor.FindResource(linkLocked ? "EditorLock" : "EditorGrip");
            foreach (var b in linkTools.Children.OfType<Button>().Take(2)) b.IsEnabled = !linkLocked;
            foreach (var b in groupTools.Children.OfType<Button>()) b.IsEnabled = !groupLocked;
            sortButton.Content = manualPreview && !sorted ? "メイン順" : "手動順";
            hint.Text = groupLocked ? "名称順です。「手動順」でグループとリンクを並べ替えられます。"
                : sorted ? sortHint : linkLocked ? "リンクは自動順です。「手動順」で並べ替えられます。" : standardHint;
        }
        ((System.Collections.Specialized.INotifyCollectionChanged)grid.Items.SortDescriptions).CollectionChanged += (_,_)=>UpdateGrips();
        grid.ItemContainerGenerator.ItemsChanged += (_,_)=>UpdateGrips();
        UpdateGrips();
        top.Children.Add(Small("検索",()=>Search(1),"次を検索（F3）"));
        top.Children.Add(Small("置換",Replace,"置換（Ctrl＋H）"));
        top.Children.Add(Small("戻す",()=>History(true),"元に戻す（Ctrl＋Z）"));
        top.Children.Add(Small("やり直す",()=>History(false),"やり直す（Ctrl＋Y）"));
        var saveButton=Btn("保存",SaveEditor);
        saveButton.SetResourceReference(StyleProperty,"Primary");
        top.Children.Add(saveButton);
        void SelectLinks(IEnumerable<Entry> items)
        {
            RefreshGrid();
            var visible = items.Where(i=>grid.Items.Contains(i)).ToList();
            if (visible.Count==0) return;
            grid.UnselectAllCells();
            grid.CurrentCell = new DataGridCellInfo(visible[0],grid.Columns[0]);
            foreach (var item in visible) grid.SelectedCells.Add(new DataGridCellInfo(item,grid.Columns[0]));
            grid.ScrollIntoView(visible[0]);
            grid.Focus();
        }
        void Order(int delta)
        {
            Commit();
            if (grid.Items.SortDescriptions.Any()) { hint.Text = sortHint; return; }
            if (!ManualOrder()) { hint.Text = "「手動順」を押してから並べ替えてください。メイン画面の自動順設定は変わりません。"; return; }
            var selected = Selected().ToHashSet();
            bool changed=false;
            void Snapshot() { if (!changed) Record(); changed=true; }
            foreach (var group in d.Items.GroupBy(x=>x.GroupId))
                ShiftRows(group,selected,delta,Snapshot);
            if (changed) SelectLinks(selected);
        }
        void Cell(Entry item, int col, string value)
        {
            if (col < 3)
                Set(item, col, value);
            else if (col == 3)
                item.GroupId = string.IsNullOrEmpty(value) || value == "（最上位）" ? null : d.Groups.FirstOrDefault(g => d.PathOf(g.Id) == value)?.Id ?? throw new Exception("グループがありません。 " + value);
        }
        void ClearCells()
        {
            Commit();
            Record();
            foreach (var c in grid.SelectedCells)
                Cell((Entry)c.Item, c.Column.DisplayIndex, "");
            RefreshGrid();
        }
        void Paste()
        {
            Commit();
            var text = Clipboard.GetText().Replace("\r", "").TrimEnd('\n');
            if (text == "")
                return;
            int col = grid.CurrentColumn?.DisplayIndex ?? 0, start = Math.Max(0, grid.Items.IndexOf(grid.CurrentItem));
            Record();
            try
            {
                foreach (var line in text.Split('\n'))
                {
                    Entry item;
                    if (start < grid.Items.Count)
                        item = (Entry)grid.Items[start];
                    else
                    {
                        item = new Entry { GroupId = folder, Order = d.Items.Count };
                        d.Items.Add(item);
                    }
                    int j = col;
                    foreach (var v in line.Split('\t'))
                        Cell(item, j++, v.Trim());
                    start++;
                }
            }
            catch { d = undo.Pop(); throw; }
            finally { RefreshGrid(); }
        }
        void SelectFolders(HashSet<string> ids)
        {
            RefreshGrid();
            busy=true;
            folders.UnselectAll();
            foreach (var pair in folders.Items.Cast<KeyValuePair<string,string>>().Where(x=>ids.Contains(x.Key)))
                folders.SelectedItems.Add(pair);
            busy=false;
            if (folders.SelectedItem != null)
            {
                folder=((KeyValuePair<string,string>)folders.SelectedItem).Key;
                folders.ScrollIntoView(folders.SelectedItem);
                ShowLinks(ids);
            }
            folders.Focus();
        }
        void MoveGroups(int delta)
        {
            if (delta != 0 && !manualPreview && opt.SortMode == "name") { hint.Text = "グループの並べ替えは「手動順」を押してから行えます。"; return; }
            var ids=SelectedGroups();
            ids.Remove(null);
            if (ids.Count==0) return;
            Commit();
            bool changed=false;
            void Snapshot() { if (!changed) Record(); changed=true; }
            var selected=d.Groups.Where(g=>ids.Contains(g.Id)).ToHashSet();
            if (delta==0)
            {
                foreach (var g in selected.Where(g=>g.ParentId!=null).OrderByDescending(g=>d.PathOf(g.Id).Length))
                {
                    Snapshot();
                    g.ParentId=d.Groups.First(x=>x.Id==g.ParentId).ParentId;
                }
            }
            else
                foreach(var group in d.Groups.GroupBy(g=>g.ParentId))
                    ShiftRows(group,selected,delta,Snapshot);
            if (changed) SelectFolders(ids);
        }
        BindDrag<Entry,DataGridRow>(grid,row=>row.Item as Entry,(a,b)=>ManualOrder() && a.GroupId==b.GroupId,
            (a,b,after)=>
            {
                if(InsertRow(d.Items.Where(x=>x.GroupId==a.GroupId),a,b,after,Record)) SelectLinks([a]);
            },Commit);
        BindDrag<Folder,ListBoxItem>(folders,
            row=>row.Content is KeyValuePair<string,string> pair && pair.Key!=null ? d.Groups.FirstOrDefault(g=>g.Id==pair.Key) : null,
            (a,b)=>(manualPreview || opt.SortMode!="name") && a.ParentId==b.ParentId,(a,b,after)=>
            {
                if(InsertRow(d.Groups.Where(g=>g.ParentId==a.ParentId),a,b,after,Record)) SelectFolders([a.Id]);
            },Commit);
        editor.PreviewKeyDown += (_, e) =>
        {
            if (e.OriginalSource is TextBox t && t != find && e.Key != Key.S)
                return;
            var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            e.Handled = true;
            switch (e.Key)
            {
                case Key.V when ctrl && grid.IsKeyboardFocusWithin:
                    Paste();
                    break;
                case Key.X when ctrl && grid.IsKeyboardFocusWithin:
                    ApplicationCommands.Copy.Execute(null, grid);
                    ClearCells();
                    break;
                case Key.Left when ctrl && folders.IsKeyboardFocusWithin:
                    if (shift)
                    {
                        collapsed = d.Groups.Select(x => x.Id).ToHashSet();
                        RefreshGrid();
                    }
                    else
                        MoveGroups(0);
                    break;
                case Key.Right when ctrl && folders.IsKeyboardFocusWithin:
                    if (shift)
                    {
                        collapsed.Clear();
                        RefreshGrid();
                    }
                    else
                        FolderEdit(false);
                    break;
                case Key.A when ctrl && folders.IsKeyboardFocusWithin:
                    if (!shift)
                        folders.SelectAll();
                    else if (folder != null)
                    {
                        var parent = d.Groups.First(x => x.Id == folder).ParentId;
                        foreach (var pair in folders.Items.Cast<KeyValuePair<string, string>>().ToList())
                            if (d.Groups.Any(x => x.Id == pair.Key && x.ParentId == parent))
                                folders.SelectedItems.Add(pair);
                    }
                    break;
                case Key.S when ctrl:
                    SaveEditor();
                    break;
                case Key.Z when ctrl:
                    History(!shift);
                    break;
                case Key.Y when ctrl:
                    History(false);
                    break;
                case Key.F when ctrl:
                    find.Focus();
                    find.SelectAll();
                    break;
                case Key.H when ctrl:
                    Replace();
                    break;
                case Key.F3:
                    Search(shift ? -1 : 1);
                    break;
                case Key.G when ctrl:
                    FolderEdit(true);
                    break;
                case Key.F2 when folders.IsKeyboardFocusWithin:
                    FolderEdit(false);
                    break;
                case Key.Insert:
                    if (folders.IsKeyboardFocusWithin)
                        FolderEdit(true);
                    else
                        NewRow(ctrl);
                    break;
                case Key.Delete when folders.IsKeyboardFocusWithin:
                    RemoveGroups();
                    break;
                case Key.Delete when grid.IsKeyboardFocusWithin:
                    ClearCells();
                    break;
                case Key.Up when ctrl:
                case Key.Down when ctrl:
                    int step = e.Key == Key.Up ? -1 : 1;
                    if (folders.IsKeyboardFocusWithin)
                        MoveGroups(step);
                    else
                        Order(step);
                    break;
                case Key.F1:
                    Notice("Ctrl+F：検索　F3 / Shift+F3：次・前\nCtrl+H：置換　Insert：行追加　Ctrl+上下 または左端のつまみ：並べ替え（リンクは同じグループ内、グループは同じ親の中）\n列でソートした後は「手動順」で解除\nCtrl+Z / Y：取り消し・再実行　Ctrl+S：保存", "一覧編集のヘルプ");
                    break;
                default:
                    e.Handled = false;
                    break;
            }
        };
        editor.Closing += (_, e) => { Commit(); if (dirty && !Ask("未保存の変更を破棄しますか？")) e.Cancel = true; };
        RefreshGrid();
        editing = true;
        try
        {
            editor.ShowDialog();
            if (editor.ActualWidth > 0 && editor.ActualHeight > 0)
                opt.EditorGeometry = $"{(int)editor.ActualWidth}x{(int)editor.ActualHeight}";
        }
        finally { editing = false; }
    }
}

