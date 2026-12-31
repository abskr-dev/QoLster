partial class Launcher
{
    partial class Form
    {
        static Border BackgroundPreview(TextBox file,ComboBox opacity,ComboBox blur,ComboBox speed,Func<bool> random)
        {
            var layer=new Grid{ClipToBounds=true};
            var scene=new Grid();
            layer.Children.Add(scene);
            var caption=new TextBlock{Text="キーワードで検索",Margin=new Thickness(12,7,12,7),TextWrapping=TextWrapping.Wrap};
            caption.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
            var sample=Panel(caption);
            sample.VerticalAlignment=VerticalAlignment.Center;
            sample.HorizontalAlignment=HorizontalAlignment.Center;
            layer.Children.Add(sample);
            var preview=Panel(layer);
            preview.Height=132;
            preview.Margin=new Thickness(0,0,0,10);
            MediaElement movie=null;
            int generation=0;
            void Adjust()
            {
                scene.Opacity=new[]{.1,.25,.4,.6,.8,1}[opacity.SelectedIndex];
                scene.Effect=blur.SelectedIndex==0?null:new System.Windows.Media.Effects.BlurEffect{Radius=new[]{0,4,10,20}[blur.SelectedIndex]};
                if(movie!=null)movie.SpeedRatio=new[]{.5,.75,1,1.25,1.5,2}[speed.SelectedIndex];
            }
            async void Load()
            {
                int id=++generation;
                movie?.Close();movie=null;
                scene.Children.Clear();
                if(!preview.IsVisible)return;
                string path=file.Text;
                caption.Text="背景は未設定です";
                if(string.IsNullOrEmpty(path))return;
                try
                {
                    if(random())
                    {
                        caption.Text="読み込み中…";
                        string folder=path;
                        path=await Task.Run(()=>Directory.EnumerateFiles(folder).FirstOrDefault(BackgroundFile));
                        if(id!=generation)return;
                        if(path==null){caption.Text="表示できるファイルがありません";return;}
                    }
                    caption.Text=Gif(path)?"GIF プレビュー（静止画）":"キーワードで検索";
                    if(Movie(path))
                    {
                        var player=movie=new MediaElement{LoadedBehavior=MediaState.Manual,IsMuted=true,Volume=0,Stretch=Stretch.UniformToFill};
                        player.MediaEnded+=(_,_)=>{if(id==generation){player.Position=TimeSpan.Zero;player.Play();}};
                        player.MediaFailed+=(_,_)=>{if(id==generation)caption.Text="動画を再生できません";};
                        scene.Children.Add(player);
                        player.Source=new Uri(Path.GetFullPath(path));
                        player.Play();
                    }
                    else scene.Children.Add(new Image{Source=ReadWallpaper(path),Stretch=Stretch.UniformToFill});
                    Adjust();
                }
                catch(Exception ex){if(id==generation){caption.Text="プレビューできません";caption.ToolTip=ex.Message;}}
            }
            preview.IsVisibleChanged+=(_,_)=>Load();
            file.TextChanged+=(_,_)=>Load();
            foreach(var box in new[]{opacity,blur,speed})box.SelectionChanged+=(_,_)=>Adjust();
            return preview;
        }
    }
}
