using System.Drawing;
using System.ComponentModel;

partial class Launcher
{
    static readonly string[] Anchors = ["top_left","top_right","center","bottom_left","bottom_right"];

    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool GetWindowRect(IntPtr hwnd, out NativeBounds bounds);
    [StructLayout(LayoutKind.Sequential)]
    struct NativeBounds { public int Left, Top, Right, Bottom; }

    static Rectangle AnchorBounds(Rectangle area, int width, int height, string anchor)
    {
        int w = Math.Min(area.Width, width), h = Math.Min(area.Height, height);
        int dx = area.Width - w, dy = area.Height - h;
        return anchor switch
        {
            "top_left" => new(area.Left, area.Top, w, h),
            "top_right" => new(area.Left + dx, area.Top, w, h),
            "bottom_left" => new(area.Left, area.Top + dy, w, h),
            "bottom_right" => new(area.Left + dx, area.Top + dy, w, h),
            _ => new(area.Left + dx / 2, area.Top + dy / 2, w, h)
        };
    }

    void PositionLauncher()
    {
        if (opt.RememberPosition || WindowState != WindowState.Normal) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var screen = F.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == opt.DisplayDevice) ?? F.Screen.PrimaryScreen;
        if (screen == null) return;
        // 移動で表示倍率が変わる場合は、移動後の実寸でもう一度端を合わせる。
        for (int pass = 0; pass < 2; pass++)
        {
            if (!GetWindowRect(hwnd, out var bounds)) return;
            int w = bounds.Right - bounds.Left, h = bounds.Bottom - bounds.Top;
            var target = AnchorBounds(screen.WorkingArea,w,h,opt.WindowPosition);
            if (target == new Rectangle(bounds.Left,bounds.Top,w,h)) break;
            const uint noZOrderOrActivation = 0x0004 | 0x0010;
            if (!SetWindowPos(hwnd, IntPtr.Zero, target.Left,target.Top,target.Width,target.Height,noZOrderOrActivation))
            {
                status.Text = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                break;
            }
        }
    }

    static Action ConfigurePlacement(Form form, Options draft)
    {
        form.Heading("ウィンドウ");
        var ids = new List<string> { "" };
        var labels = new List<string> { "メインディスプレイ" };
        foreach (var s in F.Screen.AllScreens.OrderBy(s => s.DeviceName))
        {
            ids.Add(s.DeviceName);
            string number = Regex.Match(s.DeviceName,@"\d+$").Value;
            labels.Add($"画面 {number}　{s.Bounds.Width} × {s.Bounds.Height}" + (s.Primary ? "（メイン）" : ""));
        }
        if (!string.IsNullOrEmpty(draft.DisplayDevice) && !ids.Contains(draft.DisplayDevice))
        {
            ids.Add(draft.DisplayDevice);
            labels.Add(draft.DisplayDevice + "（未接続）");
        }
        var monitor = form.Choice("ディスプレイ",labels.ToArray(),ids.IndexOf(draft.DisplayDevice));
        var index = Array.IndexOf(Anchors,draft.WindowPosition);
        var anchor = form.Choice("表示位置",["前回の位置を記憶","左上","右上","中央","左下","右下"],
            draft.RememberPosition ? 0 : index < 0 ? 3 : index + 1);
        form.ResetPosition=()=>{ monitor.SelectedIndex=0;anchor.SelectedIndex=0; };
        monitor.SelectionChanged += (_,_) => { if (anchor.SelectedIndex == 0) anchor.SelectedIndex = 3; };

        return () =>
        {
            draft.RememberPosition = anchor.SelectedIndex == 0;
            draft.DisplayDevice = ids[monitor.SelectedIndex];
            if (!draft.RememberPosition) draft.WindowPosition = Anchors[anchor.SelectedIndex - 1];
        };
    }
}
