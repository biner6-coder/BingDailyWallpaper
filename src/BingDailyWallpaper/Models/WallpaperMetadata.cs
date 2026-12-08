using System.IO;
using System.Text.Json.Serialization;
using BingDailyWallpaper.Services;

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
            return LocalizationService.Get("Loc_BadgeOnline");
        }
    }

    [JsonIgnore]
    public string DisplayTitle
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title))
            {
                return LocalizationService.CurrentLanguage == "zh-TW"
                    ? ChineseScriptConverter.ToTraditional(Title)
                    : Title;
            }

            var fallback = LocalizationService.Get("Loc_DefaultWallpaperTitle");
            return string.IsNullOrWhiteSpace(Date) ? fallback : $"{fallback} ({Date})";
        }
    }

    [JsonIgnore]
    public string DisplayCopyright
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Copyright))
                return string.Empty;

            return LocalizationService.CurrentLanguage == "zh-TW"
                ? ChineseScriptConverter.ToTraditional(Copyright)
                : Copyright;
        }
    }

    /// <summary>
    /// Extracts the canonical asset identifier such as "OHR.LaplandTree" from UrlBase ("/th?id=OHR.LaplandTree_ZH-CN4766952241").
    /// </summary>
    public string? ExtractAssetKey()
    {
        if (string.IsNullOrWhiteSpace(UrlBase))
            return null;

        var idIdx = UrlBase.IndexOf("OHR.", StringComparison.OrdinalIgnoreCase);
        if (idIdx < 0)
            return null;

        var tail = UrlBase[idIdx..];
        var underscoreIdx = tail.IndexOf('_');
        var ampIdx = tail.IndexOf('&');
        int cut = underscoreIdx > 0 ? underscoreIdx : (ampIdx > 0 ? ampIdx : tail.Length);
        return tail[..cut];
    }
}
