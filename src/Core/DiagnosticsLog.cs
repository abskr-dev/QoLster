using System.Globalization;
using System.Text.RegularExpressions;

internal static class DiagnosticsLog
{
    internal enum Event { Start, Exit, Error, Rendering, Background, UpdateCheck, UpdateApply,
        UpdateFailure, Updated, Restored, SettingsRecovered, Enabled }
    static readonly object Gate = new();
    static string folder;
    static bool active;
    static DateTime cleaned;
    static readonly Regex Safe = new(@"^\d{2}:\d{2}:\d{2} " + ReleaseVersion.Pattern + @" (?:"
        + string.Join("|", Enum.GetNames<Event>()) + @")(?: 0x[0-9A-F]{8})?$");

    public static void Configure(bool enabled, string root = null)
    {
        lock (Gate)
        {
            active = enabled;
            folder = Path.Combine(root ?? Directory.GetCurrentDirectory(), "logs");
            try
            {
                cleaned = DateTime.UtcNow.Date;
                if (!Directory.Exists(folder)) return;
                foreach (var path in Directory.EnumerateFiles(folder, "events-????????.log"))
                    if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path)[7..], "yyyyMMdd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && day < DateTime.UtcNow.Date.AddDays(-6))
                        File.Delete(path);
            }
            catch (Exception) { /* Diagnostics must never prevent startup. */ }
        }
    }

    static string PathFor(DateTime day) => Path.Combine(folder, "events-" + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log");
    public static void Write(Event kind, Exception error = null)
    {
        lock (Gate)
        {
            if (!active) return;
            try
            {
                var now = DateTime.UtcNow;
                if (now.Date != cleaned) Configure(active, Path.GetDirectoryName(folder));
                Directory.CreateDirectory(folder);
                var path = PathFor(now);
                if (File.Exists(path) && new FileInfo(path).Length >= 512 * 1024) return;
                var code = error == null ? "" : $" 0x{error.HResult:X8}";
                File.AppendAllText(path, now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                    + $" {ProductInfo.Version} {kind}{code}\n");
            }
            catch (Exception) { /* A locked or full disk must not break normal operation. */ }
        }
    }

    public static string Report()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine($"Version {ProductInfo.Version} / Windows {Environment.OSVersion.Version} / .NET {Environment.Version} / UTC");
        lock (Gate)
        {
            for (int i = 6; i >= 0; i--)
            {
                var day = DateTime.UtcNow.Date.AddDays(-i);
                var path = PathFor(day);
                if (!File.Exists(path) || new FileInfo(path).Length > 513 * 1024) continue;
                foreach (var line in File.ReadLines(path))
                    if (Safe.IsMatch(line)) report.AppendLine(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " " + line);
            }
        }
        return report.ToString();
    }
}
