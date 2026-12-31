using System.Threading;
using P = UpdatePackage;

partial class Launcher
{
    const string StagePrefix = ".qolster-stage-";
    static string HomeDir => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    static string ReadyName(string token) => @"Local\QoLsterReady-" + token;
    static Process RunLauncher(string dir, params string[] arguments)
    {
        var info = new ProcessStartInfo(P.At(dir,P.Exe)) { WorkingDirectory = dir, UseShellExecute = false };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        return Process.Start(info);
    }

    static void CleanStage(string root,string token)
    {
        if (!Guid.TryParseExact(token,"N",out _)) return;
        var path = Path.Combine(root,StagePrefix+token);
        try
        {
            if (Directory.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                Directory.Delete(path,true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // 署名済みのプログラムだけを置換。以前の配布物にない同名の利用者ファイルは上書きしない。
    static void ReplaceProgram(string root, string source, P incoming, P outgoing, Action<string> afterCopy = null)
    {
        incoming.Check(source);
        foreach (var name in incoming.Names())
        {
            var dest = P.At(root,name);
            if (incoming.Files.TryGetValue(name,out var hash) && File.Exists(dest) && P.Hash(dest)==hash)
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            var temp = dest + "." + Guid.NewGuid().ToString("N") + ".new";
            try
            {
                File.Copy(P.At(source,name),temp);
                File.Move(temp,dest,true);
            }
            finally { File.Delete(temp); }
            afterCopy?.Invoke(name);
        }
        foreach (var name in outgoing.Files.Keys.Except(incoming.Files.Keys,StringComparer.OrdinalIgnoreCase))
        {
            // 追加予定のフォルダーを作る前に失敗した場合、File.Delete は例外になる。
            var path = P.At(root,name);
            if (File.Exists(path)) File.Delete(path);
        }
        P.Installed(root).Check(root);
        // Only remove empty language folders previously listed in the signed package.
        foreach (var dir in outgoing.Files.Keys.Select(Path.GetDirectoryName).Where(d => !string.IsNullOrEmpty(d)).Distinct())
        {
            var path = Path.Combine(root, dir);
            try
            {
                if (Directory.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                    Directory.Delete(path, recursive: false);
            }
            catch (IOException) { } // A user file or a new resource still occupies the directory.
            catch (UnauthorizedAccessException) { }
        }
    }

    static string Install(string root, string stage, int keep, Func<bool> restart, Action<string> afterCopy = null)
    {
        var current = P.Installed(root);
        var next = P.Installed(stage);
        if (current.Lite != next.Lite) throw new InvalidDataException("同じ種類の更新用 ZIP を選択してください。");
        current.Check(root);
        next.Check(stage);
        foreach (var name in next.Files.Keys.Except(current.Files.Keys,StringComparer.OrdinalIgnoreCase))
            if (Path.Exists(P.At(root,name))) throw new IOException("既存ファイルと重複しています: " + name);
        var folder = Directory.CreateDirectory(Path.Combine(root,"backup"));
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("バックアップ先にリンクは使えません。");
        var backup = Path.Combine(folder.FullName,$"QoLster-{current.Version}-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.zip");
        current.Archive(root,backup);
        var restore = Path.Combine(stage,"restore");
        var old = P.Extract(backup,restore);
        try
        {
            ReplaceProgram(root,stage,next,current,afterCopy);
            if (!restart()) throw new IOException("更新版が起動できませんでした。");
        }
        catch (Exception ex)
        {
            try { ReplaceProgram(root,restore,old,next); }
            catch (Exception error)
            {
                throw new IOException($"自動復旧できませんでした。終了後、次の ZIP を元の場所に展開してください。\n{backup}\n{error.Message}",error);
            }
            throw new IOException("以前のバージョンに戻しました。\n" + ex.Message,ex);
        }
        try
        {
            foreach (var f in folder.GetFiles("QoLster-*.zip")
                .Where(f=>Regex.IsMatch(f.Name,@"^QoLster-" + ReleaseVersion.Pattern + @"-\d{8}-\d{9}-[0-9a-f]{32}\.zip$"))
                .OrderByDescending(f=>f.LastWriteTimeUtc).Skip(Math.Clamp(keep,1,10)))
                f.Delete();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return backup;
    }

    static void ApplyUpdate(int pid,int keep)
    {
        var stage = HomeDir;
        var name = Path.GetFileName(stage);
        if (!name.StartsWith(StagePrefix) || !Guid.TryParseExact(name[StagePrefix.Length..],"N",out _)) return;
        string token = name[StagePrefix.Length..];
        var root = Directory.GetParent(stage).FullName;
        try
        {
            try
            {
                using var parent = Process.GetProcessById(pid);
                if (!parent.WaitForExit(30000)) throw new TimeoutException("本体の終了を確認できません。");
            }
            catch (ArgumentException) { /* 既に終了済み */ }
            try
            {
                var dataRoot = DataLocation.Resolve(root);
                DiagnosticsLog.Configure(SettingsFile.Enabled(Store.Raw(Path.Combine(dataRoot, Settings))), dataRoot);
            }
            catch (Exception) { /* Logging is optional. */ }
            using var guard = new Mutex(true,@"Local\QoLster",out bool first);
            if (!first) throw new IOException($"{ProductInfo.Name} が起動中です。");
            bool released = false;
            void Release()
            {
                if (released) return;
                // 本体は名前付き Mutex の存在で二重起動を判定する。所有権だけでなくハンドルも手放す。
                guard.ReleaseMutex();
                guard.Dispose();
                released = true;
            }
            try
            {
                Install(root,stage,keep,() =>
                {
                    using var ready = new EventWaitHandle(false,EventResetMode.ManualReset,ReadyName(token));
                    Release();
                    using var child = RunLauncher(root,"--updated",token);
                    for (int i=0;i<300;i++)
                    {
                        if (ready.WaitOne(100)) return true;
                        if (child.HasExited)
                        {
                            if (ready.WaitOne(0)) return true;
                            var detail = Path.Combine(stage,"startup-error.txt");
                            throw new IOException(File.Exists(detail) ? File.ReadAllText(detail) :
                                $"更新版が起動完了前に終了しました（終了コード {child.ExitCode}）。");
                        }
                    }
                    // 実行中のプロセスは強制終了・上書きしない。
                    if (child.HasExited) return false;
                    DiagnosticsLog.Write(DiagnosticsLog.Event.UpdateFailure, new TimeoutException());
                    MessageBox.Show("更新版の起動完了を確認できませんでした。動作しない場合は backup の ZIP を使用してください。",$"{ProductInfo.Name} 更新");
                    return true;
                });

            }
            catch (Exception ex)
            {
                Release();
                DiagnosticsLog.Write(DiagnosticsLog.Event.UpdateFailure, ex); MessageBox.Show(ex.Message,$"{ProductInfo.Name} 更新");
                P.Installed(root).Check(root);
                RunLauncher(root,"--restored",token);
            }
        }
        catch (Exception ex) { DiagnosticsLog.Write(DiagnosticsLog.Event.UpdateFailure, ex); MessageBox.Show(ex.Message,$"{ProductInfo.Name} 更新"); }
    }
}


