using System.IO.Compression;
using System.Text;

internal sealed record DataArchive(Catalog Links, Options Settings)
{
    const int Limit = 16 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);

    public void Export(string path, bool replace = false)
    {
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("保存先に .zip を指定してください。");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                void Add(string name, string text)
                {
                    var bytes = Utf8.GetBytes(text);
                    if (bytes.Length > Limit) throw new InvalidDataException(name + " が16 MBを超えています。");
                    using var output = zip.CreateEntry(name).Open();
                    output.Write(bytes);
                }
                Add("links.yaml", Store.Encode(Links));
                Add("settings.yaml", Store.Encode(Settings));
            }
            Read(temp);
            File.Move(temp, path, replace);
        }
        finally { File.Delete(temp); }
    }

    public static DataArchive Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        if (zip.Entries.Count != 2) throw new InvalidDataException("設定・リンク用の ZIP を選んでください。");
        string Text(string name)
        {
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException(name + " がありません。");
            if (entry.Length > Limit) throw new InvalidDataException(name + " が16 MBを超えています。");
            using var stream = entry.Open();
            var bytes = new byte[(int)entry.Length];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1) throw new InvalidDataException(name);
            return Utf8.GetString(bytes);
        }
        var settings = Text("settings.yaml");
        SettingsFile.Current(settings);
        return new(Store.Read<Catalog>(Text("links.yaml")), Store.Read<Options>(settings));
    }

    public void Apply(string folder, string oldLinks, string oldSettings, Options current)
    {
        var links = Path.Combine(folder, "links.yaml");
        var settings = Path.Combine(folder, "settings.yaml");
        if (Store.Raw(links) != oldLinks || Store.Raw(settings) != oldSettings)
            throw new ChangedOutsideException();
        var backups = Directory.CreateDirectory(Path.Combine(folder, "backup", "data"));
        var before = Path.Combine(backups.FullName, $"before-import-{Guid.NewGuid():N}.zip");
        new DataArchive(Store.Read<Catalog>(oldLinks), current).Export(before);
        var written = Store.Write(links, Links, oldLinks, protectLinks: true);
        try { Store.Write(settings, Settings, oldSettings); }
        catch
        {
            if (Store.Raw(links) == written && Store.Raw(links + ".previous") == oldLinks)
            {
                File.Replace(links + ".previous", links, null);
                SettingsFile.Remember(links, oldLinks);
            }
            throw;
        }
        try
        {
            foreach (var copy in backups.EnumerateFiles("before-import-*.zip")
                .Where(f => Regex.IsMatch(f.Name, @"^before-import-[a-f0-9]{32}\.zip$") &&
                    !f.Attributes.HasFlag(FileAttributes.ReparsePoint) && f.FullName != before)
                .OrderByDescending(f => f.LastWriteTimeUtc).Skip(2).ToArray())
                copy.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Debug.WriteLine(e); }
    }
}

partial class Launcher
{
    void ExportData()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog {
            Title = "設定・リンクをエクスポート", Filter = "ZIP|*.zip",
            FileName = $"QoLster-data-{DateTime.Now:yyyyMMdd-HHmmss}.zip"
        };
        if (dialog.ShowDialog(this) != true) return;
        new DataArchive(data, opt).Export(dialog.FileName, replace: true);
        Notice("設定とリンクを保存しました。履歴・画像・外部ファイルは含みません。\n個人情報を含むため、保管場所にご注意ください。");
    }

    void ImportData()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "設定・リンクをインポート", Filter = "ZIP|*.zip" };
        if (dialog.ShowDialog(this) != true) return;
        var archive = DataArchive.Read(dialog.FileName);
        if (MessageBox.Show(this, $"現在の設定とリンク {data.Items.Count} 件を、ZIP 内の設定とリンク {archive.Links.Items.Count} 件に置き換えます。\n" +
            "外部コマンド・通信設定も反映されます。信頼できる ZIP のみ使用してください。\n現在の内容は backup/data に退避します。続けますか？",
            "設定・リンクの置き換え", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        archive.Apply(Directory.GetCurrentDirectory(), raw, prefs, opt);
        data = archive.Links;
        opt = archive.Settings;
        updateKeyLabels();
        raw = Store.Raw(Links);
        prefs = Store.Raw(Settings);
        previousChange = null;
        ResetFolders();
        DiagnosticsLog.Configure(opt.Diagnostics);
        still = null;
        SyncMedia(true);
        BindKey();
        ApplyTheme();
        ApplyFrame();
        Topmost = IsVisible && opt.KeepOnTop;
        var (width, height) = StartSize();
        Resize(width, height);
        PositionLauncher();
        Render();
        status.Text = "設定とリンクを取り込みました。";
    }
}
