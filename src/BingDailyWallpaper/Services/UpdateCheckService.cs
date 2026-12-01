using System.Net.Http;
using System.Text.Json;
using BingDailyWallpaper.Models;

namespace BingDailyWallpaper.Services;

public sealed record UpdateCheckResult(
    bool HasUpdate,
    string LatestTag,
    string DownloadOrReleaseUrl,
    string ReleaseNotes);

public sealed class UpdateCheckService
{
    public static async Task<UpdateCheckResult> CheckLatestReleaseAsync(
        HttpClient? customClient = null,
        string? currentVersionOverride = null,
        CancellationToken cancellationToken = default)
    {
        bool ownsClient = customClient is null;
        var client = customClient ?? CreateDefaultClient();

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, AppInfo.GitHubLatestReleaseApi);
            req.Headers.UserAgent.ParseAdd($"{AppInfo.AppName}/{AppInfo.Version}");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");

            using var resp = await client.SendAsync(req, cancellationToken).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();

            var json = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseGitHubReleaseJson(json, currentVersionOverride ?? AppInfo.Version);
        }
        finally
        {
            if (ownsClient)
            {
                client.Dispose();
            }
        }
    }

    public static UpdateCheckResult ParseGitHubReleaseJson(string json, string currentVersion)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? string.Empty : string.Empty;
        var htmlUrl = root.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() ?? AppInfo.GitHubReleasesUrl : AppInfo.GitHubReleasesUrl;
        var body = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() ?? string.Empty : string.Empty;

        string bestUrl = htmlUrl;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                var dlUrl = asset.TryGetProperty("browser_download_url", out var d) ? d.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(dlUrl))
                    continue;

                if (name.Contains("windows-x64", StringComparison.OrdinalIgnoreCase) &&
                    name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    bestUrl = htmlUrl; // Open the GitHub Release page so user sees notes & clicks asset cleanly
                    break;
                }
            }
        }

        var trimmedNotes = body.Trim();
        if (trimmedNotes.Length > 360)
        {
            trimmedNotes = trimmedNotes[..360].TrimEnd() + "...";
        }

        bool newer = IsNewerVersion(currentVersion, tagName);
        return new UpdateCheckResult(newer, string.IsNullOrWhiteSpace(tagName) ? $"v{currentVersion}" : tagName, bestUrl, trimmedNotes);
    }

    public static bool IsNewerVersion(string currentVersion, string remoteTag)
    {
        var cur = NormalizeVersion(currentVersion);
        var rem = NormalizeVersion(remoteTag);
        if (cur is null || rem is null)
            return false;

        return rem > cur;
    }

    public static Version? NormalizeVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var clean = raw.Trim().TrimStart('v', 'V');
        var dashIdx = clean.IndexOf('-');
        if (dashIdx > 0)
        {
            clean = clean[..dashIdx];
        }

        var parts = clean.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1 && int.TryParse(parts[0], out int majorOnly))
            return new Version(majorOnly, 0, 0, 0);
        if (parts.Length == 2 && int.TryParse(parts[0], out int maj2) && int.TryParse(parts[1], out int min2))
            return new Version(maj2, min2, 0, 0);
        if (parts.Length == 3 && int.TryParse(parts[0], out int maj3) && int.TryParse(parts[1], out int min3) && int.TryParse(parts[2], out int pat3))
            return new Version(maj3, min3, pat3, 0);
        if (Version.TryParse(clean, out var parsed))
            return parsed;

        return null;
    }

    private static HttpClient CreateDefaultClient()
    {
        return new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
    }
}
