using System.IO;
using System.Net.NetworkInformation;
using BingDailyWallpaper.Models;
using Microsoft.Win32;

namespace BingDailyWallpaper.Services;

public sealed class WallpaperCoordinatorService : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly HistoryService _historyService;
    private readonly BingApiService _bingApiService;
    private readonly SemaphoreSlim _updateGate = new(1, 1);
    private readonly System.Threading.Timer _schedulerTimer;

    private DateTime _nextAllowedAutoRetry = DateTime.MinValue;
    private bool _disposed;

    public AppSettings CurrentSettings { get; private set; }

    public event Action<WallpaperMetadata>? WallpaperUpdated;
    public event Action<string, bool>? StatusChanged;

    public WallpaperCoordinatorService(
        SettingsService settingsService,
        HistoryService historyService,
        BingApiService bingApiService)
    {
        _settingsService = settingsService;
        _historyService = historyService;
        _bingApiService = bingApiService;
        CurrentSettings = _settingsService.Load();

        AutoStartService.SyncAutoStart(CurrentSettings.AutoStartWithWindows);

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;

        // Check schedule every 20 seconds, starting 2 seconds after startup
        _schedulerTimer = new System.Threading.Timer(OnSchedulerTick, null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(20));
    }

    /// <summary>
    /// Pure scheduling rule:
    /// 1. First-ever run (never fetched before): fetch immediately so user sees today's wallpaper right away.
    /// 2. If local time >= ScheduledTime (e.g. 08:00, or 09:30 when PC booted late after missing 08:00):
    ///    run if today hasn't been updated at/after ScheduledTime for the current Region.
    /// </summary>
    public static bool ShouldRunAutoUpdate(AppSettings settings, DateTime now)
    {
        var today = now.ToString("yyyy-MM-dd");

        // Brand-new installation: fetch once immediately even if before 08:00 AM
        if (string.IsNullOrWhiteSpace(settings.LastAutoUpdateDate))
        {
            return true;
        }

        // Reach or pass scheduled time (covers exact 08:00 trigger AND missed-time catch-up after boot/wake)
        if (now.TimeOfDay >= settings.ScheduledTime)
        {
            bool updatedTodayForSameRegion =
                string.Equals(settings.LastAutoUpdateDate, today, StringComparison.Ordinal) &&
                settings.LastAutoUpdateAfterSchedule &&
                string.Equals(settings.LastAutoUpdateRegion, settings.Region, StringComparison.OrdinalIgnoreCase);

            return !updatedTodayForSameRegion;
        }

        return false;
    }

    public void UpdateSettings(AppSettings updated)
    {
        updated.Normalize();
        CurrentSettings = updated;
        _settingsService.Save(CurrentSettings);
        AutoStartService.SyncAutoStart(CurrentSettings.AutoStartWithWindows);

        // Reset retry backoff so newly saved schedule/region takes effect promptly
        _nextAllowedAutoRetry = DateTime.MinValue;
        _ = CheckAndRunScheduledUpdateAsync();
    }

    public async Task<WallpaperMetadata?> TriggerDailyUpdateAsync(bool isManual, CancellationToken cancellationToken = default)
    {
        if (!await _updateGate.WaitAsync(isManual ? TimeSpan.FromSeconds(5) : TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
        {
            if (isManual)
                NotifyStatus("正在执行壁纸更新任务，请稍候...", false);
            return null;
        }

        try
        {
            var settings = CurrentSettings.Clone();
            NotifyStatus($"正在从微软必应 ({settings.Region}) 获取今日高清壁纸...", true);

            var metadata = await _bingApiService.FetchTodayMetadataAsync(settings.Region, cancellationToken).ConfigureAwait(false);
            NotifyStatus($"正在下载壁纸《{metadata.DisplayTitle}》...", true);

            await _bingApiService.DownloadWallpapersAsync(metadata, settings, forceRedownload: false, cancellationToken).ConfigureAwait(false);

            // Preferred wallpaper when Both are downloaded is 4K per user requirement
            var preferredPath = metadata.PreferredLocalPath;
            if (string.IsNullOrWhiteSpace(preferredPath) || !File.Exists(preferredPath))
            {
                throw new InvalidOperationException("壁纸下载完成但未找到本地图片文件。");
            }

            WallpaperNativeService.SetDesktopWallpaper(preferredPath);

            if (settings.SyncLockScreen)
            {
                await WallpaperNativeService.SetLockScreenWallpaperAsync(preferredPath, cancellationToken).ConfigureAwait(false);
            }

            var now = DateTime.Now;
            CurrentSettings.CurrentWallpaperPath = preferredPath;
            CurrentSettings.LastAutoUpdateDate = now.ToString("yyyy-MM-dd");
            CurrentSettings.LastAutoUpdateRegion = settings.Region;
            if (now.TimeOfDay >= CurrentSettings.ScheduledTime)
            {
                CurrentSettings.LastAutoUpdateAfterSchedule = true;
            }
            else if (!string.Equals(CurrentSettings.LastAutoUpdateDate, settings.LastAutoUpdateDate, StringComparison.Ordinal))
            {
                CurrentSettings.LastAutoUpdateAfterSchedule = false;
            }
            _settingsService.Save(CurrentSettings);

            _historyService.Upsert(metadata);

            if (CurrentSettings.AutoCleanupEnabled)
            {
                var cleanup = CleanupService.RunCleanup(CurrentSettings);
                if (cleanup.DeletedFilesCount > 0)
                {
                    LoggerService.Info($"已完成自动清理：共删除 {cleanup.DeletedFilesCount} 张过期壁纸");
                }
            }

            var resInfo = metadata.Has4KFile && preferredPath == metadata.LocalPath4K ? "4K UHD" : "1080P";
            NotifyStatus($"壁纸已更新为《{metadata.DisplayTitle}》({resInfo})", false);
            WallpaperUpdated?.Invoke(metadata);
            return metadata;
        }
        catch (Exception ex)
        {
            LoggerService.Error("更新每日壁纸失败", ex);
            NotifyStatus($"更新失败：{ex.Message}", false);
            if (isManual)
            {
                throw;
            }
            // Back off 60s before next automatic retry (e.g. waiting for Wi-Fi after boot)
            _nextAllowedAutoRetry = DateTime.Now.AddSeconds(60);
            return null;
        }
        finally
        {
            _updateGate.Release();
        }
    }

    public async Task ApplyExistingWallpaperAsync(WallpaperMetadata item, bool? prefer4K = null, bool alsoLockScreen = false)
    {
        string? target = null;
        if (prefer4K == true && item.Has4KFile)
            target = item.LocalPath4K;
        else if (prefer4K == false && item.Has1080PFile)
            target = item.LocalPath1080P;
        else
            target = item.PreferredLocalPath;

        if (string.IsNullOrWhiteSpace(target) || !File.Exists(target))
        {
            throw new FileNotFoundException("该历史壁纸的本地文件已被移动或删除。");
        }

        WallpaperNativeService.SetDesktopWallpaper(target);
        if (alsoLockScreen || CurrentSettings.SyncLockScreen)
        {
            await WallpaperNativeService.SetLockScreenWallpaperAsync(target).ConfigureAwait(false);
        }

        CurrentSettings.CurrentWallpaperPath = target;
        _settingsService.Save(CurrentSettings);
        NotifyStatus($"已切换壁纸为《{item.DisplayTitle}》", false);
        WallpaperUpdated?.Invoke(item);
    }

    private void OnSchedulerTick(object? state)
    {
        _ = CheckAndRunScheduledUpdateAsync();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            LoggerService.Info("检测到系统从睡眠/休眠唤醒，检查今日壁纸更新状态...");
            _nextAllowedAutoRetry = DateTime.MinValue;
            _ = Task.Delay(TimeSpan.FromSeconds(4)).ContinueWith(_ => CheckAndRunScheduledUpdateAsync());
        }
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
        {
            LoggerService.Info("检测到网络连接恢复，检查今日壁纸更新状态...");
            _nextAllowedAutoRetry = DateTime.MinValue;
            _ = Task.Delay(TimeSpan.FromSeconds(3)).ContinueWith(_ => CheckAndRunScheduledUpdateAsync());
        }
    }

    public async Task CheckAndRunScheduledUpdateAsync()
    {
        if (_disposed)
            return;

        var now = DateTime.Now;
        if (now < _nextAllowedAutoRetry)
            return;

        if (ShouldRunAutoUpdate(CurrentSettings, now))
        {
            LoggerService.Info($"触发每日定时/补更任务 (当前时间 {now:HH:mm:ss}, 设定时间 {CurrentSettings.FormattedScheduleTime})");
            await TriggerDailyUpdateAsync(isManual: false).ConfigureAwait(false);
        }
    }

    private void NotifyStatus(string text, bool isBusy)
    {
        try
        {
            StatusChanged?.Invoke(text, isBusy);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
        _schedulerTimer.Dispose();
        _updateGate.Dispose();
        _bingApiService.Dispose();
    }
}
