using System.Windows.Documents;
using System.Windows.Controls.Primitives;

partial class Launcher
{
    // 同じ親の中で、選択項目同士の順序を維持して移動する。
    static bool ShiftRows<T>(IEnumerable<T> siblings, HashSet<T> selected, int delta, Action record) where T : class, IOrdered
    {
        if (delta is not (-1 or 1)) throw new ArgumentOutOfRangeException(nameof(delta));
        var rows = siblings.OrderBy(x => x.Order).ThenBy(x => x is Entry e ? e.Key : (x as Folder)?.Name).ToList();
        bool changed = false;
        for (int i = delta < 0 ? 1 : rows.Count - 2; i >= 0 && i < rows.Count; i -= delta)
        {
            int j = i + delta;
            if (!selected.Contains(rows[i]) || selected.Contains(rows[j])) continue;
            if (!changed) record();
            (rows[i], rows[j]) = (rows[j], rows[i]);
            changed = true;
        }
        if (changed) Renumber(rows);
        return changed;
    }

    static bool InsertRow<T>(IEnumerable<T> siblings, T from, T to, bool after, Action record) where T : class, IOrdered
    {
        var rows = siblings.OrderBy(x => x.Order).ThenBy(x => x is Entry e ? e.Key : (x as Folder)?.Name).ToList();
        int old = rows.IndexOf(from);
        if (old < 0 || from == to || !rows.Contains(to)) return false;
        rows.RemoveAt(old);
        int index = rows.IndexOf(to) + (after ? 1 : 0);
        if (index == old) return false;
        record();
        rows.Insert(index,from);
        Renumber(rows);
        return true;
    }

    sealed class EditorLine : Adorner
    {
        readonly bool after;
        public EditorLine(FrameworkElement row, bool bottom) : base(row)
        {
            after = bottom;
            IsHitTestVisible = false;
        }
        protected override void OnRender(DrawingContext dc)
        {
            var size = AdornedElement.RenderSize;
            var brush = (Brush)((FrameworkElement)AdornedElement).FindResource("Accent");
            dc.DrawRectangle(brush,null,new Rect(0,after ? Math.Max(0,size.Height-3) : 0,size.Width,3));
        }
    }

    static T Ancestor<T>(DependencyObject node) where T:DependencyObject
    {
        while (node is Visual)
        {
            if (node is T match) return match;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    static void BindDrag<T,TRow>(ItemsControl list, Func<TRow,T> item, Func<T,T,bool> allowed,
        Action<T,T,bool> insert, Action commit) where T:class where TRow:FrameworkElement
    {
        Point origin = default;
        T pending = null, active = null;
        TRow marked = null;
        EditorLine line = null;
        AdornerLayer layer = null;
        bool lower = false;
        void Clear()
        {
            if (line != null) layer.Remove(line);
            line = null;
            marked = null;
        }
        list.PreviewMouseLeftButtonDown += (_,e) =>
        {
            pending = null;
            var src = e.OriginalSource as DependencyObject;
            var row = Ancestor<TRow>(src);
            if (list.Tag as string == "Locked" || row == null || e.ClickCount != 1) return;
            if (list is DataGrid ? Ancestor<DataGridRowHeader>(src) == null : Ancestor<Border>(src)?.Name != "Grip") return;
            origin = e.GetPosition(list);
            pending = item(row);
        };
        list.PreviewMouseLeftButtonUp += (_,_) => pending = null;
        list.PreviewMouseMove += (_,e) =>
        {
            if (pending == null || e.LeftButton != MouseButtonState.Pressed) return;
            var delta = e.GetPosition(list) - origin;
            if (Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance) return;
            var source = pending;
            pending = null;
            if (list is DataGrid grid && grid.Items.SortDescriptions.Any()) return;
            commit();
            active = source;
            try
            {
                Mouse.Capture(null);
                DragDrop.DoDragDrop(list,new DataObject("QoLster.EditorRow","move"),DragDropEffects.Move);
            }
            finally { active=null; Clear(); }
        };
        list.AllowDrop = true;
        list.PreviewDragLeave += (_,_)=>Clear();
        void Handle(DragEventArgs e,bool drop)
        {
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            var row = Ancestor<TRow>(e.OriginalSource as DependencyObject);
            var dest = row == null ? null : item(row);
            if (active == null || dest == null || active == dest || !allowed(active,dest))
            {
                Clear();
                return;
            }
            bool after = e.GetPosition(row).Y > row.ActualHeight/2;
            e.Effects = DragDropEffects.Move;
            if (drop)
            {
                Clear();
                insert(active,dest,after);
            }
            else if (row != marked || after != lower)
            {
                Clear();
                layer = AdornerLayer.GetAdornerLayer(row);
                if (layer == null) return;
                marked = row;
                lower = after;
                line = new EditorLine(row,after);
                layer.Add(line);
            }
        }
        list.PreviewDragEnter += (_,e)=>Handle(e,false);
        list.PreviewDragOver += (_,e)=>Handle(e,false);
        list.PreviewDrop += (_,e)=>Handle(e,true);
    }
}
