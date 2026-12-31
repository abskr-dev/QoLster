partial class Launcher
{
    static FileSystemInfo[] BrowseEntries(string path) =>
        new DirectoryInfo(path).EnumerateFileSystemInfos("*",new EnumerationOptions { IgnoreInaccessible=false, AttributesToSkip=FileAttributes.Hidden|FileAttributes.System })
            .OrderByDescending(f=>f is DirectoryInfo).ThenBy(f=>f.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();

    MenuItem BrowseMenu(string path,string title)
    {
        var menu=new MenuItem { Header=new TextBlock { Text=title, MaxWidth=330, TextTrimming=TextTrimming.CharacterEllipsis }, ToolTip=path };
        var placeholder=new MenuItem { Header="読み込み中…", IsEnabled=false };
        menu.Items.Add(placeholder);
        bool loading=false;
        menu.SubmenuOpened += async (_,e)=>
        {
            if (e.OriginalSource!=menu || loading || !menu.Items.Contains(placeholder)) return;
            loading=true;
            try
            {
                var entries = await Task.Run(()=>BrowseEntries(path));
                if (!menu.IsSubmenuOpen) return;
                Add(menu,"このフォルダーを開く",()=>{ OpenDir(path); Dismiss(); });
                if (entries.Length==0) menu.Items.Add(new MenuItem { Header="（空のフォルダー）",IsEnabled=false });
                FillPage(menu,entries,0);
                menu.Items.Remove(placeholder);
            }
            catch (Exception ex) { placeholder.Header="読み込めません"; placeholder.ToolTip=ex.Message; }
            finally { loading=false; }
        };
        return menu;
    }

    void FillPage(MenuItem menu, FileSystemInfo[] entries,int offset)
    {
        const int pageSize=40;
        foreach (var entry in entries.Skip(offset).Take(pageSize))
        {
            if (entry is DirectoryInfo)
                menu.Items.Add(BrowseMenu(entry.FullName,entry.Name));
            else
            {
                var file=new MenuItem { Header=new TextBlock { Text=entry.Name,MaxWidth=330,TextTrimming=TextTrimming.CharacterEllipsis },ToolTip=entry.FullName };
                file.Click+=(_,_)=>Try(()=>
                {
                    Process.Start(ShellStart(entry.FullName,true));
                    Dismiss();
                });
                menu.Items.Add(file);
            }
        }
        if (offset+pageSize>=entries.Length) return;
        var next=new MenuItem { Header="続きを表示" };
        next.Items.Add(new MenuItem{Header="…"});
        next.SubmenuOpened+=(_,e)=>
        {
            if (e.OriginalSource!=next || next.Tag!=null) return;
            next.Tag=true;
            FillPage(next,entries,offset+pageSize);
            next.Items.RemoveAt(0);
        };
        menu.Items.Add(next);
    }
}
