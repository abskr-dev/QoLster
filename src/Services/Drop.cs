partial class Launcher
{
    readonly TextBlock dropHint = new()
    {
        FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
        TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };
    readonly Border dropBanner = new() { Visibility = Visibility.Collapsed, CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 0, 8, 0) };
    DockPanel dropRow;
    static readonly Brush OpenTint = new SolidColorBrush(Color.FromArgb(85, 45, 166, 112));
    static readonly Brush RegisterTint = new SolidColorBrush(Color.FromArgb(85, 72, 139, 232));

    static Entry DropApp(Row row, bool files, DragDropKeyStates keys)
    {
        if (!files || keys.HasFlag(DragDropKeyStates.ControlKey) || row?.Item is not Entry item)
            return null;
        var target = item.Target.Trim().Trim('"');
        return Kind(target) == "file" && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? item : null;
    }

    static ProcessStartInfo DropStart(string path, string[] files)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) };
        foreach (var file in files)
            start.ArgumentList.Add(Path.GetFullPath(file));
        return start;
    }

    void OpenDropped(Entry app, string[] files) => Run(() => OpenDroppedAsync(app, files));
    async Task OpenDroppedAsync(Entry app, string[] files)
    {
        var path = Resolve(app.Target);
        if (await Probe(path) is not { } found)
            return;
        if (!found.File)
        {
            Missing(app, path);
            return;
        }
        using var process = Process.Start(DropStart(path, files));
        Used(app);
        Dismiss();
    }

    Border insertLine;
    void ClearDrop()
    {
        if (insertLine != null)
        {
            insertLine.Visibility = Visibility.Collapsed;
            insertLine = null;
        }
        if (dropRow?.Tag is Image prior) Zoom(prior, false);
        dropRow?.ClearValue(System.Windows.Controls.Panel.BackgroundProperty);
        dropRow = null;
        dropBanner.Visibility = Visibility.Collapsed;
    }

    void PreviewTarget(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetDataPresent(typeof(Row)))
        {
            if (opt.LockMainOrder)
            {
                ClearDrop();
                e.Effects = DragDropEffects.None;
                return;
            }
            var target = Under(e.OriginalSource);
            if (opt.SortMode == "manual" && target?.Tag is Row { Item: not null } dest &&
                e.Data.GetData(typeof(Row)) is Row { Item: not null } src && dest.Id != src.Id &&
                target.Template.FindName("insertLine", target) is Border line)
            {
                var edge = e.GetPosition(target).Y > target.ActualHeight / 2 ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                if (insertLine != line || line.VerticalAlignment != edge)
                {
                    ClearDrop();
                    insertLine = line;
                    line.VerticalAlignment = edge;
                    line.Visibility = Visibility.Visible;
                    if (Motion) line.BeginAnimation(OpacityProperty, Tween(.3, 1));
                }
            }
            else ClearDrop();
            e.Effects = DragDropEffects.Move;
            return;
        }
        e.Effects = e.AllowedEffects & DragDropEffects.Copy;
        var li = Under(e.OriginalSource);
        var row = li?.Tag as Row;
        var app = DropApp(row, e.Data.GetDataPresent(DataFormats.FileDrop), e.KeyStates);
        var panel = li?.Content as DockPanel;
        if (dropRow != panel)
        {
            ClearDrop();
            dropRow = panel;
            if (row?.Item != null && panel.Tag is Image icon) Zoom(icon, true);

        }
        bool open = app != null;
        if (dropRow != null)
            dropRow.Background = open ? OpenTint : RegisterTint;
        dropBanner.Background = open ? Brushes.DarkGreen : Brushes.MidnightBlue;
        dropHint.Foreground = Brushes.White;
        dropHint.Text = e.Effects == DragDropEffects.None ? "ドロップできません"
            : open ? $"開く ｜ {app.Key}　（Ctrl でリンク登録）"
            : row?.Group != null ? $"リンク登録 ｜ {row.Name}" : "リンク登録";
        if (dropBanner.Visibility != Visibility.Visible)
            EnterView(dropBanner, 0, 5);
        dropBanner.Visibility = Visibility.Visible;
    }
}




