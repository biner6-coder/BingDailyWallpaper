using System.IO;
using System.Net.NetworkInformation;
using BingDailyWallpaper.Models;
using Microsoft.Win32;

namespace BingDailyWallpaper.Services;

public enum UpdateTriggerSource
{
    Manual = 0,
    StartupDelay = 1,
    DailySchedule = 2
}

public sealed class WallpaperCoordinatorService : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly HistoryService _historyService;
    private readonly BingApiService _bingApiService;
    private readonly SemaphoreSlim _updateGate = new(1, 1);
    private readonly System.Threading.Timer _schedulerTimer;
    private System.Threading.Timer? _startupDelayTimer;

    private DateTime _nextAllowedAutoRetry = DateTime.MinValue;
    private string _lastStatusKey = "Loc_StatusReady";
    private object[] _lastStatusArgs = [];
    private bool _isBusyState;
    private bool _disposed;

    public AppSettings CurrentSettings { get; private set; }

    public event Action<WallpaperMetadata>? WallpaperUpdated;
    public event Action<string, bool>? StatusChanged;

    public WallpaperCoordinatorService(
        SettingsService settingsService,
        HistoryService historyService,
        BingApiService bingApiService,
        bool enableTimers = true)
    {
        _settingsService = settingsService;
        _historyService = historyService;
        _bingApiService = bingApiService;
        CurrentSettings = _settingsService.Load();

        AutoStartService.SyncAutoStart(CurrentSettings.AutoStartWithWindows);

        LocalizationService.LanguageChanged += OnUiLanguageChanged;

        if (enableTimers)
        {
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;

            ArmStartupDelayTimerIfEnabled();
            _schedulerTimer = new System.Threading.Timer(OnSchedulerTick, null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(20));
        }
        else
        {
            _schedulerTimer = new System.Threading.Timer(_ => { }, null, Timeout.Infinite, Timeout.Infinite);
        }
    }

    public static string BuildScheduleTriggerKey(AppSettings settings, DateTime date)
        => $"{date:yyyy-MM-dd}_{settings.FormattedScheduleTime}_{settings.Region}";

    /// <summary>
    /// Evaluates whether the daily scheduled wallpaper change should trigger at `now`.
    /// When triggered, the coordinator always fetches the latest wallpaper from Bing right before changing.
    /// </summary>
    public static bool ShouldRunScheduledUpdate(AppSettings settings, DateTime now)
    {
        if (!settings.DailyScheduleEnabled)
            return false;

        if (now.TimeOfDay < settings.ScheduledTime)
            return false;

        var expectedKey = BuildScheduleTriggerKey(settings, now);
        return !string.Equals(settings.LastScheduledTriggerKey, expectedKey, StringComparison.OrdinalIgnoreCase);
    }

    private void ArmStartupDelayTimerIfEnabled()
    {
        _startupDelayTimer?.Dispose();
        _startupDelayTimer = null;

        if (!CurrentSettings.StartupDelayFetchEnabled)
            return;

        int minutes = Math.Clamp(CurrentSettings.StartupDelayMinutes, 1, 1440);
        LoggerService.Info($"Armed startup delay fetch timer: {minutes} minute(s) after launch");
        _startupDelayTimer = new System.Threading.Timer(
            async _ => await RunStartupDelayFetchAsync().ConfigureAwait(false),
            null,
            TimeSpan.FromMinutes(minutes),
            Timeout.InfiniteTimeSpan);
    }

    private async Task RunStartupDelayFetchAsync()
    {
        if (_disposed || !CurrentSettings.StartupDelayFetchEnabled)
            return;

        LoggerService.Info($"Startup delay ({CurrentSettings.StartupDelayMinutes} min) elapsed -> fetching latest wallpaper");
        var result = await TriggerDailyUpdateAsync(UpdateTriggerSource.StartupDelay).ConfigureAwait(false);
        if (result is null && !_disposed && CurrentSettings.StartupDelayFetchEnabled)
        {
            // Network wasn't ready yet -> retry once after 60 seconds
            _startupDelayTimer?.Dispose();
            _startupDelayTimer = new System.Threading.Timer(
                async _ => await TriggerDailyUpdateAsync(UpdateTriggerSource.StartupDelay).ConfigureAwait(false),
                null,
                TimeSpan.FromSeconds(60),
                Timeout.InfiniteTimeSpan);
        }
    }

    private void OnUiLanguageChanged(string newLanguageCode)
    {
        // Re-emit last status in the newly selected UI language immediately so no previous-language status remains
        NotifyStatusLocalized(_lastStatusKey, _isBusyState, _lastStatusArgs);
    }

    public async Task<WallpaperMetadata?> RefreshDisplayedMetadataLanguageAsync(
        WallpaperMetadata? currentDisplayed,
        string targetUiLanguage,
        CancellationToken cancellationToken = default)
    {
        if (currentDisplayed is null)
            return null;

        try
        {
            var clone = new WallpaperMetadata
            {
                Id = currentDisplayed.Id,
                Date = currentDisplayed.Date,
                Title = currentDisplayed.Title,
                Copyright = currentDisplayed.Copyright,
                CopyrightLink = currentDisplayed.CopyrightLink,
                Region = currentDisplayed.Region,
                UrlBase = currentDisplayed.UrlBase,
                Url1080P = currentDisplayed.Url1080P,
                Url4K = currentDisplayed.Url4K,
                LocalPath1080P = currentDisplayed.LocalPath1080P,
                LocalPath4K = currentDisplayed.LocalPath4K,
                FetchedAt = currentDisplayed.FetchedAt
            };

            await _bingApiService.LocalizeMetadataCaptionsAsync([clone], targetUiLanguage, cancellationToken).ConfigureAwait(false);
            _historyService.Upsert(clone);

            if (_lastStatusKey == "Loc_StatusUpdatedFmt" && _lastStatusArgs.Length >= 2)
            {
                NotifyStatusLocalized("Loc_StatusUpdatedFmt", false, clone.DisplayTitle, _lastStatusArgs[1]);
            }

            return clone;
        }
        catch (Exception ex)
        {
            LoggerService.Warn($"Metadata caption localization refresh skipped: {ex.Message}");
            return currentDisplayed;
        }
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
        bool startupRuleChanged =
            updated.StartupDelayFetchEnabled != CurrentSettings.StartupDelayFetchEnabled ||
            updated.StartupDelayMinutes != CurrentSettings.StartupDelayMinutes;

        updated.Normalize();
        CurrentSettings = updated;
        _settingsService.Save(CurrentSettings);
        AutoStartService.SyncAutoStart(CurrentSettings.AutoStartWithWindows);

        if (startupRuleChanged)
        {
            ArmStartupDelayTimerIfEnabled();
        }

        _nextAllowedAutoRetry = DateTime.MinValue;
        _ = CheckAndRunScheduledUpdateAsync();
    }

    public Task<WallpaperMetadata?> TriggerDailyUpdateAsync(bool isManual, CancellationToken cancellationToken = default)
        => TriggerDailyUpdateAsync(isManual ? UpdateTriggerSource.Manual : UpdateTriggerSource.DailySchedule, cancellationToken);

    public async Task<WallpaperMetadata?> TriggerDailyUpdateAsync(
        UpdateTriggerSource source,
        CancellationToken cancellationToken = default)
    {
        bool isManual = source == UpdateTriggerSource.Manual;
        if (!await _updateGate.WaitAsync(isManual ? TimeSpan.FromSeconds(5) : TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            var settings = CurrentSettings.Clone();
            NotifyStatusLocalized("Loc_StatusFetchingFmt", true, settings.Region);

            // Always fetch the latest metadata from Bing right before changing wallpaper
            var metadata = await _bingApiService.FetchTodayMetadataAsync(
                settings.Region,
                settings.Language,
                cancellationToken).ConfigureAwait(false);

            NotifyStatusLocalized("Loc_StatusDownloadingFmt", true, metadata.DisplayTitle);

            await _bingApiService.DownloadWallpapersAsync(metadata, settings, forceRedownload: false, cancellationToken).ConfigureAwait(false);

            var preferredPath = metadata.PreferredLocalPath;
            if (string.IsNullOrWhiteSpace(preferredPath) || !File.Exists(preferredPath))
            {
                throw new InvalidOperationException("Downloaded wallpaper file missing.");
            }

            WallpaperNativeService.SetDesktopWallpaper(preferredPath);

            var now = DateTime.Now;
            CurrentSettings.CurrentWallpaperPath = preferredPath;
            CurrentSettings.LastAutoUpdateDate = now.ToString("yyyy-MM-dd");
            CurrentSettings.LastAutoUpdateRegion = settings.Region;

            if (source == UpdateTriggerSource.DailySchedule ||
                (settings.DailyScheduleEnabled && now.TimeOfDay >= CurrentSettings.ScheduledTime))
            {
                CurrentSettings.LastAutoUpdateAfterSchedule = true;
                CurrentSettings.LastScheduledTriggerKey = BuildScheduleTriggerKey(CurrentSettings, now);
            }

            _settingsService.Save(CurrentSettings);
            _historyService.Upsert(metadata);

            if (CurrentSettings.AutoCleanupEnabled)
            {
                var cleanup = CleanupService.RunCleanup(CurrentSettings);
                if (cleanup.DeletedFilesCount > 0)
                {
                    LoggerService.Info($"Auto-cleanup deleted {cleanup.DeletedFilesCount} expired wallpaper(s)");
                }
            }

            var resInfo = metadata.Has4KFile && preferredPath == metadata.LocalPath4K ? "4K UHD" : "1080P";
            NotifyStatusLocalized("Loc_StatusUpdatedFmt", false, metadata.DisplayTitle, resInfo);
            WallpaperUpdated?.Invoke(metadata);
            return metadata;
        }
        catch (Exception ex)
        {
            LoggerService.Error("Failed to update daily wallpaper", ex);
            NotifyStatusLocalized("Loc_StatusFailedFmt", false, ex.Message);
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
                uiLanguage: effectiveSettings.Language,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            int total = items.Count;
            int downloaded = 0;

            for (int i = 0; i < total; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = items[i];
                progress?.Report((i + 1, total));
                NotifyStatusLocalized("Loc_DownloadingPastFmt", true, i + 1, total);

                await _bingApiService.DownloadWallpapersAsync(item, effectiveSettings, forceRedownload: false, cancellationToken).ConfigureAwait(false);
                _historyService.Upsert(item);
                downloaded++;
            }

            NotifyStatusLocalized("Loc_DownloadPastDoneFmt", false, downloaded);
            return downloaded;
        }
        finally
        {
            _updateGate.Release();
        }
    }

    public Task ApplyExistingWallpaperAsync(WallpaperMetadata item, bool? prefer4K = null)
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

        CurrentSettings.CurrentWallpaperPath = target;
        _settingsService.Save(CurrentSettings);
        NotifyStatusLocalized("Loc_StatusSwitchedFmt", false, item.DisplayTitle);
        WallpaperUpdated?.Invoke(item);
        return Task.CompletedTask;
    }

    private void OnSchedulerTick(object? state)
    {
        _ = CheckAndRunScheduledUpdateAsync();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            LoggerService.Info("System resumed from sleep -> checking scheduled wallpaper update");
            _nextAllowedAutoRetry = DateTime.MinValue;
            _ = Task.Delay(TimeSpan.FromSeconds(4)).ContinueWith(_ => CheckAndRunScheduledUpdateAsync());
        }
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
        {
            LoggerService.Info("Network connection restored -> checking scheduled wallpaper update");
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

        if (ShouldRunScheduledUpdate(CurrentSettings, now))
        {
            LoggerService.Info($"Triggering scheduled daily update (now {now:HH:mm:ss}, target {CurrentSettings.FormattedScheduleTime})");
            await TriggerDailyUpdateAsync(UpdateTriggerSource.DailySchedule).ConfigureAwait(false);
        }
    }

    private void NotifyStatusLocalized(string resourceKey, bool isBusy, params object[] args)
    {
        _lastStatusKey = resourceKey;
        _lastStatusArgs = args;
        _isBusyState = isBusy;

        var text = args.Length > 0
            ? LocalizationService.Format(resourceKey, args)
            : LocalizationService.Get(resourceKey);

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
        LocalizationService.LanguageChanged -= OnUiLanguageChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
        _startupDelayTimer?.Dispose();
        _schedulerTimer.Dispose();
        _updateGate.Dispose();
        _bingApiService.Dispose();
    }
}
