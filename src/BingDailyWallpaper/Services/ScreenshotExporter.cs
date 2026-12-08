using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BingDailyWallpaper.Models;

namespace BingDailyWallpaper.Services;

public static class ScreenshotExporter
{
    public static void ExportAll(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var tempDir = Path.Combine(Path.GetTempPath(), $"BDW_Shot_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        AppPaths.DataDirectory = Path.Combine(tempDir, "data");

        try
        {
            ThemeService.ApplyTheme(AppThemeMode.Light);
            LocalizationService.ApplyLanguage("zh-CN");

            var settingsSvc = new SettingsService();
            var settings = settingsSvc.Load();
            var demo1080 = Path.Combine(tempDir, "Pictures", "1080P");
            var demo4K = Path.Combine(tempDir, "Pictures", "4K");
            Directory.CreateDirectory(demo1080);
            Directory.CreateDirectory(demo4K);
            settings.Folder1080P = demo1080;
            settings.Folder4K = demo4K;

            WallpaperMetadata todayMeta;
            try
            {
                using var api = new BingApiService();
                todayMeta = api.FetchTodayMetadataAsync("zh-CN").GetAwaiter().GetResult();
                var dlSettings = settings.Clone();
                dlSettings.Folder1080P = demo1080;
                dlSettings.Folder4K = demo4K;
                api.DownloadWallpapersAsync(todayMeta, dlSettings).GetAwaiter().GetResult();
            }
            catch
            {
                var fallbackPath = Path.Combine(demo4K, "2026-12-01_冬日山川晨曦_zh-CN_4K.jpg");
                CreateScenicImage(fallbackPath, isAurora: false);
                todayMeta = new WallpaperMetadata
                {
                    Id = "2026-12-01_zh-CN",
                    Date = DateTime.Today.ToString("yyyy-MM-dd"),
                    Title = "阿尔卑斯雪峰与云海晨光",
                    Copyright = "冬日清晨阳光映照下的高山雪岭，瑞士 (© Getty Images)",
                    CopyrightLink = "https://cn.bing.com",
                    Region = "zh-CN",
                    LocalPath4K = fallbackPath,
                    LocalPath1080P = fallbackPath
                };
            }

            var secondPath = Path.Combine(demo4K, "2026-11-30_拉普兰雪林极光_zh-CN_4K.jpg");
            CreateScenicImage(secondPath, isAurora: true);
            var yesterdayMeta = new WallpaperMetadata
            {
                Id = "2026-11-30_zh-CN",
                Date = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"),
                Title = "拉普兰雪林极光",
                Copyright = "北极圈针叶林上空舞动的绿色极光，芬兰 (© Microsoft Bing)",
                Region = "zh-CN",
                LocalPath4K = secondPath,
                LocalPath1080P = secondPath,
                FetchedAt = DateTime.Now.AddDays(-1)
            };

            settings.CurrentWallpaperPath = todayMeta.PreferredLocalPath ?? string.Empty;
            settings.LastAutoUpdateDate = DateTime.Today.ToString("yyyy-MM-dd");
            settings.LastAutoUpdateAfterSchedule = true;
            settings.LastAutoUpdateRegion = "zh-CN";
            settingsSvc.Save(settings);

            var histSvc = new HistoryService();
            histSvc.Upsert(yesterdayMeta);
            histSvc.Upsert(todayMeta);

            using var coordinator = new WallpaperCoordinatorService(settingsSvc, histSvc, new BingApiService(), enableTimers: false);
            var mainWin = new MainWindow(coordinator, histSvc, () => { })
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowActivated = false,
                Width = 1060,
                Height = 730
            };

            mainWin.Show();
            mainWin.Measure(new System.Windows.Size(1060, 730));
            mainWin.Arrange(new Rect(0, 0, 1060, 730));
            mainWin.UpdateLayout();

            PumpDispatcher(650);
            SaveWindowContentPng(mainWin, Path.Combine(outputDir, "today.png"), 1060, 730);

            if (mainWin.FindName("NavHistoryRadio") is System.Windows.Controls.RadioButton navHistory)
            {
                navHistory.IsChecked = true;
                PumpDispatcher(650);
                SaveWindowContentPng(mainWin, Path.Combine(outputDir, "history.png"), 1060, 730);
            }

            if (mainWin.FindName("NavSettingsRadio") is System.Windows.Controls.RadioButton navSettings)
            {
                navSettings.IsChecked = true;
                PumpDispatcher(300);
                SaveWindowContentPng(mainWin, Path.Combine(outputDir, "settings.png"), 1060, 730);

                // Also export Dark Theme screenshot!
                if (mainWin.FindName("ThemeDarkRadio") is System.Windows.Controls.RadioButton darkRadio)
                {
                    darkRadio.IsChecked = true;
                    PumpDispatcher(300);
                    SaveWindowContentPng(mainWin, Path.Combine(outputDir, "dark.png"), 1060, 730);
                }
            }

            mainWin.Close();
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void SaveWindowContentPng(Window win, string path, int width, int height)
    {
        win.UpdateLayout();
        var content = (FrameworkElement)win.Content;
        int w = Math.Max(1, (int)Math.Round(content.ActualWidth > 10 ? content.ActualWidth : width));
        int h = Math.Max(1, (int)Math.Round(content.ActualHeight > 10 ? content.ActualHeight : height));

        double scale = 1.5;
        var rtb = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        rtb.Render(content);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    private static void PumpDispatcher(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void CreateScenicImage(string path, bool isAurora)
    {
        using var bmp = new System.Drawing.Bitmap(1920, 1080);
        using var g = System.Drawing.Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
        using var sky = new System.Drawing.Drawing2D.LinearGradientBrush(
            new System.Drawing.Point(0, 0),
            new System.Drawing.Point(isAurora ? 1920 : 0, 1080),
            isAurora ? System.Drawing.Color.FromArgb(6, 28, 48) : System.Drawing.Color.FromArgb(14, 52, 108),
            isAurora ? System.Drawing.Color.FromArgb(16, 185, 129) : System.Drawing.Color.FromArgb(245, 179, 107));
        g.FillRectangle(sky, 0, 0, 1920, 1080);

        if (!isAurora)
        {
            using var sun = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(220, 255, 224, 140));
            g.FillEllipse(sun, 1340, 170, 160, 160);
        }

        using var mtn = new System.Drawing.SolidBrush(isAurora
            ? System.Drawing.Color.FromArgb(12, 20, 35)
            : System.Drawing.Color.FromArgb(24, 42, 72));
        g.FillPolygon(mtn, new System.Drawing.Point[]
        {
            new(0, 1080), new(480, 610), new(980, 870), new(1460, 540), new(1920, 890), new(1920, 1080)
        });
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Jpeg);
    }
}
