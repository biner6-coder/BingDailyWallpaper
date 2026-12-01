using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using BingDailyWallpaper.Models;

namespace BingDailyWallpaper.Services;

public sealed class BingApiService : IDisposable
{
    private readonly HttpClient _httpClient;

    public BingApiService(HttpClient? httpClient = null)
    {
        if (httpClient is not null)
        {
            _httpClient = httpClient;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                AllowAutoRedirect = true,
                ConnectTimeout = TimeSpan.FromSeconds(15)
            };
            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(45)
            };
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36 Edg/126.0.0.0");
        }
    }

    public async Task<WallpaperMetadata> FetchTodayMetadataAsync(string region, CancellationToken cancellationToken = default)
    {
        var list = await FetchRecentMetadataListAsync(region, count: 1, includeToday: true, cancellationToken).ConfigureAwait(false);
        if (list.Count > 0)
            return list[0];

        throw new InvalidOperationException($"无法从微软必应获取每日壁纸元数据 ({region})。");
    }

    /// <summary>
    /// Fetches past N days of Bing wallpapers (up to ~14 days supported by Bing's official archive API via idx=0&amp;n=8 and idx=7&amp;n=8).
    /// </summary>
    public async Task<List<WallpaperMetadata>> FetchRecentMetadataListAsync(
        string region,
        int count,
        bool includeToday = false,
        CancellationToken cancellationToken = default)
    {
        var normalizedRegion = string.IsNullOrWhiteSpace(region) ? "zh-CN" : region.Trim();
        int desiredTotal = Math.Clamp(count + (includeToday ? 0 : 1), 1, 16);

        // Page 1: idx=0, n=8 (covers today + past 7 days)
        int firstBatchN = Math.Min(8, desiredTotal);
        var collected = await FetchArchiveBatchAsync(normalizedRegion, idx: 0, n: firstBatchN, cancellationToken).ConfigureAwait(false);

        // Page 2: idx=7, n=8 (covers days 7..14 ago when user requests > 7 past days)
        if (desiredTotal > 8)
        {
            try
            {
                var secondBatch = await FetchArchiveBatchAsync(normalizedRegion, idx: 7, n: 8, cancellationToken).ConfigureAwait(false);
                foreach (var item in secondBatch)
                {
                    if (!collected.Any(x => string.Equals(x.Date, item.Date, StringComparison.OrdinalIgnoreCase)))
                    {
                        collected.Add(item);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LoggerService.Warn($"获取第二页往期必应壁纸时部分跳过: {ex.Message}");
            }
        }

        IEnumerable<WallpaperMetadata> filtered = collected;
        if (!includeToday && collected.Count > 1)
        {
            // Skip index 0 (today) when user specifically asks for "previous days", unless only 1 item returned
            filtered = collected.Skip(1);
        }

        return filtered.Take(Math.Max(1, count)).ToList();
    }

    private async Task<List<WallpaperMetadata>> FetchArchiveBatchAsync(
        string region,
        int idx,
        int n,
        CancellationToken cancellationToken)
    {
        var endpoints = BuildCandidateEndpoints(region, idx, n);
        Exception? lastException = null;

        foreach (var (host, apiUrl) in endpoints)
        {
            try
            {
                LoggerService.Info($"正在请求必应壁纸接口 ({region}, idx={idx}, n={n}): {apiUrl}");
                using var response = await _httpClient.GetAsync(apiUrl, cancellationToken).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var list = ParseArchiveJsonList(json, host, region);
                if (list.Count > 0)
                {
                    return list;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastException = ex;
                LoggerService.Warn($"必应节点 {host} 请求失败，尝试备用节点: {ex.Message}");
            }
        }

        throw new InvalidOperationException($"无法从微软必应获取壁纸列表 ({region})。", lastException);
    }

    public static WallpaperMetadata? ParseArchiveJson(string json, string baseHost, string region)
    {
        var list = ParseArchiveJsonList(json, baseHost, region);
        return list.Count > 0 ? list[0] : null;
    }

    public static List<WallpaperMetadata> ParseArchiveJsonList(string json, string baseHost, string region)
    {
        var results = new List<WallpaperMetadata>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("images", out var images) ||
            images.ValueKind != JsonValueKind.Array ||
            images.GetArrayLength() == 0)
        {
            return results;
        }

        var cleanHost = baseHost.TrimEnd('/');

        foreach (var img in images.EnumerateArray())
        {
            var urlBase = img.TryGetProperty("urlbase", out var ub) ? ub.GetString() ?? string.Empty : string.Empty;
            var rawUrl = img.TryGetProperty("url", out var u) ? u.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(urlBase) && string.IsNullOrWhiteSpace(rawUrl))
                continue;

            var endDateRaw = img.TryGetProperty("enddate", out var ed) ? ed.GetString() ?? string.Empty : string.Empty;
            var formattedDate = ParseBingDate(endDateRaw);

            var title = img.TryGetProperty("title", out var t) ? t.GetString() ?? string.Empty : string.Empty;
            var copyright = img.TryGetProperty("copyright", out var c) ? c.GetString() ?? string.Empty : string.Empty;
            var copyrightLink = img.TryGetProperty("copyrightlink", out var cl) ? cl.GetString() ?? string.Empty : string.Empty;

            if (string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(copyright))
            {
                var parenIdx = copyright.IndexOf('(');
                var fullParenIdx = copyright.IndexOf('（');
                var cutIdx = parenIdx >= 0 ? parenIdx : fullParenIdx;
                title = (cutIdx > 0 ? copyright[..cutIdx] : copyright).Trim();
            }

            if (!string.IsNullOrWhiteSpace(copyrightLink) && copyrightLink.StartsWith('/'))
            {
                copyrightLink = cleanHost + copyrightLink;
            }

            string url1080P;
            string url4K;

            if (!string.IsNullOrWhiteSpace(urlBase))
            {
                var prefix = urlBase.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? urlBase
                    : cleanHost + (urlBase.StartsWith('/') ? urlBase : "/" + urlBase);
                url1080P = $"{prefix}_1920x1080.jpg";
                url4K = $"{prefix}_UHD.jpg";
            }
            else
            {
                var fullRaw = rawUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? rawUrl
                    : cleanHost + (rawUrl.StartsWith('/') ? rawUrl : "/" + rawUrl);
                url1080P = fullRaw;
                url4K = fullRaw;
            }

            if (results.Any(x => string.Equals(x.Date, formattedDate, StringComparison.OrdinalIgnoreCase)))
                continue;

            results.Add(new WallpaperMetadata
            {
                Id = $"{formattedDate}_{region}",
                Date = formattedDate,
                Title = title.Trim(),
                Copyright = copyright.Trim(),
                CopyrightLink = copyrightLink.Trim(),
                Region = region,
                UrlBase = urlBase,
                Url1080P = url1080P,
                Url4K = url4K,
                FetchedAt = DateTime.Now
            });
        }

        return results;
    }

    public async Task<WallpaperMetadata> DownloadWallpapersAsync(
        WallpaperMetadata metadata,
        AppSettings settings,
        bool forceRedownload = false,
        CancellationToken cancellationToken = default)
    {
        var need1080P = settings.DownloadMode is DownloadResolutionMode.Both or DownloadResolutionMode.Only1080P;
        var need4K = settings.DownloadMode is DownloadResolutionMode.Both or DownloadResolutionMode.Only4K;

        if (need1080P)
        {
            Directory.CreateDirectory(settings.Folder1080P);
            var target1080 = Path.Combine(settings.Folder1080P, BuildImageFileName(metadata, "1080P"));
            if (forceRedownload || !IsValidExistingImage(target1080))
            {
                await DownloadImageWithFallbackAsync(
                    [metadata.Url1080P, SwapHost(metadata.Url1080P)],
                    target1080,
                    cancellationToken).ConfigureAwait(false);
            }
            metadata.LocalPath1080P = target1080;
            LoggerService.Info($"1080P 壁纸已就绪: {target1080}");
        }

        if (need4K)
        {
            Directory.CreateDirectory(settings.Folder4K);
            var target4K = Path.Combine(settings.Folder4K, BuildImageFileName(metadata, "4K"));
            if (forceRedownload || !IsValidExistingImage(target4K))
            {
                await DownloadImageWithFallbackAsync(
                    [metadata.Url4K, SwapHost(metadata.Url4K), metadata.Url1080P],
                    target4K,
                    cancellationToken).ConfigureAwait(false);
            }
            metadata.LocalPath4K = target4K;
            LoggerService.Info($"4K 壁纸已就绪: {target4K}");
        }

        return metadata;
    }

    public static string BuildImageFileName(WallpaperMetadata metadata, string resolutionTag)
    {
        var datePart = string.IsNullOrWhiteSpace(metadata.Date)
            ? DateTime.Today.ToString("yyyy-MM-dd")
            : metadata.Date;

        var safeTitle = SanitizeFileNameSegment(metadata.Title, maxLength: 42);
        var safeRegion = SanitizeFileNameSegment(metadata.Region, maxLength: 12);

        return string.IsNullOrWhiteSpace(safeTitle)
            ? $"{datePart}_{safeRegion}_{resolutionTag}.jpg"
            : $"{datePart}_{safeTitle}_{safeRegion}_{resolutionTag}.jpg";
    }

    public static string SanitizeFileNameSegment(string? input, int maxLength = 48)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (char.IsControl(ch) || invalid.Contains(ch))
                continue;
            if (char.IsWhiteSpace(ch))
            {
                sb.Append('_');
                continue;
            }
            sb.Append(ch);
        }

        var cleaned = sb.ToString().Trim('_', '.', ' ');
        while (cleaned.Contains("__", StringComparison.Ordinal))
        {
            cleaned = cleaned.Replace("__", "_", StringComparison.Ordinal);
        }

        if (cleaned.Length > maxLength)
        {
            cleaned = cleaned[..maxLength].TrimEnd('_', '.', ' ');
        }

        return cleaned;
    }

    private async Task DownloadImageWithFallbackAsync(
        IEnumerable<string> candidateUrls,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        Exception? lastError = null;
        foreach (var url in candidateUrls.Where(u => !string.IsNullOrWhiteSpace(u)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                if (!IsValidImageBytes(bytes))
                {
                    throw new InvalidDataException($"返回的数据不是有效的图片文件 ({bytes.Length} bytes)。");
                }

                var dir = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var tempFile = destinationPath + $".{Guid.NewGuid():N}.tmp";
                await File.WriteAllBytesAsync(tempFile, bytes, cancellationToken).ConfigureAwait(false);
                File.Move(tempFile, destinationPath, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastError = ex;
                LoggerService.Warn($"图片下载尝试失败 ({url}): {ex.Message}");
            }
        }

        throw new InvalidOperationException($"下载壁纸图片失败: {Path.GetFileName(destinationPath)}", lastError);
    }

    public static bool IsValidImageBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4096)
            return false;

        // JPEG magic FF D8 FF
        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return true;

        // PNG magic 89 50 4E 47
        if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            return true;

        return false;
    }

    private static bool IsValidExistingImage(string path)
    {
        try
        {
            if (!File.Exists(path))
                return false;

            var info = new FileInfo(path);
            if (info.Length < 4096)
                return false;

            Span<byte> header = stackalloc byte[4];
            using var fs = File.OpenRead(path);
            if (fs.Read(header) < 4)
                return false;

            return (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF) ||
                   (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47);
        }
        catch
        {
            return false;
        }
    }

    private static string ParseBingDate(string raw)
    {
        if (!string.IsNullOrWhiteSpace(raw) &&
            DateTime.TryParseExact(raw.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            return dt.ToString("yyyy-MM-dd");
        }

        return DateTime.Today.ToString("yyyy-MM-dd");
    }

    private static List<(string Host, string ApiUrl)> BuildCandidateEndpoints(string region, int idx = 0, int n = 1)
    {
        var encodedMkt = Uri.EscapeDataString(region);
        if (region.Equals("zh-CN", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                ("https://cn.bing.com", $"https://cn.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&uhd=1&uhdwidth=3840&uhdheight=2160"),
                ("https://www.bing.com", $"https://www.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&uhd=1&uhdwidth=3840&uhdheight=2160")
            ];
        }

        return
        [
            ("https://global.bing.com", $"https://global.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&setmkt={encodedMkt}&mkt={encodedMkt}&uhd=1&uhdwidth=3840&uhdheight=2160"),
            ("https://www.bing.com", $"https://www.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&ensearch=1&uhd=1&uhdwidth=3840&uhdheight=2160"),
            ("https://cn.bing.com", $"https://cn.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&uhd=1&uhdwidth=3840&uhdheight=2160")
        ];
    }

    private static string SwapHost(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        if (url.StartsWith("https://cn.bing.com/", StringComparison.OrdinalIgnoreCase))
            return "https://www.bing.com/" + url["https://cn.bing.com/".Length..];

        if (url.StartsWith("https://www.bing.com/", StringComparison.OrdinalIgnoreCase))
            return "https://cn.bing.com/" + url["https://www.bing.com/".Length..];

        if (url.StartsWith("https://global.bing.com/", StringComparison.OrdinalIgnoreCase))
            return "https://cn.bing.com/" + url["https://global.bing.com/".Length..];

        return url;
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
