global using System;
global using System.Linq;
global using System.Collections.Generic;
global using System.IO;
global using System.Threading.Tasks;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using System.Diagnostics;
global using System.Text.RegularExpressions;
global using F = System.Windows.Forms;
global using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using System.Text.Json;

public class Symbol
{
    public string Mode { get; set; } = "auto"; public string Source
    {
        get; set;
    }
}
public interface IOrdered
{
    int Order { get; set; }
}
public class Entry : IOrdered
{
    public string Id { get; set; } = "item_" + Guid.NewGuid().ToString("N");
    public string Key { get; set; } = "";
    public string Keyword { get; set; } = "";
    public string Target { get; set; } = "";
    public string GroupId
    {
        get; set;
    }
    public int Order
    {
        get; set;
    }
    public Symbol Icon { get; set; } = new();
}
public class Folder : IOrdered
{
    public string Id { get; set; } = "group_" + Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string ParentId
    {
        get; set;
    }
    public int Order
    {
        get; set;
    }
    public bool IconView { get; set; }
    public string LabelColor { get; set; } = "";
    public bool Expanded { get; set; } = true;
}
public class Usage
{
    public int Count { get; set; }
    public long Last { get; set; }
}
public class Arg
{
    public string Kind { get; set; } = "literal"; public string Value { get; set; } = "";
}
public class CommandSpec
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Executable { get; set; } = "";
    public List<Arg> Arguments { get; set; } = new();
    public List<string> TargetTypes { get; set; } = new();
    public bool Enabled { get; set; } = true;
    public override string ToString() => Name;
}
public class Options
{
    [YamlIgnore] public bool Diagnostics { get; set; }
    [YamlMember(DefaultValuesHandling = DefaultValuesHandling.OmitEmptyCollections)]
    public Dictionary<string, string> Shortcuts { get; set; } = new();
    public string Geometry { get; set; } = "480x320";
    public string EditorGeometry { get; set; } = "1280x720";
    public string UpdateFolder { get; set; } = "";
    public bool AutoCheckUpdates { get; set; } = true;
    public int UpdateBackups { get; set; } = 3;
    public bool KeepOnTop { get; set; } = true;
    public string BackgroundPath { get; set; } = "";
    public int BackgroundOpacity { get; set; } = 25;
    public string AppearanceMode { get; set; } = "system";
    public bool PrefixSearch
    {
        get; set;
    }
    public bool IncludeGroupNamesInSearch { get; set; }
    public bool CaseSensitiveSearch { get; set; } = true;
    public bool ScanLocal { get; set; } = true;
    public bool AllowFavicons
    {
        get; set;
    }
    public bool AllowWebTitles
    {
        get; set;
    }
    public bool ShowRunning { get; set; } = true;
    public string RunningAction { get; set; } = "focus";
    public double BackgroundSpeed { get; set; } = 1;
    public int BackgroundBlur { get; set; }
    public bool RandomBackground { get; set; }
    public bool ShowTips { get; set; } = true;
    public int FontSize { get; set; } = 10;
    public string AccentColor { get; set; } = "blue"; // blue / green / purple / orange / pink / system
    public bool ShowTitleBar
    {
        get; set;
    }
    public string AnimationSpeed { get; set; } = "fast";
    public bool Animate { get; set; } = true;
    public string RowSpacing { get; set; } = "narrow"; // tight / narrow / normal / wide
    public bool LockMainOrder { get; set; } = true;
    public string SortMode { get; set; } = "manual"; // manual / name / frequent / recent
    public string DisplayDevice { get; set; } = "";
    public string WindowPosition { get; set; } = "center";
    public bool RememberPosition { get; set; } = true;
    public bool RememberSize { get; set; }
    public bool PreserveGroupExpansion { get; set; } = true;
    public bool HotkeyCtrl { get; set; } = true;
    public bool HotkeyShift
    {
        get; set;
    }
    public bool HotkeyAlt
    {
        get; set;
    }
    public string HotkeyKey { get; set; } = "Space";
    public List<CommandSpec> ExternalCommands { get; set; } = new();
    // 形が違う値は初期サイズで開けるが、空欄と桁あふれは起動できなくなる。
    static bool BadGeometry(string value) => value == null ||
        Regex.Match(value, @"^(\d+)x(\d+)([+-]\d+)?([+-]\d+)?").Groups.Cast<Group>().Skip(1)
            .Any(g => g.Success && !int.TryParse(g.Value, out _));
    public void Check()
    {
        KeyBindings.Check(this);
        if (BadGeometry(Geometry) || BadGeometry(EditorGeometry) || AccentColor == null)
            throw new InvalidDataException("画面サイズ（geometry、editor_geometry）またはアクセントカラー（accent_color）を確認してください。");
        if (FontSize < 8 || FontSize > 24 || !(HotkeyCtrl || HotkeyShift || HotkeyAlt) || HotkeyKey == null || !Regex.IsMatch(HotkeyKey, @"^(Space|[A-Z0-9])$"))
            throw new InvalidDataException("文字サイズまたはホットキーを確認してください。");
        if (ExternalCommands == null || ExternalCommands.Count > 10 ||
            ExternalCommands.Any(c => c == null || string.IsNullOrWhiteSpace(c.Executable) ||
                string.IsNullOrWhiteSpace(c.Name) || c.TargetTypes == null || c.TargetTypes.Count == 0) ||
            ExternalCommands.Select(c => c.Name.ToUpperInvariant()).Distinct().Count() != ExternalCommands.Count)
            throw new InvalidDataException("コマンドの名前・実行先・対象・件数を確認してください。");
    }
}
public class Catalog
{
    public int Version { get; set; } = 4;
    public List<Entry> Items { get; set; } = new();
    public List<Folder> Groups { get; set; } = new();
    public void Check()
    {
        if (Version != 4)
            throw new NotSupportedException("未対応のデータ形式です。");
        if (Groups == null || Items == null || Groups.Any(g => g?.Id == null) || Items.Any(i => i == null))
            throw new InvalidDataException("グループまたはリンクの形式が不正です。");
        var ids = new HashSet<string>();
        var names = new HashSet<(string, string, bool)>();
        void Add(string id, string name, string parent, bool group)
        {
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !ids.Add(id))
                throw new InvalidDataException("登録IDが不正です。");
            if (string.IsNullOrWhiteSpace(name) || !names.Add((parent, name.Trim().ToUpperInvariant(), group)))
                throw new InvalidDataException("名称が空欄または重複しています。 " + name);
        }
        var map = new Dictionary<string, Folder>();
        foreach (var g in Groups)
            if (!map.TryAdd(g.Id, g)) throw new InvalidDataException("グループIDが重複しています。");
        foreach (var g in Groups)
        {
            Add(g.Id, g.Name, g.ParentId, true);
            int n = 0;
            for (var id = g.ParentId; id != null; id = map[id].ParentId)
                if (!map.ContainsKey(id) || ++n > Groups.Count)
                    throw new InvalidDataException("グループの親または階層が不正です。");
        }
        foreach (var i in Items)
        {
            Add(i.Id, i.Key, i.GroupId, false);
            if (string.IsNullOrWhiteSpace(i.Target) || i.GroupId != null && !map.ContainsKey(i.GroupId))
                throw new InvalidDataException("リンク先または所属が不正です。 " + i.Key);
            i.Icon ??= new();
            i.Keyword ??= "";
        }
    }
    public string PathOf(string id)
    {
        var parts = new Stack<string>();
        while (id != null)
        {
            var g = Groups.First(x => x.Id == id);
            parts.Push(g.Name);
            id = g.ParentId;
        }
        return string.Join(" / ", parts);
    }
    public bool Inside(string id, string ancestor)
    {
        while (id != null)
        {
            if (id == ancestor)
                return true;
            id = Groups.First(x => x.Id == id).ParentId;
        }
        return false;
    }
    static (long, long) Rank(Options o, Dictionary<string, Usage> used, Entry x) =>
        used == null || !used.TryGetValue(x.Id, out var u) ? (0, 0) : o.SortMode switch { "frequent" => (u.Count, u.Last), "recent" => (u.Last, u.Count), _ => (0, 0) };
    // 検索後に最初に選ぶ項目。キーワードの完全一致、使用履歴、一覧の順で決める。
    public static Entry Best(IEnumerable<Entry> found, Options o, string term, Dictionary<string, Usage> used)
    {
        var cmp = o.CaseSensitiveSearch ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        bool Exact(Entry x) => x.Keyword.Equals(term, cmp) || x.Keyword.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Any(w => w.Equals(term, cmp));
        return found.OrderByDescending(Exact).ThenByDescending(x => Rank(o, used, x)).FirstOrDefault();
    }
    // only を指定すると、その条件に合うリンクだけを、キーワードの先頭一致で探す（@ で場所を開くとき）。
    public IEnumerable<Row> Rows(Options o, string term, HashSet<string> closed, Dictionary<string, Usage> used = null, Func<Entry, bool> only = null)
    {
        var q = term.Trim();
        var cmp = o.CaseSensitiveSearch ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        bool Hit(string s) => o.PrefixSearch ? s.StartsWith(q, cmp) : s.Contains(q, cmp);
        bool Found(Entry x) => only == null ? Hit(x.Keyword) : only(x) && (x.Keyword.StartsWith(q, cmp) || x.Keyword.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Any(w => w.StartsWith(q, cmp)));
        var folders = Groups.ToLookup(x => x.ParentId);
        var links = Items.ToLookup(x => x.GroupId);
        IEnumerable<Row> Walk(string p, int depth, bool all)
        {
            foreach (var g in folders[p].OrderBy(x => o.SortMode == "name" ? 0 : x.Order).ThenBy(x => x.Name))
            {
                bool match = all || only == null && o.IncludeGroupNamesInSearch && Hit(g.Name);
                bool open = q != "" || only != null || !closed.Contains(g.Id);
                var children = open ? Walk(g.Id, depth + 1, match).ToList() : new List<Row>();
                if (match || children.Count > 0)
                    yield return new Row(g, null, depth, open);
                foreach (var child in children)
                    yield return child;
            }
            foreach (var i in links[p].OrderByDescending(x => Rank(o, used, x)).ThenBy(x => o.SortMode == "name" ? 0 : x.Order).ThenBy(x => x.Key))
                if (all || Found(i))
                    yield return new Row(null, i, depth, false);
        }
        return Walk(null, 0, q == "" && only == null);
    }
}
public record Row(Folder Group, Entry Item, int Depth, bool Open)
{
    public string Id => Group?.Id ?? Item.Id;
    public string Parent => Group != null ? Group.ParentId : Item.GroupId;
    public string Name => Group?.Name ?? Item.Key;
    public string Keyword => Item?.Keyword ?? "";
}
public class ChangedOutsideException() : Exception("外部で変更されています。再読込してください。");
public static class Store
{
    public static T Clone<T>(T data) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(data));
    public static T Read<T>(string text) where T : new()
    {
        if (text == null)
            return new T();
        var obj = new DeserializerBuilder().WithNamingConvention(UnderscoredNamingConvention.Instance).WithDuplicateKeyChecking().Build().Deserialize<T>(text);
        if (obj == null)
            throw new InvalidDataException("空のYAMLです。");
        if (obj is Catalog d)
        {
            if (!Regex.IsMatch(text, @"(?m)^(items|groups)\s*:"))
                throw new InvalidDataException("リンクの項目がありません。");
            d.Check();
        }
        if (obj is Options s)
        {
            s.Diagnostics = SettingsFile.Enabled(text);
            s.Check();
        }
        return obj;
    }
    public static string Raw(string file)
    {
        try
        {
            return File.ReadAllText(file);
        }
        catch (FileNotFoundException) { return null; }
    }
    public static string Encode<T>(T data) where T : new()
    {
        var text = new SerializerBuilder().WithNamingConvention(UnderscoredNamingConvention.Instance).WithQuotingNecessaryStrings(true).DisableAliases().Build().Serialize(data);
        if (data is Options options) text = SettingsFile.Encode(options, text);
        Read<T>(text);
        return text;
    }
    public static string Write<T>(string file, T data, string expected, string backup = null, bool protectLinks = false) where T : new()
    {
        var text = Encode(data);
        string tmp = file + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(tmp, text);
            if (Raw(file) != expected)
                throw new ChangedOutsideException();
            if (data is Options && expected == text) return text;
            if ((data is Options || protectLinks) && expected != null)
                File.Replace(tmp, file, backup ?? file + ".previous");
            else File.Move(tmp, file, expected != null);
            if (data is Options || protectLinks) SettingsFile.Remember(file, text, backup);
            return text;
        }
        finally { File.Delete(tmp); }
    }
}





