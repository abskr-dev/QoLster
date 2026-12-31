internal static class KeyBindings
{
    public static readonly (string Id, string Label, string Default)[] Actions =
    {
        ("edit", "選択項目の編集", "F2"),
        ("admin", "管理者として実行", "Ctrl+Enter"),
        ("refresh", "アイコン・リンク先を再確認", "F5"),
        ("group", "新規グループ", "Ctrl+G"),
        ("editor", "一覧編集", "Ctrl+Shift+E"),
        ("preferences", "設定を開く", "Ctrl+Shift+S"),
        ("reload", "リンクの再読込", "Ctrl+Shift+R"),
        ("help", "ヘルプ", "F1"),
        ("quit", "アプリの終了", "Ctrl+Q")
    };
    public static string Global(Options o) =>
        (o.HotkeyCtrl ? "Ctrl+" : "") + (o.HotkeyAlt ? "Alt+" : "") +
        (o.HotkeyShift ? "Shift+" : "") + o.HotkeyKey;

    public static void SetGlobal(Options o, string gesture)
    {
        var parts = gesture.Split('+');
        o.HotkeyCtrl = parts.Contains("Ctrl");
        o.HotkeyAlt = parts.Contains("Alt");
        o.HotkeyShift = parts.Contains("Shift");
        o.HotkeyKey = parts[^1];
    }

    static bool Allowed(string key) =>
        Regex.IsMatch(key ?? "", @"^(Ctrl\+)?(Alt\+)?(Shift\+)?F([1-9]|1[0-2])$") ||
        (Regex.IsMatch(key ?? "", @"^(Ctrl\+(Alt\+)?|Alt\+)(Shift\+)?([A-Z0-9]|Space|Enter)$") &&
         key is not ("Ctrl+A" or "Ctrl+C" or "Ctrl+V" or "Ctrl+X" or "Ctrl+Z" or "Ctrl+Y" or "Alt+Space"));

    public static string Get(Options o, string id) =>
        o.Shortcuts.TryGetValue(id, out var value) ? value : Actions.First(a => a.Id == id).Default;

    public static string Gesture(Key key, ModifierKeys mods) =>
        (mods.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") +
        (mods.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") +
        (mods.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") +
        (key == Key.Enter ? "Enter" : key is >= Key.D0 and <= Key.D9 ? ((int)key - (int)Key.D0).ToString() : key.ToString());

    public static bool Accepts(string gesture, bool global) => global
        ? Regex.IsMatch(gesture, @"^(?=.+\+)(Ctrl\+)?(Alt\+)?(Shift\+)?(Space|[A-Z0-9])$")
        : Allowed(gesture) && gesture != "Alt+F4";

    // 呼び出しキーと同じキーを使うメイン操作。なければ null。
    public static string Conflict(Options o) =>
        Actions.FirstOrDefault(a => Get(o, a.Id) == Global(o)).Label;

    public static void Check(Options o, bool validateGlobal = false)
    {
        if (o.Shortcuts == null || o.Shortcuts.Keys.Any(id => !Actions.Any(a => a.Id == id)))
            throw new InvalidDataException("キーバインドの操作名を確認してください。");
        var assigned = new Dictionary<string, string>();
        foreach (var action in Actions)
        {
            string key = Get(o, action.Id);
            if (!Accepts(key, false)) throw new InvalidDataException(action.Label + "のキーが無効です。");
            if (!assigned.TryAdd(key, action.Label))
                throw new InvalidDataException($"{key} が「{assigned[key]}」と「{action.Label}」で重複しています。");
            if ((validateGlobal || o.Shortcuts.Count != 0) && key == Global(o))
                throw new InvalidDataException($"{key} は呼び出しキーと重複しています。");
        }
    }
}

partial class Launcher
{
    sealed class KeyField : Button
    {
        readonly Launcher owner;
        readonly bool global;
        public string Gesture { get; private set; }
        public event Action Changed;

        public KeyField(Launcher owner, bool global, string gesture)
        {
            this.owner = owner;
            this.global = global;
            Height = 34;
            SetResourceReference(StyleProperty, typeof(Button));
            Set(gesture);
            Click += (_, _) =>
            {
                Focus();
                owner.StopCapture();
                owner.listening = this;
                if (!owner.testing) UnregisterHotKey(owner.handle, 1);
                SetResourceReference(StyleProperty, "Primary");
                Content = "キーを押してください…";
            };
            LostKeyboardFocus += (_, _) => { if (owner.listening == this) owner.StopCapture(); };
            Unloaded += (_, _) => { if (owner.listening == this) owner.StopCapture(); };
        }

        public void Set(string gesture)
        {
            Gesture = gesture;
            Content = gesture;
            Changed?.Invoke();
        }

        public void Receive(Key key, ModifierKeys mods)
        {
            if (key == Key.Escape) { owner.StopCapture(); return; }
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift)
                return;
            var gesture = KeyBindings.Gesture(key, mods);
            if (mods.HasFlag(ModifierKeys.Windows) || !KeyBindings.Accepts(gesture, global))
            {
                Content = "別のキーを押してください";
                return;
            }
            owner.StopCapture();
            Set(gesture);
        }
    }

    KeyField listening;
    void StopCapture()
    {
        if (listening == null) return;
        listening.SetResourceReference(StyleProperty, typeof(Button));
        listening.Content = listening.Gesture;
        listening = null;
        // 入力を中断しないよう、変更前のキーに戻せないことは設定画面内の警告で示す。
        BindKey(notify: false);
    }

    Action updateKeyLabels;
    string Shortcut(string id) => KeyBindings.Get(opt, id);

    bool RunShortcut(Key k, ModifierKeys mods)
    {
        if ((mods & ModifierKeys.Windows) != 0) return false;
        var key = KeyBindings.Gesture(k, mods);
        switch (KeyBindings.Actions.FirstOrDefault(a => Shortcut(a.Id) == key).Id)
        {
            case "edit": EditCurrent(); break;
            case "admin": if (Current?.Item is Entry item) Launch(item, true); break;
            case "refresh": Refresh(); break;
            case "group": Group(null); break;
            case "editor": EditAll(); break;
            case "preferences": Preferences(); break;
            case "reload": Reload(); break;
            case "help": Help(); break;
            case "quit": Quit(); break;
            default: return false;
        }
        return true;
    }
}
