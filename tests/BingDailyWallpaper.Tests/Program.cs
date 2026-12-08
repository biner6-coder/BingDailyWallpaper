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
        Console.WriteLine("=== Running BingDailyWallpaper v0.3 Automated Test Suite ===");

        var tempRoot = Path.Combine(Path.GetTempPath(), $"BDW_Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        AppPaths.DataDirectory = Path.Combine(tempRoot, "appdata");

        try
        {
            TestDefaultAndCustomSettings(tempRoot);
            TestBingJsonParsingAndRowInfoPlaceholder();
            await TestDownloadModesAndPreferred4KAsync(tempRoot);
            await TestPastWallpapersDownloadAsync(tempRoot);
            TestSchedulePreFetchAndManualTimeChange();
            TestAutoCleanupRetentionAndDisableToggle(tempRoot);
            TestHistoryFolderDiscovery(tempRoot);
            await TestFiveLanguagesWallpaperInfoPurityAsync(tempRoot);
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
        Assert(def.StartupDelayFetchEnabled && def.StartupDelayMinutes == 1, "Default startup delay fetch is enabled (1 minute)");
        Assert(def.DailyScheduleEnabled && def.UpdateHour == 8 && def.UpdateMinute == 0 && def.FormattedScheduleTime == "08:00", "Default daily schedule is enabled at 08:00");
        Assert(def.Region == "zh-CN", "Default Bing region is zh-CN");
        Assert(def.AutoCleanupEnabled && def.RetentionDays == 30, "Default auto cleanup is enabled with 30 days retention");

        def.Folder1080P = Path.Combine(tempRoot, "CustomA_1080");
        def.Folder4K = Path.Combine(tempRoot, "CustomB_4K");
        def.DownloadMode = DownloadResolutionMode.Only4K;
        def.StartupDelayFetchEnabled = true;
        def.StartupDelayMinutes = 5;
        def.DailyScheduleEnabled = true;
        def.UpdateHour = 18;
        def.UpdateMinute = 45;
        def.Region = "ko-KR";
        def.AutoCleanupEnabled = false;
        def.RetentionDays = 15;
        svc.Save(def);

        var reloaded = svc.Load();
        Assert(reloaded.Folder1080P == def.Folder1080P && reloaded.Folder4K == def.Folder4K, "Independent 1080P and 4K folder paths persist");
        Assert(reloaded.StartupDelayFetchEnabled && reloaded.StartupDelayMinutes == 5, "Startup X-minute delay persists");
        Assert(reloaded.DailyScheduleEnabled && reloaded.FormattedScheduleTime == "18:45", "Manual daily change time persists");
        Assert(reloaded.Region == "ko-KR" && !reloaded.AutoCleanupEnabled && reloaded.RetentionDays == 15, "Region and cleanup settings persist");
    }

    private static void TestBingJsonParsingAndRowInfoPlaceholder()
    {
        const string sampleJson = """
        {
          "images": [
            {
              "startdate": "20261130",
              "fullstartdate": "202611301600",
              "enddate": "20261201",
              "url": "/th?id=OHR.SnowyPeaks_ZH-CN889900_UHD.jpg",
              "urlbase": "/th?id=OHR.SnowyPeaks_ZH-CN889900",
              "copyright": "阿尔卑斯山脉晨曦，瑞士 (© Demo Photo/Getty Images)",
              "copyrightlink": "/search?q=%E9%98%BF%E5%B0%94%E5%8D%91%E6%96%AF",
              "title": "雪峰晨光: 冬季?"
            }
          ]
        }
        """;

        var meta = BingApiService.ParseArchiveJson(sampleJson, "https://cn.bing.com", "zh-CN");
        Assert(meta is not null && meta.ExtractAssetKey() == "OHR.SnowyPeaks", "Bing archive JSON parsed with canonical OHR asset key");
        Assert(meta!.Url1080P == "https://cn.bing.com/th?id=OHR.SnowyPeaks_ZH-CN889900_1920x1080.jpg", "1080P URL constructed");
        Assert(meta.Url4K == "https://cn.bing.com/th?id=OHR.SnowyPeaks_ZH-CN889900_UHD.jpg", "4K UHD URL constructed");

        // Test ROW placeholder title="Info" fix (e.g. ko-KR / zh-TW / en-WW)
        const string rowJson = """
        {
          "images": [
            {
              "enddate": "20261208",
              "urlbase": "/th?id=OHR.BNPsunrise_ROW9591741388",
              "copyright": "Moraine Lake, Banff National Park, Canada (© sara_winter/Getty Images)",
              "title": "Info"
            }
          ]
        }
        """;
        var rowMeta = BingApiService.ParseArchiveJson(rowJson, "https://www.bing.com", "ko-KR");
        Assert(rowMeta is not null && rowMeta.Title == "Moraine Lake, Banff National Park, Canada",
            "ROW 'Info' placeholder stripped and replaced with clean scenic location headline");
    }

    private static async Task TestDownloadModesAndPreferred4KAsync(string tempRoot)
    {
        var fakeJpeg = new byte[8192];
        fakeJpeg[0] = 0xFF;
        fakeJpeg[1] = 0xD8;
        fakeJpeg[2] = 0xFF;

        using var httpClient = new HttpClient(new MockMultiMarketBingHandler(fakeJpeg));
        using var api = new BingApiService(httpClient);

        var settings = new AppSettings
        {
            DownloadMode = DownloadResolutionMode.Both,
            Folder1080P = Path.Combine(tempRoot, "dl_1080"),
            Folder4K = Path.Combine(tempRoot, "dl_4k"),
            Region = "zh-CN",
            Language = "zh-CN"
        };

        var meta = await api.FetchTodayMetadataAsync("zh-CN", "zh-CN");
        await api.DownloadWallpapersAsync(meta, settings);

        Assert(meta.Has1080PFile && meta.Has4KFile, "Both 1080P and 4K files downloaded to separate folders");
        Assert(meta.PreferredLocalPath == meta.LocalPath4K, "When Both downloaded, PreferredLocalPath selects 4K image");
    }

    private static async Task TestPastWallpapersDownloadAsync(string tempRoot)
    {
        var fakeJpeg = new byte[8192];
        fakeJpeg[0] = 0xFF;
        fakeJpeg[1] = 0xD8;
        fakeJpeg[2] = 0xFF;

        using var httpClient = new HttpClient(new MockMultiMarketBingHandler(fakeJpeg));
        using var api = new BingApiService(httpClient);

        var s = new AppSettings
        {
            DownloadMode = DownloadResolutionMode.Both,
            Folder1080P = Path.Combine(tempRoot, "past_1080"),
            Folder4K = Path.Combine(tempRoot, "past_4k"),
            Region = "zh-CN",
            Language = "zh-CN"
        };
        var histSvc = new HistoryService(Path.Combine(tempRoot, "past_hist.json"));
        using var coord = new WallpaperCoordinatorService(
            new SettingsService(Path.Combine(tempRoot, "past_settings.json")),
            histSvc,
            api,
            enableTimers: false);

        int count = await coord.DownloadPastWallpapersAsync(3, s);
        var savedHistory = histSvc.GetAvailableHistory(s);
        Assert(count == 3 && savedHistory.Count == 3, "DownloadPastWallpapersAsync downloads and imports past 3 days into History");
    }

    private static void TestSchedulePreFetchAndManualTimeChange()
    {
        var s = new AppSettings
        {
            DailyScheduleEnabled = true,
            UpdateHour = 8,
            UpdateMinute = 0,
            Region = "zh-CN"
        };

        // 1. Before 08:00 -> does not trigger daily scheduled update (startup X-min timer handles startup separately)
        Assert(!WallpaperCoordinatorService.ShouldRunScheduledUpdate(s, new DateTime(2026, 12, 8, 7, 45, 0)),
            "Before 08:00 waits for manual schedule time");

        // 2. Even if startup-delay fetch ran at 07:31 (setting LastAutoUpdateDate = today), 08:00 STILL triggers scheduled pre-fetch & change!
        s.LastAutoUpdateDate = "2026-12-08";
        Assert(WallpaperCoordinatorService.ShouldRunScheduledUpdate(s, new DateTime(2026, 12, 8, 8, 0, 5)),
            "Reaching 08:00 triggers daily fetch-and-change even after earlier startup-delay fetch");

        // 3. Once 08:00 completed, does not re-trigger for 08:00 on same day
        s.LastScheduledTriggerKey = WallpaperCoordinatorService.BuildScheduleTriggerKey(s, new DateTime(2026, 12, 8));
        Assert(!WallpaperCoordinatorService.ShouldRunScheduledUpdate(s, new DateTime(2026, 12, 8, 12, 0, 0)),
            "Completed 08:00 schedule does not duplicate on same day");

        // 4. User manually changes daily update time to 15:30 -> triggers at 15:30 on same day!
        s.UpdateHour = 15;
        s.UpdateMinute = 30;
        Assert(!WallpaperCoordinatorService.ShouldRunScheduledUpdate(s, new DateTime(2026, 12, 8, 15, 29, 0)),
            "Newly edited 15:30 time waits until 15:30");
        Assert(WallpaperCoordinatorService.ShouldRunScheduledUpdate(s, new DateTime(2026, 12, 8, 15, 30, 0)),
            "Newly edited 15:30 time triggers fetch-and-change at 15:30");

        // 5. Disabled toggle turns off daily scheduled update
        s.DailyScheduleEnabled = false;
        Assert(!WallpaperCoordinatorService.ShouldRunScheduledUpdate(s, new DateTime(2026, 12, 8, 16, 0, 0)),
            "Disabling DailyScheduleEnabled stops scheduled trigger");
    }

    private static void TestAutoCleanupRetentionAndDisableToggle(string tempRoot)
    {
        var dir1080 = Path.Combine(tempRoot, "clean_1080");
        var dir4k = Path.Combine(tempRoot, "clean_4k");
        Directory.CreateDirectory(dir1080);
        Directory.CreateDirectory(dir4k);

        var today = new DateTime(2026, 12, 8);
        var fToday = Path.Combine(dir4k, "2026-12-08_Today_zh-CN_4K.jpg");
        var fExpired = Path.Combine(dir1080, "2026-11-01_Expired_zh-CN_1080P.jpg");
        var fProtected = Path.Combine(dir4k, "2026-09-15_Active_zh-CN_4K.jpg");

        File.WriteAllBytes(fToday, [1, 2, 3]);
        File.WriteAllBytes(fExpired, [1, 2, 3]);
        File.WriteAllBytes(fProtected, [1, 2, 3]);

        var s = new AppSettings
        {
            Folder1080P = dir1080,
            Folder4K = dir4k,
            AutoCleanupEnabled = true,
            RetentionDays = 30,
            CurrentWallpaperPath = fProtected
        };

        var res = CleanupService.RunCleanup(s, today);
        Assert(res.DeletedFilesCount == 1 && !File.Exists(fExpired) && File.Exists(fToday) && File.Exists(fProtected),
            "Auto-cleanup deletes >30d files while keeping recent and active wallpapers");
    }

    private static void TestHistoryFolderDiscovery(string tempRoot)
    {
        var d1080 = Path.Combine(tempRoot, "hist_1080");
        var d4k = Path.Combine(tempRoot, "hist_4k");
        Directory.CreateDirectory(d1080);
        Directory.CreateDirectory(d4k);

        File.WriteAllBytes(Path.Combine(d1080, "2026-12-07_AutumnLake_zh-CN_1080P.jpg"), [0xFF, 0xD8, 0xFF, 0xE0]);
        File.WriteAllBytes(Path.Combine(d4k, "2026-12-07_AutumnLake_zh-CN_4K.jpg"), [0xFF, 0xD8, 0xFF, 0xE0]);

        var histSvc = new HistoryService(Path.Combine(tempRoot, "hist.json"));
        var items = histSvc.GetAvailableHistory(new AppSettings { Folder1080P = d1080, Folder4K = d4k });
        Assert(items.Count == 1 && items[0].ResolutionBadge == "4K + 1080P", "HistoryService pairs 1080P & 4K cleanly");
    }

    private static async Task TestFiveLanguagesWallpaperInfoPurityAsync(string tempRoot)
    {
        var fakeJpeg = new byte[8192];
        fakeJpeg[0] = 0xFF;
        fakeJpeg[1] = 0xD8;
        fakeJpeg[2] = 0xFF;

        using var httpClient = new HttpClient(new MockMultiMarketBingHandler(fakeJpeg));
        using var api = new BingApiService(httpClient);

        // Verify updated label in zh-CN per Requirement 5
        LocalizationService.ApplyLanguage("zh-CN");
        Assert(LocalizationService.Get("Loc_LabelPastWallpapers") == "拉取前几天的壁纸：",
            "zh-CN past wallpapers label updated to '拉取前几天的壁纸：'");

        // 1. zh-CN: pure Simplified Chinese
        var metaZhCn = await api.FetchTodayMetadataAsync("zh-CN", "zh-CN");
        Assert(metaZhCn.DisplayTitle == "北极光之舞" && metaZhCn.DisplayCopyright.Contains("北极光下白雪覆盖的森林"),
            "zh-CN Today Wallpaper Info displays pure Simplified Chinese");

        // 2. zh-TW: pure Traditional Chinese (converted via Win32 LCMapStringEx)
        LocalizationService.ApplyLanguage("zh-TW");
        var metaZhTw = await api.FetchTodayMetadataAsync("zh-CN", "zh-TW");
        Assert(metaZhTw.DisplayTitle == "北極光之舞" && metaZhTw.DisplayCopyright.Contains("覆蓋"),
            "zh-TW Today Wallpaper Info displays pure Traditional Chinese");

        // 3. en-US: pure English even when Region is zh-CN! Zero CJK characters allowed in Title, Copyright, UI keys, or Region dropdown!
        LocalizationService.ApplyLanguage("en-US");
        var metaEn = await api.FetchTodayMetadataAsync("zh-CN", "en-US");
        Assert(!BingApiService.ContainsCjkOrKanaOrHangul(metaEn.DisplayTitle) &&
               !BingApiService.ContainsCjkOrKanaOrHangul(metaEn.DisplayCopyright) &&
               metaEn.DisplayTitle == "Dancing lights of the north",
            $"en-US Today Wallpaper Info is 100% pure English: '{metaEn.DisplayTitle}' | '{metaEn.DisplayCopyright}'");

        bool englishRegionsPure = RegionOption.SupportedRegions.All(r => !BingApiService.ContainsCjkOrKanaOrHangul(r.ToString()));
        Assert(englishRegionsPure, "en-US Region dropdown contains 100% pure English labels (zero Chinese characters)");

        // 4. ja-JP: pure Japanese matched caption
        LocalizationService.ApplyLanguage("ja-JP");
        var metaJa = await api.FetchTodayMetadataAsync("zh-CN", "ja-JP");
        Assert(metaJa.DisplayTitle == "夜空に舞うオーロラ" && metaJa.DisplayCopyright.Contains("オーロラの下に広がる雪の森"),
            "ja-JP Today Wallpaper Info displays pure Japanese caption");

        // 5. ko-KR: zero Chinese characters leaked when switching from zh-CN to ko-KR, and Korea (ko-KR) exists in RegionOption
        LocalizationService.ApplyLanguage("ko-KR");
        var metaKo = await api.FetchTodayMetadataAsync("zh-CN", "ko-KR");
        Assert(!ChineseScriptConverter.ContainsChineseCharacters(metaKo.DisplayTitle) &&
               !ChineseScriptConverter.ContainsChineseCharacters(metaKo.DisplayCopyright) &&
               RegionOption.SupportedRegions.Any(r => r.Code == "ko-KR" && r.ToString().Contains("대한민국")),
            $"ko-KR Today Wallpaper Info has zero Chinese characters ('{metaKo.DisplayTitle}') and native Korean region label");

        // Verify all 5 languages resolve all required v0.3 UI keys
        string[] keys =
        [
            "Loc_SecGeneralTitle", "Loc_SecScheduleTitle", "Loc_SecDownloadTitle", "Loc_SecCleanupTitle", "Loc_SecAboutTitle",
            "Loc_ChkStartupDelayPrefix", "Loc_ChkStartupDelaySuffix", "Loc_ChkDailySchedule", "Loc_LabelPastWallpapers"
        ];
        foreach (var code in new[] { "zh-CN", "zh-TW", "en-US", "ja-JP", "ko-KR" })
        {
            LocalizationService.ApplyLanguage(code);
            Assert(keys.All(k => LocalizationService.Get(k) != k && !string.IsNullOrWhiteSpace(LocalizationService.Get(k))),
                $"All v0.3 UI keys present for '{code}'");
        }

        LocalizationService.ApplyLanguage("zh-CN");
    }

    private static void TestGitHubUpdateChecker()
    {
        Assert(!UpdateCheckService.IsNewerVersion("0.3", "v0.2"), "v0.2 is not newer than 0.3");
        Assert(!UpdateCheckService.IsNewerVersion("0.3", "v0.3"), "v0.3 is equal to 0.3");
        Assert(UpdateCheckService.IsNewerVersion("0.3", "v0.4"), "v0.4 is newer than 0.3");
    }

    private sealed class MockMultiMarketBingHandler(byte[] jpegBytes) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri?.ToString() ?? string.Empty;
            if (uri.Contains("HPImageArchive.aspx", StringComparison.OrdinalIgnoreCase))
            {
                string json;
                if (uri.Contains("mkt=en-", StringComparison.OrdinalIgnoreCase))
                {
                    json = """
                    {
                      "images": [
                        {"enddate":"20261208","urlbase":"/th?id=OHR.LaplandTree_EN-GB111","title":"Dancing lights of the north","copyright":"Snow-covered forest under northern lights, Levi, Lapland, Finland (© Roberto Moiola/Getty Images)"},
                        {"enddate":"20261207","urlbase":"/th?id=OHR.D1_EN-US","title":"Past Day 1","copyright":"Location 1 (© Bing)"},
                        {"enddate":"20261206","urlbase":"/th?id=OHR.D2_EN-US","title":"Past Day 2","copyright":"Location 2 (© Bing)"},
                        {"enddate":"20261205","urlbase":"/th?id=OHR.D3_EN-US","title":"Past Day 3","copyright":"Location 3 (© Bing)"}
                      ]
                    }
                    """;
                }
                else if (uri.Contains("mkt=ja-JP", StringComparison.OrdinalIgnoreCase))
                {
                    json = """
                    {
                      "images": [
                        {"enddate":"20261208","urlbase":"/th?id=OHR.LaplandTree_JA-JP222","title":"夜空に舞うオーロラ","copyright":"オーロラの下に広がる雪の森、レヴィ、ラップランド地方、フィンランド (© Roberto Moiola/Getty Images)"}
                      ]
                    }
                    """;
                }
                else if (uri.Contains("mkt=ko-KR", StringComparison.OrdinalIgnoreCase))
                {
                    json = """
                    {
                      "images": [
                        {"enddate":"20261208","urlbase":"/th?id=OHR.LaplandTree_ROW333","title":"Info","copyright":"Snow-covered forest under northern lights, Levi, Lapland, Finland (© Roberto Moiola/Getty Images)"}
                      ]
                    }
                    """;
                }
                else
                {
                    json = """
                    {
                      "images": [
                        {"enddate":"20261208","urlbase":"/th?id=OHR.LaplandTree_ZH-CN444","title":"北极光之舞","copyright":"北极光下白雪覆盖的森林，莱维，拉普兰，芬兰 (© Roberto Moiola/Getty Images)"},
                        {"enddate":"20261207","urlbase":"/th?id=OHR.D1_ZH-CN","title":"前1天壁纸","copyright":"© Bing"},
                        {"enddate":"20261206","urlbase":"/th?id=OHR.D2_ZH-CN","title":"前2天壁纸","copyright":"© Bing"},
                        {"enddate":"20261205","urlbase":"/th?id=OHR.D3_ZH-CN","title":"前3天壁纸","copyright":"© Bing"}
                      ]
                    }
                    """;
                }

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
