using System.Globalization;
using System.IO;
using System.Text.Json;
using BingDailyWallpaper.Models;

namespace BingDailyWallpaper.Services;

public sealed class HistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _lock = new();
    private readonly string _historyPath;

    public HistoryService(string? customHistoryPath = null)
    {
        _historyPath = customHistoryPath ?? AppPaths.HistoryFilePath;
    }

    public void Upsert(WallpaperMetadata item)
    {
        lock (_lock)
        {
            var list = LoadRawInternal();
            var existingIdx = list.FindIndex(x =>
                (!string.IsNullOrWhiteSpace(item.Id) && string.Equals(x.Id, item.Id, StringComparison.OrdinalIgnoreCase)) ||
                (string.Equals(x.Date, item.Date, StringComparison.OrdinalIgnoreCase) &&
                 string.Equals(x.Region, item.Region, StringComparison.OrdinalIgnoreCase)));

            if (existingIdx >= 0)
            {
                var prev = list[existingIdx];
                if (string.IsNullOrWhiteSpace(item.LocalPath4K) && !string.IsNullOrWhiteSpace(prev.LocalPath4K) && File.Exists(prev.LocalPath4K))
                    item.LocalPath4K = prev.LocalPath4K;
                if (string.IsNullOrWhiteSpace(item.LocalPath1080P) && !string.IsNullOrWhiteSpace(prev.LocalPath1080P) && File.Exists(prev.LocalPath1080P))
                    item.LocalPath1080P = prev.LocalPath1080P;

                list[existingIdx] = item;
            }
            else
            {
                list.Add(item);
            }

            SaveRawInternal(list);
        }
    }

    public List<WallpaperMetadata> GetAvailableHistory(AppSettings settings)
    {
        lock (_lock)
        {
            var list = LoadRawInternal();

            // Discover any local wallpaper files inside Folder4K and Folder1080P not yet tracked in history.json
            ScanFolderIntoCatalog(settings.Folder4K, is4K: true, list);
            ScanFolderIntoCatalog(settings.Folder1080P, is4K: false, list);

            // Keep only items that still have at least one existing local file
            var valid = list
                .Where(x => x.Has4KFile || x.Has1080PFile)
                .OrderByDescending(x => x.Date, StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(x => x.FetchedAt)
                .ToList();

            SaveRawInternal(valid);
            return valid;
        }
    }

    private static void ScanFolderIntoCatalog(string folderPath, bool is4K, List<WallpaperMetadata> catalog)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            return;

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(folderPath, "*.*", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            return;
        }

        foreach (var file in files)
        {
            var ext = Path.GetExtension(file);
            if (!ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".png", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fullPath = Path.GetFullPath(file);
            bool alreadyLinked = catalog.Any(c =>
                string.Equals(c.LocalPath4K, fullPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.LocalPath1080P, fullPath, StringComparison.OrdinalIgnoreCase));
            if (alreadyLinked)
                continue;

            var (dateStr, parsedTitle, region) = ParseWallpaperFileName(Path.GetFileNameWithoutExtension(file), File.GetLastWriteTime(file));
            var match = catalog.FirstOrDefault(c =>
                string.Equals(c.Date, dateStr, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(c.Region, region, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                if (is4K && string.IsNullOrWhiteSpace(match.LocalPath4K))
                    match.LocalPath4K = fullPath;
                else if (!is4K && string.IsNullOrWhiteSpace(match.LocalPath1080P))
                    match.LocalPath1080P = fullPath;
            }
            else
            {
                catalog.Add(new WallpaperMetadata
                {
                    Id = $"{dateStr}_{region}_{Guid.NewGuid():N}"[..24],
                    Date = dateStr,
                    Title = parsedTitle,
                    Region = region,
                    LocalPath4K = is4K ? fullPath : null,
                    LocalPath1080P = !is4K ? fullPath : null,
                    FetchedAt = File.GetLastWriteTime(file)
                });
            }
        }
    }

    private static (string Date, string Title, string Region) ParseWallpaperFileName(string nameWithoutExt, DateTime fallbackDate)
    {
        // Expected format: yyyy-MM-dd_Title_Region_4K or yyyy-MM-dd_Region_1080P
        var parts = nameWithoutExt.Split('_', StringSplitOptions.RemoveEmptyEntries);
        string date = fallbackDate.ToString("yyyy-MM-dd");
        int idx = 0;

        if (parts.Length > 0 && DateTime.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            date = dt.ToString("yyyy-MM-dd");
            idx = 1;
        }

        int endIdx = parts.Length;
        if (endIdx > idx && (parts[endIdx - 1].Equals("4K", StringComparison.OrdinalIgnoreCase) ||
                             parts[endIdx - 1].Equals("1080P", StringComparison.OrdinalIgnoreCase)))
        {
            endIdx--;
        }

        string region = "zh-CN";
        if (endIdx > idx && parts[endIdx - 1].Contains('-'))
        {
            region = parts[endIdx - 1];
            endIdx--;
        }

        var title = endIdx > idx ? string.Join(" ", parts[idx..endIdx]) : nameWithoutExt;
        return (date, title, region);
    }

    private List<WallpaperMetadata> LoadRawInternal()
    {
        try
        {
            if (File.Exists(_historyPath))
            {
                var json = File.ReadAllText(_historyPath);
                var data = JsonSerializer.Deserialize<List<WallpaperMetadata>>(json, JsonOptions);
                if (data is not null)
                    return data;
            }
        }
        catch (Exception ex)
        {
            LoggerService.Warn($"读取历史记录文件失败: {ex.Message}");
        }

        return [];
    }

    private void SaveRawInternal(List<WallpaperMetadata> items)
    {
        try
        {
            var dir = Path.GetDirectoryName(_historyPath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            var tmp = _historyPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(items, JsonOptions));
            File.Move(tmp, _historyPath, overwrite: true);
        }
        catch (Exception ex)
        {
            LoggerService.Warn($"保存历史记录文件失败: {ex.Message}");
        }
    }
}
