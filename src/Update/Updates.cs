using System.IO.Compression;
using System.Threading;
using Microsoft.Win32;
using P = UpdatePackage;

partial class Launcher
{
    bool checkingUpdate;
    static string DefaultSource => Path.GetFullPath(Path.Combine(HomeDir,"..","Updates"));
    static string UpdateSource(string folder) => string.IsNullOrWhiteSpace(folder) ? DefaultSource : Path.GetFullPath(folder.Trim());
    static ReleaseVersion CurrentVersion => ProductInfo.Version;

#if QOLSTER_LITE
    const bool LiteBuild = true;
#else
    const bool LiteBuild = false;
#endif
    static P ReadUpdate(ZipArchive zip, bool lite)
    {
        var package = P.Inspect(zip);
        if (package.Lite != lite)
            throw new InvalidDataException(lite ? "軽量版（QoLster-Lite）の更新用 ZIP を選択してください。" :
                "ランタイム同梱版（QoLster）の更新用 ZIP を選択してください。");
        return package;
    }

    static (string path, ReleaseVersion version) Latest(string source, bool lite = LiteBuild)
    {
        var best = CurrentVersion;
        string result = null;
        var prefix = lite ? "QoLster-Lite-" : "QoLster-";
        foreach (string path in Directory.EnumerateFiles(source,prefix + "*-win-x64.zip"))
        {
            var match = Regex.Match(Path.GetFileName(path),"^" + prefix + "(" + ReleaseVersion.Pattern + @")-win-x64\.zip$",RegexOptions.IgnoreCase);
            if (!match.Success || !ReleaseVersion.TryParse(match.Groups[1].Value,out var version) || !version.CanUpdateFrom(CurrentVersion) || version.CompareTo(best) <= 0) continue;
            using var zip = ZipFile.OpenRead(path);
            if (zip.GetEntry(P.Index) == null) continue; // Ignore archives from other product lines.
            if (ReadUpdate(zip,lite).Version != version.ToString()) throw new InvalidDataException("ZIP の名前とバージョンが一致しません。");
            best = version;
            result = path;
        }
        return (result,best);
    }

    void ChooseUpdate(bool restore)
    {
        if (checkingUpdate) return;
        string folder = restore ? Path.Combine(HomeDir,"backup") : UpdateSource(opt.UpdateFolder);
        var dialog = new OpenFileDialog { Title = restore ? "以前のバージョンに戻す" : "更新用 ZIP を選択", Filter = $"{ProductInfo.Name} ZIP|*.zip", InitialDirectory = folder };
        if (dialog.ShowDialog(this)==true) CheckUpdate(false,dialog.FileName,restore);
    }

    async void CheckUpdate(bool automatic = false, string selected = null, bool restore = false)
    {
        if (checkingUpdate || quitting || Busy) return;
        checkingUpdate = true;
        DiagnosticsLog.Write(DiagnosticsLog.Event.UpdateCheck);
        string token = Guid.NewGuid().ToString("N");
        string stage = Path.Combine(HomeDir,StagePrefix+token);
        bool staged = false, handedOff = false;

        try
        {
            var source = selected == null ? UpdateSource(opt.UpdateFolder) : null;
            var candidate = await Task.Run(() =>
            {
                if (selected == null) return Latest(source);
                using var zip = ZipFile.OpenRead(selected);
                return (path:selected,version:ReleaseVersion.Parse(ReadUpdate(zip,LiteBuild).Version));
            });
            if (quitting || Busy) return;
            if (candidate.path == null)
            {
                if (!automatic) Notice($"新しいバージョンはありません。\n現在 {CurrentVersion}\n{source}");
                return;
            }
            if (restore ? candidate.version.CompareTo(CurrentVersion) >= 0 : candidate.version.CompareTo(CurrentVersion) <= 0)
                throw new InvalidDataException(restore ? "現在より前のバージョンを選択してください。" : "現在より新しい ZIP を選択してください。");
            string action = restore ? "以前のバージョンに戻す" : "アップデート";
            if (!Ask($"{action}\n{CurrentVersion} → {candidate.version}\n{candidate.path}\n\n本体をバックアップし、プログラムだけを入れ替えて再起動します。続けますか？")) return;
            if (Path.Exists(stage)) throw new IOException("一時フォルダーを作成できません。");
            Directory.CreateDirectory(stage);
            staged = true;
            IsEnabled = false;
            status.Text = "更新ファイルを検証中…";
            try
            {
                await Task.Run(() =>
                {
                    var installed = P.Installed(HomeDir);
                    installed.Check(HomeDir);
                    var extracted = P.Extract(candidate.path,stage);
                    if (extracted.Lite != LiteBuild || extracted.Version != candidate.version.ToString())
                        throw new IOException("更新ファイルが変更されました。");
                });
            }
            finally { IsEnabled = true; status.Text = ""; }
            if (quitting || Busy) return;
            QuitCore(() =>
            {
                DiagnosticsLog.Write(DiagnosticsLog.Event.UpdateApply);
                RunLauncher(stage,"--apply-update",Environment.ProcessId.ToString(),opt.UpdateBackups.ToString());
                handedOff = true;
            });
        }
        catch (Exception ex)
        {
            DiagnosticsLog.Write(DiagnosticsLog.Event.UpdateFailure, ex);
            if (!automatic || staged) Warn(ex);
            else if (ex is not DirectoryNotFoundException) status.Text = "更新確認失敗: " + ex.Message;
        }
        finally
        {
            if (staged && !handedOff) CleanStage(HomeDir,token);
            checkingUpdate = false;
        }
    }

    void UpdateStartup(string[] args)
    {
        if (args is ["--updated" or "--restored", var token] && Guid.TryParseExact(token,"N",out _))
        {
            DiagnosticsLog.Write(args[0]=="--updated" ? DiagnosticsLog.Event.Updated : DiagnosticsLog.Event.Restored);
            if (EventWaitHandle.TryOpenExisting(ReadyName(token),out var signal))
                using (signal) signal.Set();
            _ = Task.Run(async () =>
            {
                await Task.Delay(2000);
                CleanStage(HomeDir,token);
            });
            if (args[0]=="--updated") status.Text = $"✓ {CurrentVersion} に更新しました";
        }
        else if (opt.AutoCheckUpdates) CheckUpdate(true);
    }
}



