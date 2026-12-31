// 1つの ListView の選択・キー操作・ドロップ先を維持し、同じグループのタイルだけを横に並べる。
public sealed class LauncherPanel : System.Windows.Controls.Panel
{
    protected override Size MeasureOverride(Size size) => LayoutRows(size.Width,false);
    protected override Size ArrangeOverride(Size size)
    {
        LayoutRows(size.Width,true);
        return size;
    }
    Size LayoutRows(double available,bool arrange)
    {
        double width = double.IsFinite(available) ? Math.Max(1,available) : 600;
        double y=0, lineHeight=0, x=0;
        string group=null;
        foreach (ListViewItem item in InternalChildren)
        {
            var row = (Row)item.Tag;
            bool tile = item is TileItem;
            double indent = tile ? Math.Min(width*.4,row.Depth*22) : 0;
            double space = width-indent;
            int columns = tile ? Math.Max(1,(int)(space/Math.Max(106,item.FontSize*7.4))) : 1;
            double w = space/columns;
            if (!tile || group!=row.Parent || x+w>space+.01)
            {
                y+=lineHeight;
                x=lineHeight=0;
            }
            if (!arrange) item.Measure(new Size(w,double.PositiveInfinity));
            double h=item.DesiredSize.Height;
            if (arrange) item.Arrange(new Rect(indent+x,y,w,h));
            if (tile)
            {
                group=row.Parent;
                x+=w;
                lineHeight=Math.Max(lineHeight,h);
            }
            else { group=null; y+=h; }
        }
        return new Size(width,y+lineHeight);
    }
}
sealed class TileItem : ListViewItem { }

partial class Launcher
{
    ItemsPanelTemplate defaultLayout;
    readonly ItemsPanelTemplate tileLayout = new(new FrameworkElementFactory(typeof(LauncherPanel)));
    static readonly (string Name,string Hex)[] LabelPalette =
    [
        ("なし",""),("青","#3182EA"),("緑","#18A577"),("オレンジ","#F59B27"),
        ("赤","#E65454"),("紫","#9359E8"),("ピンク","#DE5596"),("水色","#19ADBF"),
        ("黄","#F2CD32"),("黄緑","#89C534"),("ミント","#52D6B3"),("紺","#344B94"),
        ("ラベンダー","#B59AF5"),("茶","#A66B45"),("グレー","#8793A3")
    ];
    static bool ValidLabel(string value) =>
        value is { Length:7 } && value[0]=='#' && value.Skip(1).All(Uri.IsHexDigit);

    sealed record ColorOwner(IntPtr Handle) : System.Windows.Forms.IWin32Window;

    static Action<Folder> GroupLook(Form f,Folder group)
    {
        var view = f.Choice("表示形式",["リスト","アイコン"],group?.IconView==true ? 1 : 0);
        string initial=ValidLabel(group?.LabelColor) ? group.LabelColor.ToUpperInvariant() : "";
        int index=Array.FindIndex(LabelPalette,p=>p.Hex==initial);
        int customIndex=LabelPalette.Length;
        string custom=initial=="" ? LabelPalette[1].Hex : initial;
        var color=f.Choice("カラーラベル",[..LabelPalette.Select(p=>p.Name),"カスタム"],index<0 ? customIndex : index);
        string Selected() => color.SelectedIndex==customIndex ? custom : LabelPalette[Math.Max(0,color.SelectedIndex)].Hex;
        var swatch=new Border { Height=12,CornerRadius=new CornerRadius(3),Margin=new Thickness(2,3,2,6) };
        void PaintLabel()
        {
            string value=Selected();
            swatch.Background=value=="" ? Brushes.Transparent : new SolidColorBrush(Hex(value));
            swatch.ToolTip=value=="" ? null : value;
        }
        color.SelectionChanged+=(_,_)=>PaintLabel();
        f.ActionButton("色を選択…",()=>{
            var rgb=Hex(Selected()=="" ? custom : Selected());
            using var dialog=new System.Windows.Forms.ColorDialog {
                FullOpen=true,AnyColor=true,Color=System.Drawing.Color.FromArgb(rgb.R,rgb.G,rgb.B)
            };
            var owner=new ColorOwner(new WindowInteropHelper(Window.GetWindow(f)).Handle);
            if (dialog.ShowDialog(owner)!=System.Windows.Forms.DialogResult.OK) return;
            var c=dialog.Color;
            custom=$"#{c.R:X2}{c.G:X2}{c.B:X2}";
            color.SelectedIndex=customIndex;
            PaintLabel();
        });
        PaintLabel();
        f.body.Children.Add(swatch);
        return g=>{ g.IconView=view.SelectedIndex==1; g.LabelColor=Selected(); };
    }

    static void AddLabel(DockPanel panel,Folder group)
    {
        if (ValidLabel(group.LabelColor))
            Attach(panel,new Border { Width=4,Height=19,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center,Background=new SolidColorBrush(Hex(group.LabelColor)) },Dock.Left);
    }
}
