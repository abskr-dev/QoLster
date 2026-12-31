using System.Reflection;

// Public labels follow the project metadata. Keep storage and update IDs stable.
internal static class ProductInfo
{
    private static readonly Assembly App = typeof(ProductInfo).Assembly;
    public static readonly string Name = App.GetCustomAttribute<AssemblyProductAttribute>().Product;
    public static readonly ReleaseVersion Version = ReleaseVersion.Parse(
        App.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion.Split('+')[0]);
    public static string ExplorerLabel => Name + "に登録";
    public static string ExplorerOption => $"エクスプローラーの右クリックに「{ExplorerLabel}」を表示";
    public const string DocsPrefix = "QoLster.Docs.";
}
