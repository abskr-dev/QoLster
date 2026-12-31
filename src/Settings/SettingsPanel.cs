partial class Launcher
{
    static void OpenManual(string name)
    {
        string folder=Directory.CreateTempSubdirectory("QoLster-").FullName;
        foreach(var file in new[]{"機能説明書.html","ソフトウェア構造図.html","プライバシー.html","docs.css","YamlDotNet-LICENSE.txt"})
        {
            using var resource=typeof(Launcher).Assembly.GetManifestResourceStream(ProductInfo.DocsPrefix+file)
                ?? throw new IOException("資料がありません: "+file);
            using var output=File.Create(Path.Combine(folder,file));
            resource.CopyTo(output);
        }
        Process.Start(new ProcessStartInfo(Path.Combine(folder,name=="ライセンス"?"YamlDotNet-LICENSE.txt":name+".html")){UseShellExecute=true});
    }

    partial class Form
    {
        UIElement[] settingsFields;
        public IEnumerable<UIElement> Fields=>settingsFields??body.Children.Cast<UIElement>();
        public Action ResetPosition;
        public string Category="基本設定";
        public readonly TextBox FindSetting=new(){Height=34,Padding=new Thickness(10,5,10,5)};
        public readonly List<Button> Categories=new();
        public Button ResetCategory;
        public readonly TextBlock ChangeCount=new(){VerticalAlignment=VerticalAlignment.Center};
        static readonly (string title,string glyph,string help)[] MenuItems={
            ("基本設定","\uE713","ログオン時の自動起動と右クリックの登録を設定します。"),
            ("検索","\uE721","キーワードの一致条件と検索対象を選びます。"),
            ("ウィンドウ","\uE7F4","メイン画面のサイズや位置、最前面に表示するかを指定します。"),
            ("デザイン","\uE790","配色とアクセントカラーは保存前に確認できます。"),
            ("背景","\uEB9F","画像・動画を選ぶか、フォルダーからランダムに表示します。"),
            ("アニメーション","\uE945","呼び出しや一覧の切り替えに使う動きを設定します。"),
            ("リンク・グループ","\uE8B7","並び順をロックしても一覧編集では移動できます。"),
            ("アプリの起動","\uE8A7","起動済みのアプリの動作を選びます。初期化しても外部コマンドは残ります。"),
            ("ネットワーク","\uE774","自動取得を有効にすると登録先のサイトに通信します。"),
            ("アップデート","\uE895","バックアップの対象はプログラムのみです。リンクや設定は別途保管してください。"),
            ("キーバインド","\uE765","枠をクリックしてキーを押します。Esc で取り消し、保存で反映します。"),
            ("診断","\uE9D9","この端末に記録します。外部への自動送信はありません。"),
            ("バージョン情報","\uE946","データの保存先、初回起動ガイド、プライバシー、説明書とライセンス")
        };
        static IEnumerable<Control> Inputs(UIElement field) =>
            field is System.Windows.Controls.Panel p ? p.Children.OfType<Control>() :
            field is Control c ? new[]{c} : Array.Empty<Control>();
        static string Caption(UIElement field) => field switch {
            TextBlock t=>t.Text,
            DockPanel row=>row.Children.OfType<TextBlock>().FirstOrDefault()?.Text,
            CheckBox c=>System.Windows.Automation.AutomationProperties.GetName(c),
            WrapPanel p=>string.Join(" ",Inputs(p).Select(c=>c is Button b?b.Content.ToString():Caption(c))),
            _=>""
        };
        static string Value(UIElement field)=>string.Join("|",Inputs(field).Select(c=>c switch{
            KeyField k=>k.Gesture, TextBox t=>t.Text, ComboBox b=>b.SelectedIndex.ToString(),CheckBox k=>k.IsChecked.ToString(),_=>""}));

        // 旧表記も検索語として保持する。
        static (string name,string note) SettingText(string label)=>label switch
        {
            "ホットキー"=>("呼び出しキー","下の修飾キーと組み合わせて、画面を表示・非表示にします。"),
            "Ctrl Alt Shift"=>("修飾キー","1つ以上選択してください。"),
            "Windowsログオン時に自動起動（ショートカット）"=>("自動起動","Windowsへのログオン時にトレイに常駐します。"),
            var option when option == ProductInfo.ExplorerOption=>("右クリック登録",$"エクスプローラーに「{ProductInfo.ExplorerLabel}」を追加します。"),
            "先頭一致で検索"=>("先頭一致","キーワードの先頭から一致する候補に絞ります。"),
            "グループ名も検索"=>("グループ名の検索","グループ名も検索対象に含めます。"),
            "大文字と小文字を区別"=>("大文字・小文字の区別","英字の大文字と小文字を別の文字として扱います。"),
            "文字サイズ 8〜24"=>("文字サイズ","一覧の文字の大きさを8～24で指定します。"),
            "一覧の行間"=>("行間","リンクの上下の余白を調整します。"),
            "画面の幅"=>("幅","メイン画面の横幅を指定します。"),
            "画面の高さ"=>("高さ","メイン画面の縦の長さを指定します。"),
            "ドラッグで変えた画面サイズを次回も使う"=>("画面サイズの記憶","ドラッグで変更した大きさを次回も使います。"),
            "配色"=>("配色","ライト、ダーク、またはWindowsの設定に合わせます。"),
            "アクセントカラー"=>("アクセントカラー","ボタンや選択中の項目に使う色を選びます。"),
            "リンクの並び順"=>("リンクの並び順","メイン画面でのリンクの表示順を選びます。"),
            "メイン画面の並べ替え・移動をロック"=>("並べ替え・移動のロック","移動操作を一覧編集だけに制限します。"),
            "タイトルバーを表示"=>("タイトルバー","非表示のときは余白をドラッグして移動できます。"),
            "ローカルのリンク切れを赤字表示"=>("リンク切れの表示","見つからないローカルのリンクを赤字で示します。"),
            "マウスを重ねるとリンク先を表示"=>("リンク先の表示","マウスを重ねるとパスやURLを表示します。"),
            "起動中のアプリに緑の印を表示"=>("起動中の印","起動中と判定したアプリに緑の印を付けます。"),
            "起動済みの場合"=>("起動済みの動作","すでにウィンドウがある場合の動作を選びます。"),
            "リンクを開くまで最前面に表示"=>("最前面固定","リンクを開くまで他のウィンドウより手前に表示します。"),
            "UIアニメーションを有効にする"=>("UIアニメーション","メイン画面と設定画面の動きを有効にします。"),
            "速度"=>("アニメーション速度","画面の切り替えやボタンの動きの速さを選びます。"),
            "ファイル／場所"=>("背景の選択","画像・動画、またはランダム表示用のフォルダーを指定します。"),
            "背景の濃さ"=>("背景の濃さ","値を上げると背景が鮮やかになります。"),
            "ぼかし"=>("ぼかし","文字が読みづらいときに調整します。"),
            "GIF・動画の速度"=>("GIF・動画の速度","再生速度を選びます。動画は無音で繰り返し再生します。"),
            "ディスプレイ"=>("ディスプレイ","指定した画面が未接続のときはメイン画面を使います。"),
            "表示位置"=>("表示位置","前回の位置、四隅、中央から選びます。"),
            "グループの展開状態を記憶"=>("展開状態の記憶","グループの開閉状態を次回も引き継ぎます。"),
            "Webアイコンの自動取得（サイトへの通信あり）"=>("Webアイコン","登録先のサイトに接続してアイコンを取得します。"),
            "Webタイトルを取得（登録前にも通信します）"=>("Webタイトル","登録前にもサイトに接続してタイトルを取得します。"),
            "外部コマンドを編集"=>("外部コマンド","リンクを渡すプログラムと引数を管理します。"),
            "更新元フォルダー"=>("更新元","署名済みの更新用ZIPを探すフォルダーを指定します。"),
            "起動時に更新を確認"=>("更新の自動確認","起動時に新しいバージョンがあれば通知します。"),
            "診断ログ"=>("診断ログ","起動・終了、更新、エラーを最大7日分記録します。登録先や例外の本文は含みません。"),
            "バックアップ"=>("バックアップ世代数","更新前のプログラムを何世代残すか選びます。"),
            _=>(label,"")
        };

        static UIElement DescribeSetting(UIElement field,string title,string note)
        {
            if(field is WrapPanel buttons)buttons.Margin=new Thickness(0);
            if(note.Length==0)return field;
            var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)};
            label.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
            var sub=new TextBlock{Text=note,FontSize=12.5,Margin=new Thickness(0,4,0,0),TextWrapping=TextWrapping.Wrap};
            sub.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
            label.Children.Add(sub);
            if(field is CheckBox flag)
            {
                flag.Content=label;
                flag.Margin=new Thickness(0);
                System.Windows.Automation.AutomationProperties.SetName(flag,title);
                System.Windows.Automation.AutomationProperties.SetHelpText(flag,note);
                return flag;
            }
            var row=field as DockPanel??new DockPanel();
            FrameworkElement input;
            if(field is DockPanel line)
            {
                line.Children.RemoveAt(0);
                line.Margin=new Thickness(0);
                input=(Control)line.Children[0];
                System.Windows.Automation.AutomationProperties.SetName(input,title);
                System.Windows.Automation.AutomationProperties.SetHelpText(input,note);
            }
            else { input=(WrapPanel)field;row.Children.Add(input); }
            row.Children.Add(label);
            input.VerticalAlignment=VerticalAlignment.Center;
            bool wide=title is "背景の選択" or "更新元" or "ディスプレイ";
            void ArrangeRow(double width)
            {
                bool stacked=width<455 || wide && width<550;
                SetDock(input,stacked?Dock.Bottom:Dock.Right);
                input.Margin=stacked?new Thickness(0,8,0,0):new Thickness(0);
                input.HorizontalAlignment=stacked?HorizontalAlignment.Stretch:HorizontalAlignment.Right;
                input.Width=stacked||input is WrapPanel?double.NaN:wide?width*.47:input is TextBox?90:Math.Min(210,width*.43);
            }
            ArrangeRow(600);
            row.SizeChanged+=(_,e)=>{if(e.WidthChanged)ArrangeRow(e.NewSize.Width);};
            return row;
        }

        public void BuildSettings(Options draft, Action reset, TextBox wallpaper, ComboBox opacity,
            ComboBox blur, ComboBox speed, Func<bool> random, ComboBox theme, ComboBox color)
        {
            var app=(Launcher)owner;
            var rows=body.Children.Cast<UIElement>().ToArray();
            body.Children.Clear();
            settingsFields=rows.Where(x=>x is not TextBlock {Tag:"Section"}).ToArray();
            SetResourceReference(BackgroundProperty,"Ground");
            var bottom=(StackPanel)Children[0];
            Children.Clear();
            var footer=new DockPanel{Margin=new Thickness(6,0,0,0)};
            Attach(footer,bottom,Dock.Right);
            footer.Children.Add(ChangeCount);
            ChangeCount.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
            Attach(this,footer,Dock.Bottom);
            var top=new DockPanel{Margin=new Thickness(6,5,5,16)};
            Attach(top,new TextBlock{Text="設定",FontWeight=FontWeights.SemiBold,FontSize=21,Width=189},Dock.Left);
            Attach(top,Tool(CloseIcon,"検索をクリア",()=>{FindSetting.Clear();FindSetting.Focus();}),Dock.Right);
            var search=new Grid();
            var hint=new TextBlock{Text="設定を検索　（Ctrl + F）",IsHitTestVisible=false,Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            hint.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
            search.Children.Add(FindSetting);
            search.Children.Add(hint);
            System.Windows.Automation.AutomationProperties.SetName(FindSetting,"設定を検索");
            main=FindSetting;
            top.Children.Add(search);
            Attach(this,top,Dock.Top);
            var nav=new StackPanel();
            Attach(this,new ScrollViewer{Content=nav,Width=187,Margin=new Thickness(0,0,8,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Dock.Left);
            Children.Add(panel);
            body.Margin=new Thickness(13,10,13,12);
            var header=new DockPanel();
            ResetCategory=Btn("初期値に戻す",reset);
            ResetCategory.FontSize=12;
            Attach(header,ResetCategory,Dock.Right);
            var heading=new TextBlock{FontSize=19,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
            header.Children.Add(heading);
            body.Children.Add(header);
            var help=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,14),FontSize=13};
            help.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
            body.Children.Add(help);
            var preview=BackgroundPreview(wallpaper,opacity,blur,speed,random);
            preview.Height=105;
            preview.Margin=new Thickness(0,8,0,8);
            body.Children.Add(preview);
            var cards=new List<(string group,UIElement field,Border card,string terms,string start)>();
            string group="";
            string Commands()=>System.Text.Json.JsonSerializer.Serialize(draft.ExternalCommands);
            string commands=Commands();
            foreach(var field in rows)
            {
                if(field is TextBlock {Tag:"Section"} t){group=t.Text;continue;}
                if(field is CheckBox flag)app.SwitchStyle(flag);
                string label=Caption(field);
                var (name,note)=SettingText(label);
                if(group=="キーバインド") note=label=="呼び出しキー"
                    ? "初期値　Ctrl+Space　Ctrl・Alt・Shift と英数字または Space"
                    : "初期値　"+KeyBindings.Actions.Single(a=>a.Label==label).Default;
                var content=DescribeSetting(field,name,note);
                string terms=group+" "+name+" "+note+" "+label+" "+string.Join(" ",Inputs(field).OfType<ComboBox>().SelectMany(c=>c.Items.Cast<string>()));
                if(label=="呼び出しキー")terms+=" 呼び出し ホットキー Ctrl Alt Shift";
                if(label.Contains("重ねる"))terms+=" Tips";
                if(group=="背景")terms+=" 壁紙 画像 動画 GIF";
                if(group=="ウィンドウ")terms+=" サイズ モニター";
                var card=new Border{Child=content,Padding=new Thickness(12,10,13,10),BorderThickness=new Thickness(3,0,0,0)};
                card.SetResourceReference(BackgroundProperty,"Surface");
                cards.Add((group,field,card,terms,Value(field)));
            }
            var list=new StackPanel();
            var frame=Panel(list);
            frame.Padding=new Thickness(4);
            body.Children.Add(frame);
            foreach(var item in MenuItems)
                foreach(var row in cards.Where(r=>r.group==item.title))
                {
                    var line=new Border{Child=row.card};
                    line.SetResourceReference(BorderBrushProperty,"Line");
                    list.Children.Add(line);
                }
            if(cards.Any(c=>!MenuItems.Any(m=>m.title==c.group)))throw new InvalidOperationException("設定の分類を確認してください。");
            void UpdateChanges()
            {
                var changes=new List<string>();
                foreach(var row in cards)
                {
                    bool changed=row.start!=Value(row.field) || row.terms.Contains("外部コマンドを編集") && Commands()!=commands;
                    row.card.SetResourceReference(BorderBrushProperty,changed?"Accent":"Surface");
                    if(changed)changes.Add(row.group);
                }
                foreach(var b in Categories)
                    ((StackPanel)b.Content).Children[2].Visibility=changes.Contains((string)b.Tag)?Visibility.Visible:Visibility.Hidden;
                ChangeCount.Text=changes.Count==0?"変更はありません":changes.Count+" 項目を変更しました";
            }
            void Display()
            {
                string[] words=FindSetting.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                bool filtering=words.Length>0;
                hint.Visibility=FindSetting.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                int found=0;
                foreach(var r in cards)
                {
                    bool show=filtering?words.All(w=>r.terms.Contains(w,StringComparison.OrdinalIgnoreCase)):r.group==Category;
                    var line=(Border)r.card.Parent;
                    line.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                    line.BorderThickness=new Thickness(0,found>0?1:0,0,0);
                    if(show)found++;
                }
                frame.Visibility=found>0?Visibility.Visible:Visibility.Collapsed;
                foreach(var b in Categories)
                {
                    bool selected=!filtering && Category==(string)b.Tag;
                    b.SetResourceReference(BackgroundProperty,selected?"Soft":"Ground");
                    b.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
                }
                heading.Text=filtering?"検索結果　"+found+" 件":Category;
                help.Text=filtering?(found==0?"別のキーワードで検索してください。":"カテゴリを選ぶと検索を解除します。"):MenuItems.Single(m=>m.title==Category).help;
                ResetCategory.Visibility=filtering||Category=="バージョン情報"?Visibility.Collapsed:Visibility.Visible;
                help.Visibility=!filtering && Category=="背景"?Visibility.Collapsed:Visibility.Visible;
                preview.Visibility=!filtering&&Category=="背景"?Visibility.Visible:Visibility.Collapsed;
                ScrollToStart();
            }
            foreach(var item in MenuItems)
            {
                var b=Btn(item.title,()=>{
                    Category=item.title;
                    FindSetting.Clear();
                    Display();
                    app.EnterView(body,0,10);
                });
                b.Tag=item.title;
                b.HorizontalContentAlignment=HorizontalAlignment.Left;
                b.Height=41;b.Padding=new Thickness(9,0,0,0);b.BorderThickness=new Thickness(0);
                var line=new StackPanel{Orientation=Orientation.Horizontal};
                line.Children.Add(new TextBlock{Text=item.glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=16,Width=26,VerticalAlignment=VerticalAlignment.Center});
                line.Children.Add(new TextBlock{Text=item.title});
                var dot=new TextBlock{Text=" •",FontWeight=FontWeights.Bold};
                dot.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
                line.Children.Add(dot);
                var symbol=(TextBlock)line.Children[0];
                b.MouseEnter+=(_,_)=>app.Zoom(symbol,true);
                b.MouseLeave+=(_,_)=>app.Zoom(symbol,false);
                b.Content=line;
                System.Windows.Automation.AutomationProperties.SetName(b,item.title);
                Categories.Add(b);nav.Children.Add(b);
            }
            foreach(var c in settingsFields.SelectMany(Inputs))
            {
                if(c is KeyField keyField)keyField.Changed+=UpdateChanges;
                if(c is TextBox t)t.TextChanged+=(_,_)=>UpdateChanges();
                if(c is ComboBox b)b.SelectionChanged+=(_,_)=>UpdateChanges();
                if(c is CheckBox k){k.Checked+=(_,_)=>UpdateChanges();k.Unchecked+=(_,_)=>UpdateChanges();}
            }
            void Colors(object sender,SelectionChangedEventArgs e)
            {
                if(theme.SelectedIndex<0||color.SelectedIndex<0)return;
                app.ApplyTheme(new Options{
                    AppearanceMode=new[]{"system","light","dark"}[theme.SelectedIndex],
                    AccentColor=new[]{"blue","green","purple","orange","pink","system"}[color.SelectedIndex]});
                if(app.settingsHost!=null)TitleBar(app.settingsHost);
            }
            theme.SelectionChanged+=Colors;color.SelectionChanged+=Colors;
            Loaded+=(_,_)=>UpdateChanges();
            FindSetting.TextChanged+=(_,_)=>Display();
            PreviewKeyDown+=(_,e)=>{
                if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){FindSetting.Focus();FindSetting.SelectAll();e.Handled=true;}
                if(e.Key==Key.Enter && FindSetting.IsKeyboardFocused)e.Handled=true;
            };
            Display();UpdateChanges();
        }
    }
}
