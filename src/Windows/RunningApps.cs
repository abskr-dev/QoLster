using System.Text;
partial class Launcher
{
    delegate bool EnumCallback(IntPtr hwnd, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback, IntPtr arg);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr hwnd);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetApplicationUserModelId(IntPtr process,ref uint length,StringBuilder name);

    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int size);
    // デスクトップも explorer.exe のタイトル付きウィンドウなので、起動中のアプリとして扱わない。
    static bool Desktop(IntPtr hwnd)
    {
        var name=new StringBuilder(64);
        return GetClassName(hwnd,name,name.Capacity)>0 && name.ToString() is "Progman" or "WorkerW";
    }

    record LiveWindow(IntPtr Window,uint Pid);
    static Dictionary<string,LiveWindow> WindowMap()
    {
        var map = new Dictionary<string,LiveWindow>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<uint>();
        EnumWindows((hwnd,_) =>
        {
            if (!IsWindowVisible(hwnd) || GetWindowTextLength(hwnd)==0 || Desktop(hwnd)) return true;
            GetWindowThreadProcessId(hwnd,out uint pid);
            if (pid==Environment.ProcessId || !seen.Add(pid)) return true;
            var process = OpenProcess(0x1000,false,pid);
            if (process==IntPtr.Zero) return true;
            try
            {
                var window = new LiveWindow(hwnd,pid);
                int n=2048;
                var text=new StringBuilder(n);
                if (QueryFullProcessImageName(process,0,text,ref n)) map.TryAdd(text.ToString(),window);
                uint size=2048;
                if (GetApplicationUserModelId(process,ref size,text.Clear())==0 && text.Length>0)
                    map.TryAdd(AppPrefix+text,window);
            }
            finally { CloseHandle(process); }
            return true;
        },IntPtr.Zero);
        // 電卓やペイントは登録時の exe と実際のウィンドウの exe が異なる。
        foreach (var app in Builtins)
        {
            var paths=app.Candidates.Select(Environment.ExpandEnvironmentVariables).ToArray();
            var shell=paths.FirstOrDefault(p=>p.StartsWith(AppPrefix,StringComparison.OrdinalIgnoreCase) && map.ContainsKey(p));
            if (shell!=null)
                foreach (var path in paths.Where(p=>p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))
                    map.TryAdd(path,map[shell]);
        }
        return map;
    }

    static string AppKey(string target)
    {
        try
        {
            if (target.StartsWith(AppPrefix,StringComparison.OrdinalIgnoreCase)) return target;
            if (target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && Kind(target)=="file") return Resolve(target);
        }
        catch (Exception) { }
        return null;
    }

    readonly Dictionary<Border,string> runningMarks = new();
    readonly DispatcherTimer windowPoll = new() { Interval=TimeSpan.FromSeconds(3) };
    Dictionary<string,LiveWindow> runningWindows = new(StringComparer.OrdinalIgnoreCase);
    bool updatingWindows;

    Grid IconBox(Image image, Entry link)
    {
        var box=new Grid { HorizontalAlignment=HorizontalAlignment.Center };
        box.Children.Add(image);
        if (opt.ShowRunning && AppKey(link.Target) is string key)
        {
            var dot=new Border { Background=new SolidColorBrush(Color.FromRgb(22,183,114)), CornerRadius=new CornerRadius(6),
                Width=11,Height=11,BorderThickness=new Thickness(1.5),HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,image.Margin.Right-2,-2),ToolTip="起動中",Visibility=Visibility.Hidden };
            dot.SetResourceReference(Border.BorderBrushProperty,"Surface");
            box.Children.Add(dot);
            runningMarks[dot]=key;
        }
        return box;
    }
    void RefreshRunningMarks()
    {
        foreach (var mark in runningMarks)
            mark.Key.Visibility=runningWindows.ContainsKey(mark.Value) ? Visibility.Visible : Visibility.Hidden;
        if (testing || !opt.ShowRunning || !home.IsVisible || runningMarks.Count==0 || WindowState==WindowState.Minimized)
            windowPoll.Stop();
        else if (!windowPoll.IsEnabled)
        {
            windowPoll.Start();
            PollWindows();
        }
    }
    async void PollWindows()
    {
        if (updatingWindows) return;
        updatingWindows=true;
        try { runningWindows=await Task.Run(WindowMap); RefreshRunningMarks(); }
        catch (Exception ex) { Debug.WriteLine(ex); }
        finally { updatingWindows=false; }
    }
    bool UseExisting(Entry item)
    {
        if (opt.RunningAction is not ("focus" or "toggle") || AppKey(item.Target) is not string key ||
            !WindowMap().TryGetValue(key,out var win)) return false;
        GetWindowThreadProcessId(win.Window,out uint pid);
        if (pid!=win.Pid || !IsWindowVisible(win.Window)) return false;
        bool minimize=opt.RunningAction=="toggle" && !IsIconic(win.Window);
        Used(item);
        Dismiss();
        ShowWindowAsync(win.Window,minimize ? 6 : IsIconic(win.Window) ? 9 : 5);
        if (!minimize) SetForegroundWindow(win.Window);
        return true;
    }
}
