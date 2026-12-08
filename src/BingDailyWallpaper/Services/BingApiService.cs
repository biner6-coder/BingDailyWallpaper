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
                // Disable shared cookie container so cn.bing.com never forces zh-CN cookies onto en-US / ja-JP / ko-KR requests
                UseCookies = false,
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

    public async Task<WallpaperMetadata> FetchTodayMetadataAsync(
        string region,
        string? uiLanguage = null,
        CancellationToken cancellationToken = default)
    {
        var list = await FetchRecentMetadataListAsync(region, count: 1, includeToday: true, uiLanguage, cancellationToken).ConfigureAwait(false);
        if (list.Count > 0)
            return list[0];

        throw new InvalidOperationException($"Failed to fetch Bing daily wallpaper metadata ({region}).");
    }

    public async Task<List<WallpaperMetadata>> FetchRecentMetadataListAsync(
        string region,
        int count,
        bool includeToday = false,
        string? uiLanguage = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedRegion = string.IsNullOrWhiteSpace(region) ? "zh-CN" : region.Trim();
        int desiredTotal = Math.Clamp(count + (includeToday ? 0 : 1), 1, 16);

        int firstBatchN = Math.Min(8, desiredTotal);
        var collected = await FetchArchiveBatchAsync(normalizedRegion, idx: 0, n: firstBatchN, cancellationToken).ConfigureAwait(false);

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
                LoggerService.Warn($"Second archive page skipped: {ex.Message}");
            }
        }

        IEnumerable<WallpaperMetadata> filtered = collected;
        if (!includeToday && collected.Count > 1)
        {
            filtered = collected.Skip(1);
        }

        var result = filtered.Take(Math.Max(1, count)).ToList();

        // Ensure caption language matches UI language when needed (e.g. English UI with zh-CN region or vice versa)
        if (!string.IsNullOrWhiteSpace(uiLanguage) && result.Count > 0)
        {
            await LocalizeMetadataCaptionsAsync(result, uiLanguage!, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>
    /// Ensures wallpaper Title and Copyright match the target UI language without mixed Chinese/non-target text.
    /// </summary>
    public async Task LocalizeMetadataCaptionsAsync(
        IList<WallpaperMetadata> items,
        string uiLanguage,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0 || string.IsNullOrWhiteSpace(uiLanguage))
            return;

        // Traditional Chinese: convert any Simplified Chinese captions via Windows native LCMapStringEx
        if (uiLanguage.Equals("zh-TW", StringComparison.OrdinalIgnoreCase))
        {
            bool anyNeedsChinese = items.Any(x => !ChineseScriptConverter.ContainsChineseCharacters(x.Title) &&
                                                  !ChineseScriptConverter.ContainsChineseCharacters(x.Copyright));
            if (anyNeedsChinese)
            {
                await TryMatchCaptionsFromMarketsAsync(items, ["zh-CN"], cancellationToken).ConfigureAwait(false);
            }

            foreach (var item in items)
            {
                item.Title = ChineseScriptConverter.ToTraditional(item.Title);
                item.Copyright = ChineseScriptConverter.ToTraditional(item.Copyright);
            }
            return;
        }

        // Simplified Chinese: if caption has no Chinese (e.g. fetched from en-US earlier), try matching zh-CN caption for same photo
        if (uiLanguage.Equals("zh-CN", StringComparison.OrdinalIgnoreCase))
        {
            if (items.Any(x => !ChineseScriptConverter.ContainsChineseCharacters(x.Title)))
            {
                await TryMatchCaptionsFromMarketsAsync(items, ["zh-CN"], cancellationToken).ConfigureAwait(false);
            }
            return;
        }

        // English (en-US): ensure pure English (no CJK characters)
        if (uiLanguage.Equals("en-US", StringComparison.OrdinalIgnoreCase))
        {
            if (items.Any(x => ContainsCjkOrKanaOrHangul(x.Title) || ContainsCjkOrKanaOrHangul(x.Copyright)))
            {
                await TryMatchCaptionsFromMarketsAsync(items, ["en-US", "en-GB", "en-CA", "en-WW"], cancellationToken).ConfigureAwait(false);
            }

            // If a region-exclusive photo has no matching asset in international English feeds, replace CJK title with clean English asset title
            foreach (var item in items)
            {
                if (ContainsCjkOrKanaOrHangul(item.Title) || ContainsCjkOrKanaOrHangul(item.Copyright))
                {
                    ApplyCleanAsciiFallback(item);
                }
            }
            return;
        }

        // Japanese (ja-JP): match ja-JP feed first, fallback to clean English if photo not in ja-JP
        if (uiLanguage.Equals("ja-JP", StringComparison.OrdinalIgnoreCase))
        {
            if (items.Any(x => !string.Equals(x.Region, "ja-JP", StringComparison.OrdinalIgnoreCase)))
            {
                await TryMatchCaptionsFromMarketsAsync(items, ["ja-JP", "en-US", "en-GB"], cancellationToken).ConfigureAwait(false);
            }
            return;
        }

        // Korean (ko-KR): Bing's official ko-KR feed uses international English ROW captions; ensure no Chinese characters leak in
        if (uiLanguage.Equals("ko-KR", StringComparison.OrdinalIgnoreCase))
        {
            if (items.Any(x => ChineseScriptConverter.ContainsChineseCharacters(x.Title) ||
                               ChineseScriptConverter.ContainsChineseCharacters(x.Copyright)))
            {
                await TryMatchCaptionsFromMarketsAsync(items, ["ko-KR", "en-US", "en-GB"], cancellationToken).ConfigureAwait(false);
                foreach (var item in items)
                {
                    if (ChineseScriptConverter.ContainsChineseCharacters(item.Title) ||
                        ChineseScriptConverter.ContainsChineseCharacters(item.Copyright))
                    {
                        ApplyCleanAsciiFallback(item);
                    }
                }
            }
        }
    }

    private async Task TryMatchCaptionsFromMarketsAsync(
        IList<WallpaperMetadata> items,
        string[] candidateMarkets,
        CancellationToken cancellationToken)
    {
        foreach (var market in candidateMarkets)
        {
            try
            {
                var feed = await FetchArchiveBatchAsync(market, idx: 0, n: 8, cancellationToken).ConfigureAwait(false);
                foreach (var target in items)
                {
                    var key = target.ExtractAssetKey();
                    WallpaperMetadata? matched = null;

                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        matched = feed.FirstOrDefault(f =>
                            string.Equals(f.ExtractAssetKey(), key, StringComparison.OrdinalIgnoreCase));
                    }

                    if (matched is not null)
                    {
                        target.Title = matched.Title;
                        target.Copyright = matched.Copyright;
                        if (!string.IsNullOrWhiteSpace(matched.CopyrightLink))
                        {
                            target.CopyrightLink = matched.CopyrightLink;
                        }
                    }
                }

                // Stop searching once all items match the target script cleanly
                bool allMatched = market.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                    ? items.All(x => !ContainsCjkOrKanaOrHangul(x.Title) && !ContainsCjkOrKanaOrHangul(x.Copyright))
                    : true;
                if (allMatched)
                    break;
            }
            catch
            {
            }
        }
    }

    private static void ApplyCleanAsciiFallback(WallpaperMetadata item)
    {
        var key = item.ExtractAssetKey(); // e.g. "OHR.SnowyPeaks"
        string readableKey = "Bing Daily Wallpaper";
        if (!string.IsNullOrWhiteSpace(key) && key.StartsWith("OHR.", StringComparison.OrdinalIgnoreCase))
        {
            var rawName = key["OHR.".Length..];
            var sb = new StringBuilder();
            for (int i = 0; i < rawName.Length; i++)
            {
                char c = rawName[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(rawName[i - 1]))
                    sb.Append(' ');
                sb.Append(c);
            }
            readableKey = sb.ToString().Trim();
        }

        item.Title = readableKey;

        // Preserve © Photographer/Agency portion in parentheses if ASCII
        var copy = item.Copyright;
        int copySignIdx = copy.IndexOf('©');
        if (copySignIdx >= 0)
        {
            var credit = copy[copySignIdx..].TrimEnd(')', '）', ' ');
            item.Copyright = $"{readableKey} ({credit})";
        }
        else
        {
            item.Copyright = $"{readableKey} (© Microsoft Bing)";
        }
    }

    public static bool ContainsCjkOrKanaOrHangul(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        foreach (var ch in text)
        {
            // CJK Unified Ideographs, Hiragana, Katakana, Hangul, CJK Fullwidth punctuation
            if ((ch >= '\u3000' && ch <= '\u9FFF') ||
                (ch >= '\uAC00' && ch <= '\uD7AF') ||
                (ch >= '\uFF01' && ch <= '\uFF60'))
            {
                return true;
            }
        }
        return false;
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
                LoggerService.Info($"Requesting Bing archive ({region}, idx={idx}, n={n}): {apiUrl}");
                using var req = CreateLocalizedRequest(apiUrl, region);
                using var response = await _httpClient.SendAsync(req, cancellationToken).ConfigureAwait(false);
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
                LoggerService.Warn($"Bing endpoint {host} failed, trying fallback: {ex.Message}");
            }
        }

        throw new InvalidOperationException($"Unable to reach Microsoft Bing wallpaper service ({region}).", lastException);
    }

    private static HttpRequestMessage CreateLocalizedRequest(string apiUrl, string region)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        var cleanMkt = string.IsNullOrWhiteSpace(region) ? "zh-CN" : region.Trim();
        var acceptLang = cleanMkt.Equals("en-WW", StringComparison.OrdinalIgnoreCase) ? "en-US,en;q=0.9" : $"{cleanMkt},en;q=0.8";
        req.Headers.TryAddWithoutValidation("Accept-Language", acceptLang);
        req.Headers.TryAddWithoutValidation("Cookie", $"_EDGE_S=mkt={cleanMkt}&ui={cleanMkt}; _EDGE_V=1");
        return req;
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

            var title = img.TryGetProperty("title", out var t) ? t.GetString()?.Trim() ?? string.Empty : string.Empty;
            var copyright = img.TryGetProperty("copyright", out var c) ? c.GetString()?.Trim() ?? string.Empty : string.Empty;
            var copyrightLink = img.TryGetProperty("copyrightlink", out var cl) ? cl.GetString()?.Trim() ?? string.Empty : string.Empty;

            // Bing's ROW markets (e.g. ko-KR, zh-TW, en-WW) return placeholder "Info" as title; extract actual location title from copyright
            if ((string.IsNullOrWhiteSpace(title) || title.Equals("Info", StringComparison.OrdinalIgnoreCase)) &&
                !string.IsNullOrWhiteSpace(copyright))
            {
                title = ExtractHeadlineFromCopyright(copyright);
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
                Title = title,
                Copyright = copyright,
                CopyrightLink = copyrightLink,
                Region = region,
                UrlBase = urlBase,
                Url1080P = url1080P,
                Url4K = url4K,
                FetchedAt = DateTime.Now
            });
        }

        return results;
    }

    public static string ExtractHeadlineFromCopyright(string copyright)
    {
        if (string.IsNullOrWhiteSpace(copyright))
            return string.Empty;

        var parenIdx = copyright.IndexOf('(');
        var fullParenIdx = copyright.IndexOf('（');
        int cutIdx = -1;
        if (parenIdx > 0 && fullParenIdx > 0)
            cutIdx = Math.Min(parenIdx, fullParenIdx);
        else if (parenIdx > 0)
            cutIdx = parenIdx;
        else if (fullParenIdx > 0)
            cutIdx = fullParenIdx;

        var locationPart = (cutIdx > 0 ? copyright[..cutIdx] : copyright).Trim().TrimEnd(',', '，');
        return locationPart;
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
            LoggerService.Info($"1080P wallpaper ready: {target1080}");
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
            LoggerService.Info($"4K wallpaper ready: {target4K}");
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
                    throw new InvalidDataException($"Invalid image payload ({bytes.Length} bytes).");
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
                LoggerService.Warn($"Image download retry ({url}): {ex.Message}");
            }
        }

        throw new InvalidOperationException($"Failed to download wallpaper image: {Path.GetFileName(destinationPath)}", lastError);
    }

    public static bool IsValidImageBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4096)
            return false;

        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return true;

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
                ("https://cn.bing.com", $"https://cn.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&setmkt={encodedMkt}&setlang={encodedMkt}&uhd=1&uhdwidth=3840&uhdheight=2160"),
                ("https://www.bing.com", $"https://www.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&setmkt={encodedMkt}&setlang={encodedMkt}&uhd=1&uhdwidth=3840&uhdheight=2160")
            ];
        }

        var enSearchParam = region.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "&ensearch=1" : string.Empty;
        return
        [
            ("https://www.bing.com", $"https://www.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&setmkt={encodedMkt}&setlang={encodedMkt}{enSearchParam}&uhd=1&uhdwidth=3840&uhdheight=2160"),
            ("https://cn.bing.com", $"https://cn.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&setmkt={encodedMkt}&setlang={encodedMkt}{enSearchParam}&uhd=1&uhdwidth=3840&uhdheight=2160"),
            ("https://global.bing.com", $"https://global.bing.com/HPImageArchive.aspx?format=js&idx={idx}&n={n}&mkt={encodedMkt}&setmkt={encodedMkt}&setlang={encodedMkt}{enSearchParam}&uhd=1&uhdwidth=3840&uhdheight=2160")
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
