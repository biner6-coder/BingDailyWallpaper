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

public sealed class AppSettings
{
    public DownloadResolutionMode DownloadMode { get; set; } = DownloadResolutionMode.Both;

    public string Folder1080P { get; set; } = GetDefaultFolder1080P();

    public string Folder4K { get; set; } = GetDefaultFolder4K();

    public int UpdateHour { get; set; } = 8;

    public int UpdateMinute { get; set; } = 0;

    public string Region { get; set; } = "zh-CN";

    public bool AutoCleanupEnabled { get; set; } = true;

    public int RetentionDays { get; set; } = 30;

    public bool AutoStartWithWindows { get; set; } = true;

    public bool MinimizeToTrayOnClose { get; set; } = true;

    public bool SyncLockScreen { get; set; } = false;

    public string LastAutoUpdateDate { get; set; } = string.Empty;

    public bool LastAutoUpdateAfterSchedule { get; set; } = false;

    public string LastAutoUpdateRegion { get; set; } = string.Empty;

    public string CurrentWallpaperPath { get; set; } = string.Empty;

    [JsonIgnore]
    public TimeSpan ScheduledTime => new(Math.Clamp(UpdateHour, 0, 23), Math.Clamp(UpdateMinute, 0, 59), 0);

    [JsonIgnore]
    public string FormattedScheduleTime => $"{Math.Clamp(UpdateHour, 0, 23):D2}:{Math.Clamp(UpdateMinute, 0, 59):D2}";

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

        UpdateHour = Math.Clamp(UpdateHour, 0, 23);
        UpdateMinute = Math.Clamp(UpdateMinute, 0, 59);

        if (string.IsNullOrWhiteSpace(Region))
            Region = "zh-CN";

        if (RetentionDays < 1)
            RetentionDays = 1;
        else if (RetentionDays > 3650)
            RetentionDays = 3650;
    }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            DownloadMode = DownloadMode,
            Folder1080P = Folder1080P,
            Folder4K = Folder4K,
            UpdateHour = UpdateHour,
            UpdateMinute = UpdateMinute,
            Region = Region,
            AutoCleanupEnabled = AutoCleanupEnabled,
            RetentionDays = RetentionDays,
            AutoStartWithWindows = AutoStartWithWindows,
            MinimizeToTrayOnClose = MinimizeToTrayOnClose,
            SyncLockScreen = SyncLockScreen,
            LastAutoUpdateDate = LastAutoUpdateDate,
            LastAutoUpdateAfterSchedule = LastAutoUpdateAfterSchedule,
            LastAutoUpdateRegion = LastAutoUpdateRegion,
            CurrentWallpaperPath = CurrentWallpaperPath
        };
    }
}
