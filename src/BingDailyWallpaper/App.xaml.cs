using System.Threading;
using System.Windows;
using BingDailyWallpaper.Models;
using BingDailyWallpaper.Services;

namespace BingDailyWallpaper;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\BingDailyWallpaper_SingleInstance_Mutex";
    private const string ActivateEventName = @"Local\BingDailyWallpaper_Activate_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _activateEvent;
    private CancellationTokenSource? _ipcCts;

    private WallpaperCoordinatorService? _coordinator;
    private HistoryService? _historyService;
    private TrayIconService? _trayService;
    private MainWindow? _mainWindow;
    private bool _isExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var exportArg = e.Args.FirstOrDefault(a => a.StartsWith("--export-screenshots=", StringComparison.OrdinalIgnoreCase));
        if (exportArg is not null)
        {
            var outDir = exportArg["--export-screenshots=".Length..].Trim('"');
            ScreenshotExporter.ExportAll(outDir);
            Environment.Exit(0);
            return;
        }

        _instanceMutex = new Mutex(true, SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            try
            {
                using var evt = EventWaitHandle.OpenExisting(ActivateEventName);
                evt.Set();
            }
            catch
            {
            }
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            LoggerService.Error("Unhandled UI exception", args.Exception);
            args.Handled = true;
        };

        AppPaths.EnsureDataDirectories();
        LoggerService.Info($"BingDailyWallpaper v{AppInfo.Version} started");

        var settingsService = new SettingsService();
        var initialSettings = settingsService.Load();

        // Apply saved theme and language BEFORE creating UI controls
        ThemeService.ApplyTheme(initialSettings.Theme);
        LocalizationService.ApplyLanguage(initialSettings.Language);

        _historyService = new HistoryService();
        var bingApi = new BingApiService();
        _coordinator = new WallpaperCoordinatorService(settingsService, _historyService, bingApi);

        _mainWindow = new MainWindow(_coordinator, _historyService, RequestTrueExit);
        _mainWindow.SourceInitialized += (_, _) =>
        {
            ThemeService.ApplyWindowTitleBarTheme(_mainWindow, _coordinator.CurrentSettings.Theme == AppThemeMode.Dark);
        };
        _mainWindow.Closing += (_, cancelArgs) =>
        {
            if (!_isExiting && _coordinator.CurrentSettings.MinimizeToTrayOnClose)
            {
                cancelArgs.Cancel = true;
                _mainWindow.Hide();
                _trayService?.NotifyMinimizedToTray();
            }
        };

        _trayService = new TrayIconService(
            showMainWindow: ShowAndActivateMainWindow,
            updateNowAsync: () => _coordinator.TriggerDailyUpdateAsync(isManual: true),
            get1080Folder: () => _coordinator.CurrentSettings.Folder1080P,
            get4KFolder: () => _coordinator.CurrentSettings.Folder4K,
            exitApplication: RequestTrueExit);

        StartActivationListener();

        bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase) ||
                                              a.Equals("-minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            ShowAndActivateMainWindow();
        }
        else
        {
            LoggerService.Info("Running minimized in system tray");
        }
    }

    private void StartActivationListener()
    {
        try
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            _ipcCts = new CancellationTokenSource();
            var token = _ipcCts.Token;

            Task.Run(() =>
            {
                while (!token.IsCancellationRequested)
                {
                    int signaled = WaitHandle.WaitAny([_activateEvent, token.WaitHandle]);
                    if (signaled == 0)
                    {
                        Dispatcher.BeginInvoke(ShowAndActivateMainWindow);
                    }
                }
            }, token);
        }
        catch (Exception ex)
        {
            LoggerService.Warn($"Single-instance IPC listener warning: {ex.Message}");
        }
    }

    public void ShowAndActivateMainWindow()
    {
        if (_mainWindow is null)
            return;

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        ThemeService.ApplyWindowTitleBarTheme(_mainWindow, _coordinator?.CurrentSettings.Theme == AppThemeMode.Dark);
        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    public void RequestTrueExit()
    {
        if (_isExiting)
            return;

        _isExiting = true;
        LoggerService.Info("Exiting BingDailyWallpaper");

        try { _ipcCts?.Cancel(); } catch { }
        try { _trayService?.Dispose(); } catch { }
        try { _coordinator?.Dispose(); } catch { }
        try { _activateEvent?.Dispose(); } catch { }
        try
        {
            _instanceMutex?.ReleaseMutex();
            _instanceMutex?.Dispose();
        }
        catch
        {
        }

        Shutdown(0);
    }
}
