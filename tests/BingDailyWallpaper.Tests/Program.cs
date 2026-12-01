using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using BingDailyWallpaper.Models;
using BingDailyWallpaper.Services;

namespace BingDailyWallpaper.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("=== Running BingDailyWallpaper Automated Test Suite ===");

        var tempRoot = Path.Combine(Path.GetTempPath(), $"BDW_Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        AppPaths.DataDirectory = Path.Combine(tempRoot, "appdata");

        try
        {
            TestDefaultAndCustomSettings(tempRoot);
            TestBingJsonParsingAndFileNaming();
            await TestDownloadModesAndPreferred4KAsync(tempRoot);
            await TestPastWallpapersDownloadAsync(tempRoot);
            TestScheduleAndMissedBootCatchUp();
            TestAutoCleanupRetentionAndDisableToggle(tempRoot);
            TestHistoryFolderDiscovery(tempRoot);
            TestFiveLanguagesAndThemes(tempRoot);
            TestGitHubUpdateChecker();
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }

        Console.WriteLine($"=== Results: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }

    private static void Assert(bool condition, string description)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine($"  [PASS] {description}");
        }
        else
        {
            _failed++;
            Console.Error.WriteLine($"  [FAIL] {description}");
        }
    }

    private static void TestDefaultAndCustomSettings(string tempRoot)
    {
        var settingsFile = Path.Combine(tempRoot, "settings_test.json");
        var svc = new SettingsService(settingsFile);
        var def = svc.Load();

        Assert(def.DownloadMode == DownloadResolutionMode.Both, "Default resolution mode is Both (1080P + 4K)");
        Assert(def.UpdateHour == 8 && def.UpdateMinute == 0 && def.FormattedScheduleTime == "08:00", "Default daily fetch time is 08:00");
        Assert(def.Region == "zh-CN", "Default Bing region is zh-CN");
        Assert(def.AutoCleanupEnabled && def.RetentionDays == 30, "Default auto cleanup is enabled with 30 days retention");
        Assert(def.Folder1080P.EndsWith(Path.Combine("BingDailyWallpaper", "1080P"), StringComparison.OrdinalIgnoreCase), "Default 1080P folder is under Pictures");
        Assert(def.Folder4K.EndsWith(Path.Combine("BingDailyWallpaper", "4K"), StringComparison.OrdinalIgnoreCase), "Default 4K folder is under Pictures");

        // Independent custom folder paths & custom cleanup settings
        def.Folder1080P = Path.Combine(tempRoot, "CustomA_1080");
        def.Folder4K = Path.Combine(tempRoot, "CustomB_4K");
        def.DownloadMode = DownloadResolutionMode.Only4K;
        def.UpdateHour = 9;
        def.UpdateMinute = 30;
        def.Region = "ja-JP";
        def.AutoCleanupEnabled = false;
        def.RetentionDays = 15;
        svc.Save(def);

        var reloaded = svc.Load();
        Assert(reloaded.Folder1080P == def.Folder1080P && reloaded.Folder4K == def.Folder4K, "Independent 1080P and 4K folder paths persist cleanly");
        Assert(reloaded.DownloadMode == DownloadResolutionMode.Only4K && reloaded.Region == "ja-JP", "Resolution mode and region persist");
        Assert(!reloaded.AutoCleanupEnabled && reloaded.RetentionDays == 15 && reloaded.FormattedScheduleTime == "09:30", "Cleanup toggle, custom days, and custom schedule persist");
    }

    private static void TestBingJsonParsingAndFileNaming()
    {
        const string sampleJson = """
        {
          "images": [
            {
              "startdate": "20261130",
              "fullstartdate": "202611301600",
              "enddate": "20261201",
              "url": "/th?id=OHR.SnowyPeaks_ZH-CN889900_UHD.jpg&rf=LaDigue_UHD.jpg&pid=hp&w=3840&h=2160",
              "urlbase": "/th?id=OHR.SnowyPeaks_ZH-CN889900",
              "copyright": "阿尔卑斯山脉晨曦，瑞士 (© Demo Photo/Getty Images)",
              "copyrightlink": "/search?q=%E9%98%BF%E5%B0%94%E5%8D%91%E6%96%AF",
              "title": "雪峰晨光: 冬季?"
            }
          ]
        }
        """;

        var meta = BingApiService.ParseArchiveJson(sampleJson, "https://cn.bing.com", "zh-CN");
        Assert(meta is not null, "Bing archive JSON parsed");
        Assert(meta!.Date == "2026-12-01", "Bing enddate converted to yyyy-MM-dd");
        Assert(meta.Url1080P == "https://cn.bing.com/th?id=OHR.SnowyPeaks_ZH-CN889900_1920x1080.jpg", "1080P URL constructed accurately");
        Assert(meta.Url4K == "https://cn.bing.com/th?id=OHR.SnowyPeaks_ZH-CN889900_UHD.jpg", "4K UHD URL constructed accurately");
        Assert(meta.CopyrightLink.StartsWith("https://cn.bing.com/search", StringComparison.Ordinal), "Relative copyright link resolved");

        var fn4K = BingApiService.BuildImageFileName(meta, "4K");
        Assert(!fn4K.Contains(':') && !fn4K.Contains('?') && fn4K.EndsWith("_zh-CN_4K.jpg"), $"Sanitized 4K filename valid: {fn4K}");
    }

    private static async Task TestDownloadModesAndPreferred4KAsync(string tempRoot)
    {
        // Build fake valid JPEG payload (> 4096 bytes starting with FF D8 FF)
        var fakeJpeg = new byte[8192];
        fakeJpeg[0] = 0xFF;
        fakeJpeg[1] = 0xD8;
        fakeJpeg[2] = 0xFF;

        using var httpClient = new HttpClient(new MockBingHandler(fakeJpeg));
        using var api = new BingApiService(httpClient);

        var settings = new AppSettings
        {
            DownloadMode = DownloadResolutionMode.Both,
            Folder1080P = Path.Combine(tempRoot, "dl_1080"),
            Folder4K = Path.Combine(tempRoot, "dl_4k"),
            Region = "zh-CN"
        };

        var meta = await api.FetchTodayMetadataAsync("zh-CN");
        await api.DownloadWallpapersAsync(meta, settings);

        Assert(meta.Has1080PFile && meta.Has4KFile, "Both 1080P and 4K files downloaded to separate folders");
        Assert(meta.PreferredLocalPath == meta.LocalPath4K, "When Both downloaded, PreferredLocalPath selects 4K image");

        // Test Only1080P mode
        var settings1080 = settings.Clone();
        settings1080.DownloadMode = DownloadResolutionMode.Only1080P;
        settings1080.Folder1080P = Path.Combine(tempRoot, "only_1080");
        settings1080.Folder4K = Path.Combine(tempRoot, "only_4k_unused");

        var meta2 = await api.FetchTodayMetadataAsync("zh-CN");
        await api.DownloadWallpapersAsync(meta2, settings1080);
        Assert(meta2.Has1080PFile && !meta2.Has4KFile && meta2.PreferredLocalPath == meta2.LocalPath1080P, "Only1080P mode downloads 1080P only and selects it");
    }

    private static void TestScheduleAndMissedBootCatchUp()
    {
        var s = new AppSettings { UpdateHour = 8, UpdateMinute = 0, Region = "zh-CN" };

        // 1. Brand new install at 07:15 -> runs initial fetch
        Assert(WallpaperCoordinatorService.ShouldRunAutoUpdate(s, new DateTime(2026, 12, 1, 7, 15, 0)),
            "First-ever launch before 08:00 fetches initial wallpaper");

        s.LastAutoUpdateDate = "2026-12-01";
        s.LastAutoUpdateRegion = "zh-CN";
        s.LastAutoUpdateAfterSchedule = false;

        // 2. At 07:45 same day -> already fetched pre-schedule, wait for 08:00
        Assert(!WallpaperCoordinatorService.ShouldRunAutoUpdate(s, new DateTime(2026, 12, 1, 7, 45, 0)),
            "Before 08:00 does not loop after initial pre-schedule fetch");

        // 3. Reaches 08:00 -> triggers scheduled check
        Assert(WallpaperCoordinatorService.ShouldRunAutoUpdate(s, new DateTime(2026, 12, 1, 8, 0, 5)),
            "Triggers at 08:00 scheduled time");

        s.LastAutoUpdateAfterSchedule = true;
        Assert(!WallpaperCoordinatorService.ShouldRunAutoUpdate(s, new DateTime(2026, 12, 1, 12, 0, 0)),
            "Does not duplicate auto-update after 08:00 completion on same day");

        // 4. Next day (2026-12-02): PC off at 08:00, boots at 10:20 -> catch-up triggers!
        Assert(!WallpaperCoordinatorService.ShouldRunAutoUpdate(s, new DateTime(2026, 12, 2, 7, 50, 0)),
            "Next day at 07:50 waits for 08:00");
        Assert(WallpaperCoordinatorService.ShouldRunAutoUpdate(s, new DateTime(2026, 12, 2, 10, 20, 0)),
            "Next day booting late at 10:20 catches up missed 08:00 update");
    }

    private static void TestAutoCleanupRetentionAndDisableToggle(string tempRoot)
    {
        var dir1080 = Path.Combine(tempRoot, "clean_1080");
        var dir4k = Path.Combine(tempRoot, "clean_4k");
        Directory.CreateDirectory(dir1080);
        Directory.CreateDirectory(dir4k);

        var today = new DateTime(2026, 12, 1);
        var fToday = Path.Combine(dir4k, "2026-12-01_Today_zh-CN_4K.jpg");
        var fDay29Ago = Path.Combine(dir4k, "2026-11-02_BorderlineKept_zh-CN_4K.jpg"); // 30th day inclusive
        var fDay30Ago = Path.Combine(dir1080, "2026-11-01_Expired30_zh-CN_1080P.jpg"); // 31st day -> delete
        var fProtectedOld = Path.Combine(dir4k, "2026-09-15_ActiveProtected_zh-CN_4K.jpg");

        File.WriteAllBytes(fToday, [1, 2, 3]);
        File.WriteAllBytes(fDay29Ago, [1, 2, 3]);
        File.WriteAllBytes(fDay30Ago, [1, 2, 3]);
        File.WriteAllBytes(fProtectedOld, [1, 2, 3]);

        var s = new AppSettings
        {
            Folder1080P = dir1080,
            Folder4K = dir4k,
            AutoCleanupEnabled = false,
            RetentionDays = 30,
            CurrentWallpaperPath = fProtectedOld
        };

        // Disabled -> deletes nothing
        var disabledRes = CleanupService.RunCleanup(s, today);
        Assert(disabledRes.DeletedFilesCount == 0 && File.Exists(fDay30Ago), "Disabled auto-cleanup deletes zero files");

        // Enabled (keep 30 days) -> deletes fDay30Ago, keeps fToday, fDay29Ago, and active fProtectedOld
        s.AutoCleanupEnabled = true;
        var enabledRes = CleanupService.RunCleanup(s, today);
        Assert(enabledRes.DeletedFilesCount == 1 && !File.Exists(fDay30Ago), "Auto-cleanup deletes wallpaper older than 30 days");
        Assert(File.Exists(fToday) && File.Exists(fDay29Ago), "Auto-cleanup keeps wallpapers within recent 30 days");
        Assert(File.Exists(fProtectedOld), "Auto-cleanup protects currently active wallpaper");
    }

    private static void TestHistoryFolderDiscovery(string tempRoot)
    {
        var d1080 = Path.Combine(tempRoot, "hist_1080");
        var d4k = Path.Combine(tempRoot, "hist_4k");
        Directory.CreateDirectory(d1080);
        Directory.CreateDirectory(d4k);

        File.WriteAllBytes(Path.Combine(d1080, "2026-11-29_AutumnLake_zh-CN_1080P.jpg"), [0xFF, 0xD8, 0xFF, 0xE0]);
        File.WriteAllBytes(Path.Combine(d4k, "2026-11-29_AutumnLake_zh-CN_4K.jpg"), [0xFF, 0xD8, 0xFF, 0xE0]);
        File.WriteAllBytes(Path.Combine(d4k, "2026-12-01_WinterPeak_zh-CN_4K.jpg"), [0xFF, 0xD8, 0xFF, 0xE0]);

        var histSvc = new HistoryService(Path.Combine(tempRoot, "hist.json"));
        var items = histSvc.GetAvailableHistory(new AppSettings { Folder1080P = d1080, Folder4K = d4k });

        Assert(items.Count == 2, "HistoryService pairs 1080P & 4K of same date into unified entry");
        Assert(items[0].Date == "2026-12-01" && items[1].ResolutionBadge == "4K + 1080P", "History sorted newest first with accurate resolution badge");
    }

    private static async Task TestPastWallpapersDownloadAsync(string tempRoot)
    {
        var fakeJpeg = new byte[8192];
        fakeJpeg[0] = 0xFF;
        fakeJpeg[1] = 0xD8;
        fakeJpeg[2] = 0xFF;

        using var httpClient = new HttpClient(new MockMultiDayBingHandler(fakeJpeg));
        using var api = new BingApiService(httpClient);

        var pastList = await api.FetchRecentMetadataListAsync("zh-CN", count: 3, includeToday: false);
        Assert(pastList.Count == 3 && pastList[0].Date == "2026-11-30" && pastList[2].Date == "2026-11-28",
            "FetchRecentMetadataListAsync skips today and returns exact past 3 days");

        var s = new AppSettings
        {
            DownloadMode = DownloadResolutionMode.Both,
            Folder1080P = Path.Combine(tempRoot, "past_1080"),
            Folder4K = Path.Combine(tempRoot, "past_4k"),
            Region = "zh-CN"
        };
        var histSvc = new HistoryService(Path.Combine(tempRoot, "past_hist.json"));
        using var coord = new WallpaperCoordinatorService(new SettingsService(Path.Combine(tempRoot, "past_settings.json")), histSvc, api);
        int count = await coord.DownloadPastWallpapersAsync(3, s);
        var savedHistory = histSvc.GetAvailableHistory(s);

        Assert(count == 3 && savedHistory.Count == 3, "DownloadPastWallpapersAsync downloads and imports all past days into History");
    }

    private static void TestFiveLanguagesAndThemes(string tempRoot)
    {
        string[] expectedCodes = ["zh-CN", "zh-TW", "en-US", "ja-JP", "ko-KR"];
        Assert(LanguageOption.Supported.Count == 5 && expectedCodes.All(c => LanguageOption.Supported.Any(x => x.Code == c)),
            "All 5 required languages (zh-CN, zh-TW, en-US, ja-JP, ko-KR) registered");

        string[] sampleKeys =
        [
            "Loc_NavToday", "Loc_NavHistory", "Loc_NavSettings", "Loc_ThemeLight", "Loc_ThemeDark",
            "Loc_BtnDownloadPast", "Loc_SecAboutTitle", "Loc_BtnCheckUpdate", "Loc_TrayExit"
        ];

        foreach (var lang in expectedCodes)
        {
            LocalizationService.ApplyLanguage(lang);
            bool allTranslated = sampleKeys.All(k => !string.IsNullOrWhiteSpace(LocalizationService.Get(k)) && LocalizationService.Get(k) != k);
            Assert(allTranslated, $"Language pack '{lang}' resolves all UI keys cleanly");
        }

        var svc = new SettingsService(Path.Combine(tempRoot, "theme_lang_settings.json"));
        var cfg = svc.Load();
        cfg.Language = "ko-KR";
        cfg.Theme = AppThemeMode.Dark;
        svc.Save(cfg);

        var reloaded = svc.Load();
        Assert(reloaded.Language == "ko-KR" && reloaded.Theme == AppThemeMode.Dark,
            "Selected language and Dark/Light theme persist in settings.json");
    }

    private static void TestGitHubUpdateChecker()
    {
        Assert(!UpdateCheckService.IsNewerVersion("0.2", "v0.1"), "v0.1 is not newer than 0.2");
        Assert(!UpdateCheckService.IsNewerVersion("0.2", "v0.2"), "v0.2 is equal to 0.2");
        Assert(!UpdateCheckService.IsNewerVersion("0.2", "v0.2.0"), "v0.2.0 is equal to 0.2");
        Assert(UpdateCheckService.IsNewerVersion("0.2", "v0.2.1"), "v0.2.1 is newer than 0.2");
        Assert(UpdateCheckService.IsNewerVersion("0.2", "v0.3"), "v0.3 is newer than 0.2");
        Assert(UpdateCheckService.IsNewerVersion("0.2", "v1.0.0"), "v1.0.0 is newer than 0.2");

        const string releaseJson = """
        {
          "tag_name": "v0.3",
          "html_url": "https://github.com/biner6-coder/BingDailyWallpaper/releases/tag/v0.3",
          "body": "Added multi-monitor support",
          "assets": [
            {
              "name": "BingDailyWallpaper_v0.3-windows-x64.exe",
              "browser_download_url": "https://github.com/biner6-coder/BingDailyWallpaper/releases/download/v0.3/BingDailyWallpaper_v0.3-windows-x64.exe"
            }
          ]
        }
        """;

        var parsed = UpdateCheckService.ParseGitHubReleaseJson(releaseJson, "0.2");
        Assert(parsed.HasUpdate && parsed.LatestTag == "v0.3" && parsed.ReleaseNotes.Contains("multi-monitor"),
            "GitHub release JSON parsed accurately for v0.3 update");
    }

    private sealed class MockMultiDayBingHandler(byte[] jpegBytes) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri?.ToString() ?? string.Empty;
            if (uri.Contains("HPImageArchive.aspx", StringComparison.OrdinalIgnoreCase))
            {
                const string json = """
                {
                  "images": [
                    {"enddate":"20261201","urlbase":"/th?id=OHR.D0","title":"今日壁纸","copyright":"© Bing"},
                    {"enddate":"20261130","urlbase":"/th?id=OHR.D1","title":"前1天壁纸","copyright":"© Bing"},
                    {"enddate":"20261129","urlbase":"/th?id=OHR.D2","title":"前2天壁纸","copyright":"© Bing"},
                    {"enddate":"20261128","urlbase":"/th?id=OHR.D3","title":"前3天壁纸","copyright":"© Bing"}
                  ]
                }
                """;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(jpegBytes)
            });
        }
    }

    private sealed class MockBingHandler(byte[] jpegBytes) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri?.ToString() ?? string.Empty;
            if (uri.Contains("HPImageArchive.aspx", StringComparison.OrdinalIgnoreCase))
            {
                const string json = """
                {"images":[{"enddate":"20261201","urlbase":"/th?id=OHR.Test_ZH-CN123","title":"测试壁纸","copyright":"测试版权 (© Microsoft)"}]}
                """;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(jpegBytes)
            });
        }
    }
}
