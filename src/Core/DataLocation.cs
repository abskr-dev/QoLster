internal static class DataLocation
{
    const string Marker = "storage.mode";
    public static string UserFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QoLster", "Data");

    public static bool IsNew(string home) =>
        !SettingsFile.HasBackup(home) && !new[] { Marker, "links.yaml", "settings.yaml", UsageHistory.FileName, "icons", "local" }
            .Any(name => Path.Exists(Path.Combine(home, name)));

    public static bool PerUser(string home) => Store.Raw(Path.Combine(home, Marker))?.Trim() switch
    {
        null or "portable" => false,
        "user" => true,
        _ => throw new InvalidDataException("storage.mode の内容を確認してください。")
    };

    public static string Resolve(string home) => PerUser(home) ? UserFolder : home;

    public static void Select(string home, bool perUser)
    {
        string file = Path.Combine(home, Marker);
        // Resolve and create the data directory only on startup.
        string temp = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, perUser ? "user" : "portable");
            File.Move(temp, file, true);
        }
        finally { File.Delete(temp); }
    }
}
