using System.IO;

namespace BingDailyWallpaper.Services;

public static class AppPaths
{
    private static string? _overrideDataDir;

    public static string DataDirectory
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_overrideDataDir))
                return _overrideDataDir!;

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "BingDailyWallpaper");
        }
        set => _overrideDataDir = value;
    }

    public static string SettingsFilePath => Path.Combine(DataDirectory, "settings.json");

    public static string HistoryFilePath => Path.Combine(DataDirectory, "history.json");

    public static string LogFilePath => Path.Combine(DataDirectory, "logs", "app.log");

    public static void EnsureDataDirectories()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(Path.Combine(DataDirectory, "logs"));
    }
}
