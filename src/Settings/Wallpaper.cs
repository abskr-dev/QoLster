using Drawing = System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Media.Effects;

partial class Launcher
{
    static bool Movie(string path) => Path.GetExtension(path)?.ToLowerInvariant() is ".mp4" or ".webm" or ".wmv";
    static bool Gif(string path) => string.Equals(Path.GetExtension(path),".gif",StringComparison.OrdinalIgnoreCase);
    static bool BackgroundFile(string path) => Movie(path) || Gif(path) ||
        Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tif" or ".tiff" or ".webp";

    MediaPlayer player;
    Drawing.Image gif;
    MemoryStream gifData;
    readonly DispatcherTimer frames = new();
    int frameIndex, frameCount;
    byte[] delays;
    ImageBrush gifBrush;
    BitmapSource still;
    string activeBackground;
    bool playing;
    int backgroundRevision;
    bool VisibleBackground => settingsHost==null && home.IsVisible && WindowState!=WindowState.Minimized && !quitting;
    double PlaybackSpeed => Math.Clamp(opt.BackgroundSpeed,.25,3);

    readonly Border wallLayer = new() { IsHitTestVisible = false };

    void PaintBackground(Brush source)
    {
        if (source==null) { ApplyWallpaper(null); return; }
        wallLayer.Effect = opt.BackgroundBlur > 0
            ? new BlurEffect { Radius = Math.Clamp(opt.BackgroundBlur, 1, 40) } : null;
        source.Opacity=Math.Clamp(opt.BackgroundOpacity,0,100)/100.0;
        wallLayer.Background=source;
        list.Background=Brushes.Transparent;
    }

    void ReleaseMedia()
    {
        frames.Stop();
        gif?.Dispose();
        gif=null;
        gifData?.Dispose();
        gifData=null;
        gifBrush=null;
        var old=player;
        player=null;
        old?.Close();
        activeBackground=null;
    }

    void MediaError(string message)
    {
        ReleaseMedia();
        ApplyWallpaper(null);
        DiagnosticsLog.Write(DiagnosticsLog.Event.Background);
        status.Text="背景を表示できません";
        status.ToolTip=message;
    }

    void NextGifFrame()
    {
        if (!VisibleBackground || gif==null) return;
        try
        {
            gif.SelectActiveFrame(FrameDimension.Time,frameIndex);
            using var bmp = new Drawing.Bitmap(gif.Width,gif.Height,Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var graphics=Drawing.Graphics.FromImage(bmp)) graphics.DrawImageUnscaled(gif,0,0);
            var pixels=bmp.LockBits(new Drawing.Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadOnly,bmp.PixelFormat);
            try
            {
                var source=BitmapSource.Create(bmp.Width,bmp.Height,96,96,PixelFormats.Pbgra32,null,pixels.Scan0,pixels.Stride*bmp.Height,pixels.Stride);
                source.Freeze();
                gifBrush.ImageSource=source;
            }
            finally { bmp.UnlockBits(pixels); }
            int ms=delays?.Length>=(frameIndex+1)*4 ? Math.Clamp(BitConverter.ToInt32(delays,frameIndex*4),2,60000)*10 : 100;
            frames.Interval=TimeSpan.FromMilliseconds(Math.Max(20,ms/PlaybackSpeed));
            frameIndex=(frameIndex+1)%frameCount;
            if (frameCount>1) frames.Start();
        }
        catch (Exception ex) { MediaError(ex.Message); }
    }

