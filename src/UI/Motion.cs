using System.Windows.Media.Animation;

partial class Launcher
{
    bool Motion => opt.Animate && SystemParameters.ClientAreaAnimation;
    int MotionMs => opt.AnimationSpeed switch { "fast" => 80, "slow" => 300, _ => 150 };
    DoubleAnimation Tween(double from, double to) => new(from, to, TimeSpan.FromMilliseconds(MotionMs))
    {
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
    };

    void EnterView(FrameworkElement view, double x, double y)
    {
        if (!Motion) return;
        var shift = new TranslateTransform();
        view.RenderTransform = shift;
        view.BeginAnimation(OpacityProperty, Tween(.32, 1));
        shift.BeginAnimation(TranslateTransform.XProperty, Tween(x, 0));
        shift.BeginAnimation(TranslateTransform.YProperty, Tween(y, 0));
    }

    void PressButton(object sender, MouseButtonEventArgs e)
    {
        if (!Motion) return;
        DependencyObject source=e.OriginalSource as DependencyObject;
        while(source is Visual && source is not Button)
            source=VisualTreeHelper.GetParent(source);
        if ((source as Button ?? e.Source as Button) is not Button button || button.RenderTransform.HasAnimatedProperties) return;
        var scale = new ScaleTransform();
        button.RenderTransformOrigin = new Point(.5, .5);
        button.RenderTransform = scale;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(.97, 1));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(.97, 1));
    }

    void SwitchStyle(CheckBox check)
    {
        check.SetResourceReference(StyleProperty, "MotionSwitch");
        void Changed(object sender, RoutedEventArgs args)
        {
            if (Motion && check.Template?.FindName("knob", check) is Border knob)
            {
                var slide = new TranslateTransform();
                knob.RenderTransform = slide;
                slide.BeginAnimation(TranslateTransform.XProperty, Tween(check.IsChecked == true ? -16 : 16, 0));
            }
        }
        check.Checked += Changed;
        check.Unchecked += Changed;
    }

    void Zoom(FrameworkElement icon, bool over)
    {
        if (icon == null) return;
        var scale = icon.RenderTransform as ScaleTransform ?? new ScaleTransform();
        icon.RenderTransformOrigin = new Point(.5,.5);
        icon.RenderTransform = scale;
        double from = scale.ScaleX;
        double to = Motion && over ? 1.13 : 1;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        scale.ScaleX = scale.ScaleY = to;
        if (Motion)
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(from, to));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(from, to));
        }
    }

    ContextMenu MotionMenu()
    {
        var menu = new ContextMenu();
        menu.Opened += (_, _) => EnterView(menu, 0, -5);
        return menu;
    }

    void Saved()
    {
        if (!Motion) return;
        string prior = status.Text;
        status.Text = "✓ 保存しました";
        EnterView(status, 0, 5);
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(950) };
        timeout.Tick += (_, _) =>
        {
            timeout.Stop();
            if (status.Text == "✓ 保存しました") status.Text = prior;
        };
        timeout.Start();
    }

    ListViewItem previousHighlight;
    void Highlight(ListViewItem item)
    {
        if (item == null || !item.IsLoaded || !Motion) return;
        var old = previousHighlight;
        previousHighlight = item;
        if (old == null || old == item || !old.IsLoaded || !old.IsDescendantOf(list) ||
            item.Template?.FindName("b", item) is not Border background) return;
        var y = old.TranslatePoint(new Point(), item).Y;
        if (Math.Abs(y) > item.ActualHeight * 3) return;
        var offset = new TranslateTransform();
        background.RenderTransform = offset;
        offset.BeginAnimation(TranslateTransform.YProperty, Tween(y, 0));
    }

    void RowEffects(ListViewItem li, Image icon, Row row)
    {
        li.MouseEnter += (_, _) =>
        {
            Highlight(li);
            if (row.Item != null) Zoom(icon, true);
        };
        li.MouseLeave += (_, _) => { if (row.Item != null) Zoom(icon, false); };
        li.Selected += (_, _) => Highlight(li);
    }

    // 行の配置は先に確定し、見えている行の中身だけを動かす。
    Dictionary<string, (double Y, bool Open)> OldPositions()
    {
        if (!Motion || !list.IsVisible || list.Items.Count == 0) return null;
        var positions = new Dictionary<string, (double, bool)>();
        foreach (ListViewItem li in list.Items)
            if (li.IsLoaded && li.IsDescendantOf(list) && li.Tag is Row row)
                positions[row.Id] = (li.TranslatePoint(new Point(), list).Y, row.Open);
        return positions;
    }

    int renderVersion;
    void AnimateRows(Dictionary<string, (double Y, bool Open)> positions)
    {
        int version = ++renderVersion;
        if (positions == null) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (version != renderVersion || !Motion || !list.IsVisible) return;
            foreach (ListViewItem li in list.Items)
            {
                if (!li.IsLoaded || !li.IsDescendantOf(list) || li.Tag is not Row row || li.Content is not DockPanel content) continue;
                var y = li.TranslatePoint(new Point(), list).Y;
                if (y < -li.ActualHeight || y > list.ActualHeight) continue;
                if (!positions.TryGetValue(row.Id, out var old))
                {
                    content.BeginAnimation(OpacityProperty, Tween(.25, 1));
                    continue;
                }
                if (row.Group != null && row.Open != old.Open && content.Children.OfType<Border>().FirstOrDefault(b => b.Child is System.Windows.Shapes.Path) is Border arrow)
                {
                    var spin = new RotateTransform();
                    arrow.RenderTransformOrigin = new Point(.5,.5);
                    arrow.RenderTransform = spin;
                    spin.BeginAnimation(RotateTransform.AngleProperty, Tween(row.Open ? -90 : 90, 0));
                }
                double distance = Math.Clamp(old.Y - y, -32, 32);
                if (Math.Abs(distance) < 1) continue;
                var slide = new TranslateTransform();
                content.RenderTransform = slide;
                slide.BeginAnimation(TranslateTransform.YProperty, Tween(distance, 0));
            }
        }, DispatcherPriority.Loaded);
    }
}


