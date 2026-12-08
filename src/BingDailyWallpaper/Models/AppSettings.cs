using System.Globalization;
using System.IO;
using System.Text.Json.Serialization;

namespace BingDailyWallpaper.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DownloadResolutionMode
{
    Both = 0,
    Only1080P = 1,
    Only4K = 2
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppThemeMode
{
    Light = 0,
    Dark = 1
}

public sealed class AppSettings
{
    public DownloadResolutionMode DownloadMode { get; set; } = DownloadResolutionMode.Both;

    public string Folder1080P { get; set; } = GetDefaultFolder1080P();

    public string Folder4K { get; set; } = GetDefaultFolder4K();

    /// <summary>
    /// Fetch latest wallpaper and set as desktop wallpaper X minutes after software startup.
    /// </summary>
    public bool StartupDelayFetchEnabled { get; set; } = true;

    public int StartupDelayMinutes { get; set; } = 1;

    /// <summary>
    /// Daily scheduled wallpaper update (fetches latest wallpaper right before changing).
    /// </summary>
    public bool DailyScheduleEnabled { get; set; } = true;

    public int UpdateHour { get; set; } = 8;

    public int UpdateMinute { get; set; } = 0;

    public string Region { get; set; } = "zh-CN";

    public bool AutoCleanupEnabled { get; set; } = true;

    public int RetentionDays { get; set; } = 30;

    public bool AutoStartWithWindows { get; set; } = true;

    public bool MinimizeToTrayOnClose { get; set; } = true;

    public string Language { get; set; } = DetectDefaultLanguageCode();

    public AppThemeMode Theme { get; set; } = AppThemeMode.Light;

    public string LastAutoUpdateDate { get; set; } = string.Empty;

    public bool LastAutoUpdateAfterSchedule { get; set; } = false;

    public string LastAutoUpdateRegion { get; set; } = string.Empty;

    public string LastScheduledTriggerKey { get; set; } = string.Empty;

    public string CurrentWallpaperPath { get; set; } = string.Empty;

    [JsonIgnore]
    public TimeSpan ScheduledTime => new(Math.Clamp(UpdateHour, 0, 23), Math.Clamp(UpdateMinute, 0, 59), 0);

    [JsonIgnore]
    public string FormattedScheduleTime => $"{Math.Clamp(UpdateHour, 0, 23):D2}:{Math.Clamp(UpdateMinute, 0, 59):D2}";

    public static string DetectDefaultLanguageCode()
    {
        try
        {
            var name = CultureInfo.CurrentUICulture.Name;
            if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Hant", StringComparison.OrdinalIgnoreCase))
            {
                return "zh-TW";
            }
            if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return "zh-CN";
            if (name.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
                return "ja-JP";
            if (name.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
                return "ko-KR";
            if (name.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                return "en-US";
        }
        catch
        {
        }
        return "zh-CN";
    }

    public static string GetDefaultRootPicturesFolder()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (string.IsNullOrWhiteSpace(pictures))
        {
            pictures = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
        }
        return Path.Combine(pictures, "BingDailyWallpaper");
    }

    public static string GetDefaultFolder1080P() => Path.Combine(GetDefaultRootPicturesFolder(), "1080P");

    public static string GetDefaultFolder4K() => Path.Combine(GetDefaultRootPicturesFolder(), "4K");

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Folder1080P))
            Folder1080P = GetDefaultFolder1080P();

        if (string.IsNullOrWhiteSpace(Folder4K))
            Folder4K = GetDefaultFolder4K();

        StartupDelayMinutes = Math.Clamp(StartupDelayMinutes, 1, 1440);
        UpdateHour = Math.Clamp(UpdateHour, 0, 23);
        UpdateMinute = Math.Clamp(UpdateMinute, 0, 59);

        if (string.IsNullOrWhiteSpace(Region))
            Region = "zh-CN";

        string[] validLangs = ["zh-CN", "zh-TW", "en-US", "ja-JP", "ko-KR"];
        if (string.IsNullOrWhiteSpace(Language) || !validLangs.Contains(Language, StringComparer.OrdinalIgnoreCase))
        {
            Language = DetectDefaultLanguageCode();
        }
        else
        {
            Language = validLangs.First(l => l.Equals(Language, StringComparison.OrdinalIgnoreCase));
        }

        RetentionDays = Math.Clamp(RetentionDays, 1, 3650);
    }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            DownloadMode = DownloadMode,
            Folder1080P = Folder1080P,
            Folder4K = Folder4K,
            StartupDelayFetchEnabled = StartupDelayFetchEnabled,
            StartupDelayMinutes = StartupDelayMinutes,
            DailyScheduleEnabled = DailyScheduleEnabled,
            UpdateHour = UpdateHour,
            UpdateMinute = UpdateMinute,
            Region = Region,
            AutoCleanupEnabled = AutoCleanupEnabled,
            RetentionDays = RetentionDays,
            AutoStartWithWindows = AutoStartWithWindows,
            MinimizeToTrayOnClose = MinimizeToTrayOnClose,
            Language = Language,
            Theme = Theme,
            LastAutoUpdateDate = LastAutoUpdateDate,
            LastAutoUpdateAfterSchedule = LastAutoUpdateAfterSchedule,
            LastAutoUpdateRegion = LastAutoUpdateRegion,
            LastScheduledTriggerKey = LastScheduledTriggerKey,
            CurrentWallpaperPath = CurrentWallpaperPath
        };
    }
}
