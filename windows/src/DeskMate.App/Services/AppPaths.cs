using System.IO;

namespace DeskMate.App.Services;

internal static class AppPaths
{
    /// <summary>Photo characters, settings and downloaded updates of this Windows user.</summary>
    public static string Data { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskMate");
    /// <summary>Characters that have not been saved yet. Beside the library, so that saving is a simple move.</summary>
    public static string Drafts => Path.Combine(Data, "Drafts");
    public static string Updates => Path.Combine(Data, "Updates");
    private static string App => AppContext.BaseDirectory;
    public static string Characters => Path.Combine(App, "Characters");
    public static string Wardrobe => Path.Combine(App, "Wardrobe");
    public static string Sounds => Path.Combine(App, "Sounds");
}
