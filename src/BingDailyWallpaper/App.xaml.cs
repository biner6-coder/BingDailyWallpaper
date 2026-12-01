using System.Threading;
using System.Windows;
using BingDailyWallpaper.Services;

namespace BingDailyWallpaper;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\BingDailyWallpaper_SingleInstance_Mutex_v01";
    private const string ActivateEventName = @"Local\BingDailyWallpaper_Activate_Event_v01";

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
            LoggerService.Error("未处理的 UI 异常", args.Exception);
            args.Handled = true;
        };

        AppPaths.EnsureDataDirectories();
        LoggerService.Info("BingDailyWallpaper v0.1 启动");

        var settingsService = new SettingsService();
        _historyService = new HistoryService();
        var bingApi = new BingApiService();
        _coordinator = new WallpaperCoordinatorService(settingsService, _historyService, bingApi);

        _mainWindow = new MainWindow(_coordinator, _historyService, RequestTrueExit);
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
            LoggerService.Info("以开机静默模式驻留系统托盘运行");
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
            LoggerService.Warn($"初始化单实例唤醒监听失败: {ex.Message}");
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
        LoggerService.Info("正在退出 BingDailyWallpaper");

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
