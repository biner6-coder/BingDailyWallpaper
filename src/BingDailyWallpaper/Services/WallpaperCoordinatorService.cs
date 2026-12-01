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

        _schedulerTimer = new System.Threading.Timer(OnSchedulerTick, null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(20));
    }

    public static bool ShouldRunAutoUpdate(AppSettings settings, DateTime now)
    {
        var today = now.ToString("yyyy-MM-dd");

        if (string.IsNullOrWhiteSpace(settings.LastAutoUpdateDate))
        {
            return true;
        }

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

    public void SaveAppearancePreference(string languageCode, AppThemeMode theme)
    {
        CurrentSettings.Language = languageCode;
        CurrentSettings.Theme = theme;
        CurrentSettings.Normalize();
        _settingsService.Save(CurrentSettings);
    }

    public void UpdateSettings(AppSettings updated)
    {
        updated.Normalize();
        CurrentSettings = updated;
        _settingsService.Save(CurrentSettings);
        AutoStartService.SyncAutoStart(CurrentSettings.AutoStartWithWindows);

        _nextAllowedAutoRetry = DateTime.MinValue;
        _ = CheckAndRunScheduledUpdateAsync();
    }

    public async Task<WallpaperMetadata?> TriggerDailyUpdateAsync(bool isManual, CancellationToken cancellationToken = default)
    {
        if (!await _updateGate.WaitAsync(isManual ? TimeSpan.FromSeconds(5) : TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            var settings = CurrentSettings.Clone();
            NotifyStatus(LocalizationService.Format("Loc_StatusFetchingFmt", settings.Region), true);

            var metadata = await _bingApiService.FetchTodayMetadataAsync(settings.Region, cancellationToken).ConfigureAwait(false);
            NotifyStatus(LocalizationService.Format("Loc_StatusDownloadingFmt", metadata.DisplayTitle), true);

            await _bingApiService.DownloadWallpapersAsync(metadata, settings, forceRedownload: false, cancellationToken).ConfigureAwait(false);

            var preferredPath = metadata.PreferredLocalPath;
            if (string.IsNullOrWhiteSpace(preferredPath) || !File.Exists(preferredPath))
            {
                throw new InvalidOperationException("Downloaded wallpaper file missing.");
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
                    LoggerService.Info($"自动清理完成：共删除 {cleanup.DeletedFilesCount} 张过期壁纸");
                }
            }

            var resInfo = metadata.Has4KFile && preferredPath == metadata.LocalPath4K ? "4K UHD" : "1080P";
            NotifyStatus(LocalizationService.Format("Loc_StatusUpdatedFmt", metadata.DisplayTitle, resInfo), false);
            WallpaperUpdated?.Invoke(metadata);
            return metadata;
        }
        catch (Exception ex)
        {
            LoggerService.Error("更新每日壁纸失败", ex);
            NotifyStatus(LocalizationService.Format("Loc_StatusFailedFmt", ex.Message), false);
            if (isManual)
            {
                throw;
            }
            _nextAllowedAutoRetry = DateTime.Now.AddSeconds(60);
            return null;
        }
        finally
        {
            _updateGate.Release();
        }
    }

    public async Task<int> DownloadPastWallpapersAsync(
        int pastDaysCount,
        AppSettings? unsavedFormSettings = null,
        IProgress<(int Current, int Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        await _updateGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var effectiveSettings = (unsavedFormSettings ?? CurrentSettings).Clone();
            effectiveSettings.Normalize();

            var items = await _bingApiService.FetchRecentMetadataListAsync(
                effectiveSettings.Region,
                count: pastDaysCount,
                includeToday: false,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            int total = items.Count;
            int downloaded = 0;

            for (int i = 0; i < total; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = items[i];
                progress?.Report((i + 1, total));
                NotifyStatus(LocalizationService.Format("Loc_DownloadingPastFmt", i + 1, total), true);

                await _bingApiService.DownloadWallpapersAsync(item, effectiveSettings, forceRedownload: false, cancellationToken).ConfigureAwait(false);
                _historyService.Upsert(item);
                downloaded++;
            }

            NotifyStatus(LocalizationService.Format("Loc_DownloadPastDoneFmt", downloaded), false);
            return downloaded;
        }
        finally
        {
            _updateGate.Release();
        }
    }

    public async Task ApplyExistingWallpaperAsync(WallpaperMetadata item, bool? prefer4K = null, bool alsoLockScreen = false)
    {
        string? target;
        if (prefer4K == true && item.Has4KFile)
            target = item.LocalPath4K;
        else if (prefer4K == false && item.Has1080PFile)
            target = item.LocalPath1080P;
        else
            target = item.PreferredLocalPath;

        if (string.IsNullOrWhiteSpace(target) || !File.Exists(target))
        {
            throw new FileNotFoundException("Wallpaper image file not found on disk.");
        }

        WallpaperNativeService.SetDesktopWallpaper(target);
        if (alsoLockScreen || CurrentSettings.SyncLockScreen)
        {
            await WallpaperNativeService.SetLockScreenWallpaperAsync(target).ConfigureAwait(false);
        }

        CurrentSettings.CurrentWallpaperPath = target;
        _settingsService.Save(CurrentSettings);
        NotifyStatus(LocalizationService.Format("Loc_StatusSwitchedFmt", item.DisplayTitle), false);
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
