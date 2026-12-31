using System.Globalization;
using System.Resources;

partial class Launcher
{
    static readonly ResourceManager Strings = new("QoLster.src.Resources.Strings", typeof(Launcher).Assembly);
    internal static string Translate(string key, CultureInfo culture = null) =>
        Strings.GetString(key, culture ?? CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException(key);

    static bool Welcome(Window owner = null, string home = null, Options initial = null, Action<bool> startupChoice = null)
    {
        home ??= HomeDir;
        bool first = owner == null;
        initial ??= new Options();
        LoadTheme();
        if (first) ApplyPalette(initial);
        var dialog = new Window {
            Owner = owner, Title = ProductInfo.Name, Width = Math.Min(570, SystemParameters.WorkArea.Width),
            MinWidth = 360, MinHeight = 300, UseLayoutRounding = true,
            Height = Math.Min(first ? 590 : 460, SystemParameters.WorkArea.Height * .95),
            WindowStartupLocation = first ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            FontFamily = new FontFamily("Yu Gothic UI, Segoe UI"), FontSize = 14
        };
        Skin(dialog);
        var layout = new DockPanel { Margin = new Thickness(20,16,20,16) };
        var header = new DockPanel { Margin = new Thickness(0,0,0,10) };
        Attach(layout, header, Dock.Top);
        var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,12,0,0) };
        Attach(layout, footer, Dock.Bottom);
        var body = new StackPanel();
        layout.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        dialog.Content = layout;
        var language = new ComboBox { ItemsSource = new[] { "日本語", "English" },
            SelectedIndex = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en" ? 1 : 0,
            HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 110, Height = 32, Padding = new Thickness(6) };
        Attach(header, language, Dock.Right);
        TextBlock Label(int size = 13, bool bold = false)
        {
            var label = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
            label.SetResourceReference(TextBlock.ForegroundProperty, bold ? "Ink" : "Muted");
            return label;
        }
        var heading = Label(21, true);
        header.Children.Add(heading);
        var intro = Label();
        body.Children.Add(intro);
        bool user = DataLocation.PerUser(home);
        var ctrl = new CheckBox { Content = "Ctrl", IsChecked = true };
        var shift = new CheckBox { Content = "Shift" };
        var alt = new CheckBox { Content = "Alt" };
        var key = new ComboBox { ItemsSource = HotkeyKeys, SelectedIndex = 0, MinWidth = 92, Height = 32 };
        var shortcut = new WrapPanel();
        foreach (var control in new Control[] { ctrl, shift, alt, key })
        {
            control.Margin = new Thickness(0,5,14,5);
            control.VerticalAlignment = VerticalAlignment.Center;
            shortcut.Children.Add(control);
        }
        var startup = new CheckBox { Margin = new Thickness(0,10,0,0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        startup.SetResourceReference(StyleProperty, "MotionSwitch");
        var shortcutTitle = Label(14, true);
        if (first)
        {
            var controls = new StackPanel();
            controls.Children.Add(shortcutTitle);
            controls.Children.Add(shortcut);
            var divider = new Border { Height = 1, Margin = new Thickness(0,5,0,0) };
            divider.SetResourceReference(Border.BackgroundProperty, "Line");
            controls.Children.Add(divider);
            controls.Children.Add(startup);
            var card = Panel(controls);
            card.Margin = new Thickness(0,12,0,0);
            card.Padding = new Thickness(14,10,14,12);
            body.Children.Add(card);
        }
        var storage = Label(16, true);
        storage.Margin = new Thickness(0,14,0,2);
        body.Children.Add(storage);
        (RadioButton Radio, TextBlock Title) Choice(bool value, string path)
        {
            var title = Label(14, true);
            var folder = Label();
            folder.Text = path;
            folder.Margin = new Thickness(0,3,0,0);
            var radio = new RadioButton { Content = new StackPanel { Children = { title, folder } },
                Margin = new Thickness(0,6,0,0), GroupName = "location", IsChecked = user == value };
            radio.SetResourceReference(StyleProperty, "StorageChoice");
            radio.Checked += (_,_) => user = value;
            body.Children.Add(radio);
            return (radio, title);
        }
        var portable = Choice(false, home);
        var standard = Choice(true, DataLocation.UserFolder);
        var note = Label();
        note.Margin = new Thickness(0,10,0,0);
        body.Children.Add(note);
        var privacy = Btn("", () => OpenManual("プライバシー"));
        privacy.HorizontalAlignment = HorizontalAlignment.Left;
        privacy.Margin = new Thickness(0,8,0,0);
        privacy.SetResourceReference(StyleProperty, "Tool");
        privacy.Width = double.NaN;
        privacy.Height = 32;
        privacy.Padding = new Thickness(6,0,6,0);
        privacy.SetResourceReference(ForegroundProperty, "Accent");
        body.Children.Add(privacy);
        string T(string name) => Translate(name, CultureInfo.GetCultureInfo(language.SelectedIndex == 1 ? "en" : "ja"));
        var cancel = new Button { IsCancel = true };
        var apply = Btn("", () => {
            if (first)
            {
                initial.HotkeyCtrl = ctrl.IsChecked == true;
                initial.HotkeyShift = shift.IsChecked == true;
                initial.HotkeyAlt = alt.IsChecked == true;
                initial.HotkeyKey = (string)key.SelectedItem;
                if (!initial.HotkeyCtrl && !initial.HotkeyAlt && !initial.HotkeyShift)
                {
                    MessageBox.Show(dialog, T("Modifier"), ProductInfo.Name);
                    return;
                }
                if (KeyBindings.Conflict(initial) != null)
                {
                    MessageBox.Show(dialog, string.Format(T("KeyInUse"), KeyBindings.Global(initial)), ProductInfo.Name);
                    return;
                }
                initial.Check();
                startupChoice?.Invoke(startup.IsChecked == true);
            }
            DataLocation.Select(home, user);
            if (!first) MessageBox.Show(dialog, T("Saved"), ProductInfo.Name);
            dialog.DialogResult = true;
        });
        apply.SetResourceReference(StyleProperty, "Primary");
        foreach (var button in new[] { cancel, apply })
        {
            button.Margin = new Thickness(6,3,0,0);
            button.MinWidth = 96;
            footer.Children.Add(button);
        }
        void Draw()
        {
            System.Windows.Automation.AutomationProperties.SetName(language, T("Language"));
            heading.Text = T(first ? "Welcome" : "Guide");
            intro.Text = T(first ? "NextApps" : "Switch");
            shortcutTitle.Text = T("Shortcut");
            System.Windows.Automation.AutomationProperties.SetName(key, shortcutTitle.Text);
            startup.Content = T("Startup");
            storage.Text = T("Storage");
            portable.Title.Text = T("Portable");
            standard.Title.Text = T("User");
            System.Windows.Automation.AutomationProperties.SetName(portable.Radio, portable.Title.Text + " " + home);
            System.Windows.Automation.AutomationProperties.SetName(standard.Radio, standard.Title.Text + " " + DataLocation.UserFolder);
            note.Text = T("Note");
            privacy.Content = T("Privacy");
            cancel.Content = T("Cancel");
            apply.Content = T(first ? "Start" : "Apply");
        }
        language.SelectionChanged += (_,_) => Draw();
        Draw();
        return dialog.ShowDialog() == true;
    }
}
