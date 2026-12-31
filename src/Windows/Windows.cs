using System.Net.Http;
using System.Net;
using System.Text;
using System.Security.Cryptography;

partial class Launcher
{
    IntPtr handle;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    void InitializeHotkey()
    {
        handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle).AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg == 0x312 && IsEnabled && OwnedWindows.Count == 0)
            {
                if (IsVisible && IsActive && pages.Count == 0 && !F.Control.MouseButtons.HasFlag(F.MouseButtons.Left))
                    Dismiss();
                else
                    Reveal();
                handled = true;
            }
            return IntPtr.Zero;
        });
        BindKey();
    }
    bool RegisterCallKey(Options options, int id)
    {
        uint mod = (uint)((options.HotkeyCtrl ? 2 : 0) | (options.HotkeyAlt ? 1 : 0) | (options.HotkeyShift ? 4 : 0) | 0x4000);
        return RegisterHotKey(handle, id, mod, options.HotkeyKey == "Space" ? 32u : options.HotkeyKey[0]);
    }
    void CheckCallKey(Options next)
    {
        if (testing || KeyBindings.Global(next) == KeyBindings.Global(opt)) return;
        if (!RegisterCallKey(next, 2))
            throw new InvalidDataException("呼び出しキーを登録できません。別の組み合わせを指定してください。");
        UnregisterHotKey(handle, 2);
    }
    // 呼び出しキーを登録できていない状態と、それを利用者に知らせたか。
    bool callKeyFailed, callKeyNoticed;
    Action showCallKeyState;
    void BindKey(bool notify = true)
    {
        if (testing)
            return;
        UnregisterHotKey(handle, 1);
        callKeyFailed = !RegisterCallKey(opt, 1);
        callKeyNoticed = callKeyFailed && (callKeyNoticed || notify);
        showCallKeyState?.Invoke();
        if (callKeyFailed && notify)
            Notice("ホットキーを登録できません。トレイから設定を変更できます。");
    }
    void Tray()
    {
        tray = new F.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath), Text = Title, Visible = true, ContextMenuStrip = new F.ContextMenuStrip() };
        void Menu(string text, Action a) => tray.ContextMenuStrip.Items.Add(text, null, (_, _) => Dispatcher.InvokeAsync(() => { if (!Busy) Try(a); else if (pages.Count > 0) Reveal(); }));
        tray.DoubleClick += (_, _) => Reveal();
        Menu("開く", Reveal);
        Menu("設定", () => { Reveal(); Preferences(); });
        Menu("一覧編集", () => { Reveal(); EditAll(); });
        Menu("場所を開く", () => OpenDir(AppContext.BaseDirectory));
        Menu("データ再読込", Reload);
        Menu("更新を確認", () => CheckUpdate());
        Menu("ZIP から更新", () => ChooseUpdate(false));
        Menu("ヘルプ", Help);
        Menu("終了", Quit);
    }
    static string StartupFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "QoLster.lnk");
    static dynamic Shortcut() => ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(StartupFile);
    static bool Managed(dynamic link) => link.Arguments == "--startup" && (string)link.Description == "QoLster (managed logon shortcut)";
    static bool StartupState()
    {
        if (!File.Exists(StartupFile))
            return false;
        dynamic l = Shortcut();
        return Managed(l) && string.Equals((string)l.TargetPath, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
    }
    static void SetStartup(bool enabled)
    {
        if (File.Exists(StartupFile) && !StartupState())
        {
            dynamic existing = Shortcut();
            if (!enabled || !Managed(existing) || !string.Equals(Path.GetFileName((string)existing.TargetPath), "QoLster.exe", StringComparison.OrdinalIgnoreCase) || !Ask("以前の自動起動登録をこの版に変更しますか？\n" + existing.TargetPath))
                throw new Exception("別のショートカットがあるため変更しませんでした。");
        }
        if (!enabled)
        {
            if (StartupState())
                File.Delete(StartupFile);
            return;
        }
        dynamic link = Shortcut();
        link.TargetPath = Environment.ProcessPath;
        link.WorkingDirectory = AppContext.BaseDirectory;
        link.Description = "QoLster (managed logon shortcut)";
        link.Arguments = "--startup";
        link.Save();
    }
    static HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(6) };
    static async Task<byte[]> Get(Uri uri)
    {
        if (uri.OriginalString.Length > 8192 || uri.OriginalString.Contains('\\') || uri.OriginalString.Any(c => c <= 32 || c == 127))
            throw new Exception("URLが不正です。");
        var origin = uri.GetLeftPart(UriPartial.Authority);
        for (int n = 0; n <= 3; n++)
        {
            if (!Web(uri.AbsoluteUri) || uri.UserInfo != "" || uri.GetLeftPart(UriPartial.Authority) != origin)
                break;
            using var res = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            if ((int)res.StatusCode is >= 300 and < 400 && res.Headers.Location != null)
            {
                uri = new Uri(uri, res.Headers.Location);
                continue;
            }
            res.EnsureSuccessStatusCode();
            using var stop = new System.Threading.CancellationTokenSource(6000);
            using var stream = await res.Content.ReadAsStreamAsync(stop.Token);
            using var buffer = new MemoryStream();
            var bytes = new byte[16384];
            int len;
            while ((len = await stream.ReadAsync(bytes, stop.Token)) > 0)
            {
                if (buffer.Length + len > 2000000)
                    throw new Exception("取得サイズの上限を超えました。");
                buffer.Write(bytes, 0, len);
            }
            return buffer.ToArray();
        }
        throw new Exception("別サイトへの転送または転送回数の超過です。");
    }
    static async Task<string> WebTitle(string url)
    {
        var html = Encoding.UTF8.GetString(await Get(new Uri(url)));
        return WebUtility.HtmlDecode(Regex.Match(html, @"(?is)<title\b[^>]*>(.*?)</title>", RegexOptions.None, TimeSpan.FromSeconds(1)).Groups[1].Value).Trim();
    }
    static BitmapSource Decode(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return DecodeStream(stream);
    }
    static BitmapSource DecodeStream(Stream stream)
    {
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand).Frames[0];
        if (frame.PixelWidth > 8192 || frame.PixelHeight > 8192 || (long)frame.PixelWidth * frame.PixelHeight > 16777216)
            throw new Exception("画像が大きすぎます。");
        var bitmap = new WriteableBitmap(frame);
        bitmap.Freeze();
        return bitmap;
    }
    static string Cache(Entry i) => Path.Combine("cache", "icons", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(i.Target))) + ".img");
    static async Task<BitmapSource> FetchIcon(Entry item)
    {
        var uri = new Uri(item.Target);
        var candidates = new List<Uri>();
        try
        {
            var html = Encoding.UTF8.GetString(await Get(uri));
            foreach (Match tag in Regex.Matches(html, @"(?i)<link\b[^>]{1,2048}>", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                if (!Regex.IsMatch(tag.Value, "(?i)rel\\s*=\\s*['\"][^'\"]*icon"))
                    continue;
                var m = Regex.Match(tag.Value, "(?i)href\\s*=\\s*['\"]([^'\"]+)");

                if (m.Success && Uri.TryCreate(uri, WebUtility.HtmlDecode(m.Groups[1].Value), out var icon) && icon.GetLeftPart(UriPartial.Authority) == uri.GetLeftPart(UriPartial.Authority))
                    candidates.Add(icon);
                if (candidates.Count == 4)
                    break;
            }
        }
        catch { }
        candidates.Add(new Uri(uri, "/favicon.ico"));
        foreach (var url in candidates.Distinct())
            try
            {
                var bytes = await Get(url);
                var bitmap = Decode(bytes);
                Directory.CreateDirectory(Path.GetDirectoryName(Cache(item)));
                File.WriteAllBytes(Cache(item), bytes);
                return bitmap;
            }
            catch { }
        throw new Exception("アイコンを取得できませんでした。");
    }
    async void Manual(Entry i)
    {
        if (i == null || !Web(i.Target) || i.Icon.Mode == "custom")
        {
            Notice("自動アイコンのWeb項目を選択してください。");
            return;
        }
        if (!Ask("このサイトに接続してアイコンを取得しますか？\n" + i.Target))
            return;
        try
        {
            await FetchIcon(i);
            Render(i.Id);
        }
        catch (Exception e) { Warn(e); }
    }
    static System.Threading.SemaphoreSlim pool = new(5);
    static HashSet<string> attempted = new();
    void Refresh()
    {
        if (Current?.Item is not { } i)
            return;
        var li = (ListViewItem)list.SelectedItem;
        Decorate(li, (Image)((DockPanel)li.Content).Tag, i, true);
    }
    async void Decorate(ListViewItem li, Image img, Entry item, bool manual = false)
    {
        var options = opt;
        await pool.WaitAsync();
        try
        {
            if (!list.Items.Contains(li))
                return;
            bool web = Web(item.Target);
            var result = await Task.Run(() =>
            {
                BitmapSource pic = null;
                bool missing = false;
                try
                {
                    string file = null;
                    if (item.Icon.Mode == "custom")
                    {
                        var source = item.Icon.Source ?? Path.Combine("icons", item.Id + ".png");
                        var full = Path.GetFullPath(source);
                        if (!Remote(full) && full.StartsWith(Path.GetFullPath("icons") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            file = full;
                    }
                    else if (web)
                    {
                        file = Cache(item);
                    }
                    if (file != null && File.Exists(file) && new FileInfo(file).Length <= 16777216)
                        pic = Decode(File.ReadAllBytes(file));
                }
                catch { }
                if (pic==null && item.Target.StartsWith(AppPrefix,StringComparison.OrdinalIgnoreCase))
                    pic=AppIcon(item.Target);
                if (Kind(item.Target) == "file")
                {
                    var path = Resolve(item.Target);
                    if (manual || !Remote(path))
                    {
                        var exists = Path.Exists(path);
                        missing = (options.ScanLocal || manual) && !exists;
                        if (pic == null && exists && Directory.Exists(path))
                            pic = FolderIcon(path);
                        if (pic == null && exists && File.Exists(path))
                            try
                            {
                                using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
                                if (icon != null)
                                {
                                    pic = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                                    pic.Freeze();
                                }
                            }
                            catch { }
                    }
                }
                return (pic, missing);
            });
            if (!list.Items.Contains(li))
                return;
            if (result.missing)
                li.SetResourceReference(ForegroundProperty, "Danger");
            else
                li.ClearValue(ForegroundProperty);
            img.Source = result.pic ?? fallback;
            if (item.Icon.Mode != "custom" && web && opt.AllowFavicons && (manual || result.pic == null && attempted.Add(item.Target)))
                img.Source = await FetchIcon(item);
        }
        catch (Exception e) { if (manual) status.Text = e.Message; }
        finally { pool.Release(); }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ShellInfo
    {
        public IntPtr Icon; public int Index; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellInfo result, uint size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    static BitmapSource FolderIcon(string path)
    {
        SHGetFileInfo(path, 0, out var info, (uint)Marshal.SizeOf<ShellInfo>(), 0x100);
        return ShellBitmap(info);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHParseDisplayName(string path,IntPtr context,out IntPtr pidl,uint flags,out uint attributes);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(IntPtr pidl,uint attributes,out ShellInfo result,uint size,uint flags);
    static BitmapSource AppIcon(string path)
    {
        if (SHParseDisplayName(path,IntPtr.Zero,out var pidl,0,out _)!=0) return null;
        try
        {
            SHGetFileInfo(pidl,0,out var info,(uint)Marshal.SizeOf<ShellInfo>(),0x108);
            return ShellBitmap(info);
        }
        finally { Marshal.FreeCoTaskMem(pidl); }
    }
    static BitmapSource ShellBitmap(ShellInfo info)
    {
        if (info.Icon == IntPtr.Zero)
            return null;
        try
        {
            var pic = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            pic.Freeze();
            return pic;
        }
        finally { DestroyIcon(info.Icon); }
    }
    static BitmapSource fallback => Imaging.CreateBitmapSourceFromHIcon(System.Drawing.SystemIcons.Application.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
}





