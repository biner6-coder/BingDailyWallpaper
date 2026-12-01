using System.IO;
using System.Text.Json.Serialization;

namespace BingDailyWallpaper.Models;

public sealed class WallpaperMetadata
{
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Date formatted as yyyy-MM-dd.
    /// </summary>
    public string Date { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Copyright { get; set; } = string.Empty;

    public string CopyrightLink { get; set; } = string.Empty;

    public string Region { get; set; } = "zh-CN";

    public string UrlBase { get; set; } = string.Empty;

    public string Url1080P { get; set; } = string.Empty;

    public string Url4K { get; set; } = string.Empty;

    public string? LocalPath1080P { get; set; }

    public string? LocalPath4K { get; set; }

    public DateTime FetchedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public bool Has4KFile => !string.IsNullOrWhiteSpace(LocalPath4K) && File.Exists(LocalPath4K);

    [JsonIgnore]
    public bool Has1080PFile => !string.IsNullOrWhiteSpace(LocalPath1080P) && File.Exists(LocalPath1080P);

    /// <summary>
    /// Preferred local image path (4K first per requirement, then 1080P).
    /// </summary>
    [JsonIgnore]
    public string? PreferredLocalPath => Has4KFile ? LocalPath4K : (Has1080PFile ? LocalPath1080P : null);

    [JsonIgnore]
    public string ResolutionBadge
    {
        get
        {
            if (Has4KFile && Has1080PFile) return "4K + 1080P";
            if (Has4KFile) return "4K UHD";
            if (Has1080PFile) return "1080P";
            return "在线";
        }
    }

    [JsonIgnore]
    public string DisplayTitle => !string.IsNullOrWhiteSpace(Title) ? Title : (string.IsNullOrWhiteSpace(Date) ? "必应每日壁纸" : $"必应壁纸 ({Date})");
}