    void ShowMedia(string path,BitmapSource image=null)
    {
        ReleaseMedia();
        activeBackground=path;
        status.ToolTip=null;
        if (string.IsNullOrWhiteSpace(path)) { ApplyWallpaper(null); return; }
        if (Movie(path))
        {
            ApplyWallpaper(null);
            var current=player=new MediaPlayer { IsMuted=true, Volume=0 };
            current.MediaOpened+=(_,_)=>{
                if (player!=current) return;
                if (!current.HasVideo) { MediaError("動画の形式を確認してください。"); return; }
                var drawing=new VideoDrawing { Player=current, Rect=new Rect(0,0,current.NaturalVideoWidth,current.NaturalVideoHeight) };
                PaintBackground(new DrawingBrush(drawing){ Stretch=Stretch.UniformToFill });
                current.SpeedRatio=PlaybackSpeed;
                if (VisibleBackground) current.Play(); else current.Pause();
            };
            current.MediaEnded+=(_,_)=>{
                if (player!=current) return;
                current.Position=TimeSpan.Zero;
                if (VisibleBackground) current.Play();
            };
            current.MediaFailed+=(_,e)=>{ if (player==current) MediaError(e.ErrorException.Message); };
            current.Open(new Uri(Path.GetFullPath(path)));
            if (VisibleBackground) current.Play();
        }
        else if (Gif(path))
        {
            if (new FileInfo(path).Length>128L*1024*1024) throw new IOException("GIF は128 MiB以内にしてください。");
            gifData=new MemoryStream(File.ReadAllBytes(path));
            gif=Drawing.Image.FromStream(gifData);
            if ((long)gif.Width*gif.Height>16777216) throw new IOException("GIFのサイズが大きすぎます。");
            frameCount=gif.GetFrameCount(FrameDimension.Time);
            frameIndex=0;
            delays=gif.PropertyIdList.Contains(0x5100) ? gif.GetPropertyItem(0x5100)?.Value : null;
            gifBrush=new ImageBrush { Stretch=Stretch.UniformToFill };
            PaintBackground(gifBrush);
            NextGifFrame();
        }
        else
        {
            var bitmap=image??ReadWallpaper(path);
            if (!opt.RandomBackground) still=bitmap;
            PaintBackground(new ImageBrush(bitmap){Stretch=Stretch.UniformToFill});
        }
    }

    async void SyncMedia(bool reset=false)
    {
        if (reset) { ReleaseMedia(); playing=false; }
        if (!VisibleBackground)
        {
            backgroundRevision++;
            playing=false;
            frames.Stop();
            player?.Pause();
            return;
        }
        if (playing) return;
        playing=true;
        int revision=++backgroundRevision;
        try
        {
            string path=opt.BackgroundPath;
            if (opt.RandomBackground && !string.IsNullOrWhiteSpace(path))
            {
                string[] choices;
                try { choices=await Task.Run(()=>Directory.EnumerateFiles(path).Where(BackgroundFile).ToArray()); }
                catch (Exception ex)
                {
                    await Dispatcher.InvokeAsync(()=>{ if (revision==backgroundRevision && VisibleBackground) MediaError(ex.Message); });
                    return;
                }
                await Dispatcher.InvokeAsync(()=>{
                    if (revision!=backgroundRevision || !VisibleBackground) return;
                    if (choices.Length==0) { MediaError("選択したフォルダーに背景用ファイルがありません。"); return; }
                    if (choices.Length>1) choices=choices.Where(p=>p!=activeBackground).ToArray();
                    try { Display(choices[Random.Shared.Next(choices.Length)]); }
                    catch (Exception ex) { MediaError(ex.Message); }
                });
                return;
            }
            Display(path);
        }
        catch (Exception ex) { if (revision==backgroundRevision) MediaError(ex.Message); }

        void Display(string path)
        {
            if (path==activeBackground && !reset)
            {
                player?.Play();
                if (gif!=null) NextGifFrame();
                return;
            }
            ShowMedia(path,opt.RandomBackground ? null : still);
        }
    }

    void SetupMedia()
    {
        frames.Tick+=(_,_)=>NextGifFrame();
        home.IsVisibleChanged+=(_,_)=>SyncMedia();
        StateChanged+=(_,_)=>SyncMedia();
        Closed+=(_,_)=>ReleaseMedia();
    }
}

