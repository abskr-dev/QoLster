using System;
using System.Globalization;
using System.Text.RegularExpressions;

// Supported subset of SemVer. Numeric prerelease counters sort numerically.
internal sealed record ReleaseVersion(Version Core, int Stage, int Number) : IComparable<ReleaseVersion>
{
    public const string Pattern = @"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-(?:beta|rc)\.[1-9][0-9]*)?";
    public bool Stable => Stage == 2;
    public bool CanUpdateFrom(ReleaseVersion installed) =>
        CompareTo(installed) > 0 && (Stable || !installed.Stable);

    public static bool TryParse(string text, out ReleaseVersion value)
    {
        value = null;
        if (text == null || text.Length > 64 || !Regex.IsMatch(text, @"\A" + Pattern + @"\z")) return false;
        var parts = text.Split('-');
        if (!Version.TryParse(parts[0], out var core)) return false;
        int number = 0;
        if (parts.Length == 2 && !int.TryParse(parts[1].Split('.')[1], NumberStyles.None, CultureInfo.InvariantCulture, out number)) return false;
        value = new(core, parts.Length == 1 ? 2 : parts[1].StartsWith("rc.", StringComparison.Ordinal) ? 1 : 0, number);
        return true;
    }
    public static ReleaseVersion Parse(string text) => TryParse(text, out var value)
        ? value : throw new FormatException("バージョンの形式を確認してください。");

    public int CompareTo(ReleaseVersion other)
    {
        if (other == null) return 1;
        int order = Core.CompareTo(other.Core);
        if (order == 0) order = Stage.CompareTo(other.Stage);
        return order == 0 ? Number.CompareTo(other.Number) : order;
    }
    public override string ToString() => Stable ? Core.ToString(3) :
        FormattableString.Invariant($"{Core}-{(Stage == 0 ? "beta" : "rc")}.{Number}");
}
