#if DEBUG
using System.IO.Compression;
using P = UpdatePackage;
partial class Launcher
{
    public static void CheckUpdates(string previous,string current,string result)
    {
        var temp = Directory.CreateTempSubdirectory("qolster-update-");
        try
        {
            var root = temp.CreateSubdirectory("固定 先").FullName;
            var old = P.Extract(previous,root);
            var stage = temp.CreateSubdirectory("stage").FullName;
            var next = P.Extract(current,stage);
            if (ReleaseVersion.Parse(next.Version).CompareTo(ReleaseVersion.Parse(old.Version)) <= 0) throw new Exception("versions");
            using (var archive = ZipFile.OpenRead(current))
            {
                if (ReadUpdate(archive, next.Lite).Version != next.Version) throw new Exception("wrong edition");
                try { ReadUpdate(archive, !next.Lite); throw new Exception("accepted wrong edition"); }
                catch (InvalidDataException) { }
            }
            if (old.Lite != next.Lite)
            {
                try { Install(root,stage,2,()=>true); throw new Exception("mixed install"); }
                catch (InvalidDataException) { }
                old.Check(root);
                File.WriteAllText(result,"OK: rejected mixed editions");
                return;
            }
            var dataFiles = new[] { "links.yaml","settings.yaml","history.db","history.db-journal","history.yaml","storage.mode","local/private.txt","icons/個人.png","unrelated.dll","ja/private.txt" };
            foreach (var f in dataFiles)
            {
                string path = Path.Combine(root,f);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path,f);
            }
            void Verify(P expected)
            {
                if (P.Installed(root).Version!=expected.Version) throw new Exception("version");
                expected.Check(root);
                foreach (var f in dataFiles)
                    if (File.ReadAllText(Path.Combine(root,f)) != f) throw new Exception("user data");
            }
            var backup = Install(root,stage,2,()=>true);
            Verify(next);
            if (old.Files.Keys.Any(x => x.StartsWith("de/")) && !next.Files.Keys.Any(x => x.StartsWith("de/")) &&
                Directory.Exists(Path.Combine(root,"de"))) throw new Exception("obsolete language folder");
            using (var zip = ZipFile.OpenRead(backup))
                if (dataFiles.Any(x=>zip.GetEntry(x)!=null)) throw new Exception("private files");
            var revert = temp.CreateSubdirectory("revert").FullName;
            P.Extract(backup,revert);
            Install(root,revert,2,()=>true);
            Verify(old);
            // 新しいフォルダーを作る前に失敗した更新も、元に戻せる。
            foreach (var folder in next.Files.Keys.Except(old.Files.Keys).Select(Path.GetDirectoryName).Where(x=>x!="").Distinct())
                if (Directory.Exists(Path.Combine(root,folder)) && !Directory.EnumerateFileSystemEntries(Path.Combine(root,folder)).Any())
                    Directory.Delete(Path.Combine(root,folder));
            ReplaceProgram(root,revert,old,next);
            Verify(old);
            foreach (bool failCopy in new[]{true,false})
            {
                stage = temp.CreateSubdirectory(Guid.NewGuid().ToString("N")).FullName;
                P.Extract(current,stage);
                try
                {
                    Install(root,stage,2,()=>false,n=>{if (failCopy && n==P.Exe) throw new IOException("simulated");});
                    throw new Exception("rollback missing");
                }
                catch (IOException ex) when (ex.Message.StartsWith("以前のバージョン")) { }
                Verify(old);
            }
            var bad = Path.Combine(temp.FullName,"invalid.zip");
            File.Copy(current,bad);
            using (var z=ZipFile.Open(bad,ZipArchiveMode.Update))
            {
                z.GetEntry(P.Signature).Delete();
                using var s=z.CreateEntry(P.Signature).Open();
                s.Write(new byte[64]);
            }
            try { P.Extract(bad,temp.CreateSubdirectory("bad").FullName); throw new Exception("accepted tampering"); }
            catch (InvalidDataException) { }
            File.WriteAllText(result,"OK: update, restore, interrupted copy, failed launch, signature, personal data");
        }
        catch (Exception ex) { File.WriteAllText(result,ex.ToString()); Environment.ExitCode=1; }
        finally { temp.Delete(true); }
    }
}
#endif
