using System.Diagnostics;
using System.Drawing;
using System.IO;
using Forms = System.Windows.Forms;

namespace BingDailyWallpaper.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _openItem;
    private readonly Forms.ToolStripMenuItem _updateItem;
    private readonly Forms.ToolStripMenuItem _open1080Item;
    private readonly Forms.ToolStripMenuItem _open4KItem;
    private readonly Forms.ToolStripMenuItem _exitItem;

    private readonly Action _showMainWindow;
    private readonly Func<Task> _updateNowAsync;
    private readonly Func<string> _get1080Folder;
    private readonly Func<string> _get4KFolder;
    private readonly Action _exitApplication;
    private bool _balloonShownOnce;
    private bool _disposed;

    public TrayIconService(
        Action showMainWindow,
        Func<Task> updateNowAsync,
        Func<string> get1080Folder,
        Func<string> get4KFolder,
        Action exitApplication)
    {
        _showMainWindow = showMainWindow;
        _updateNowAsync = updateNowAsync;
        _get1080Folder = get1080Folder;
        _get4KFolder = get4KFolder;
        _exitApplication = exitApplication;

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = LocalizationService.Get("Loc_TrayTooltip"),
            Icon = LoadTrayIcon(),
            Visible = true
        };

        var menu = new Forms.ContextMenuStrip();
        _openItem = new Forms.ToolStripMenuItem(LocalizationService.Get("Loc_TrayOpen"), null, (_, _) => _showMainWindow())
        {
            Font = new Font(menu.Font, System.Drawing.FontStyle.Bold)
        };
        _updateItem = new Forms.ToolStripMenuItem(LocalizationService.Get("Loc_TrayUpdateNow"), null, async (_, _) =>
        {
            try
            {
                await _updateNowAsync();
            }
            catch (Exception ex)
            {
                ShowNotification("BingDailyWallpaper", ex.Message, Forms.ToolTipIcon.Warning);
            }
        });
        _open1080Item = new Forms.ToolStripMenuItem(LocalizationService.Get("Loc_TrayOpen1080"), null, (_, _) => OpenFolderSafe(_get1080Folder()));
        _open4KItem = new Forms.ToolStripMenuItem(LocalizationService.Get("Loc_TrayOpen4K"), null, (_, _) => OpenFolderSafe(_get4KFolder()));
        _exitItem = new Forms.ToolStripMenuItem(LocalizationService.Get("Loc_TrayExit"), null, (_, _) => _exitApplication());

        menu.Items.Add(_openItem);
        menu.Items.Add(_updateItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_open1080Item);
        menu.Items.Add(_open4KItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                _showMainWindow();
            }
        };
        _notifyIcon.DoubleClick += (_, _) => _showMainWindow();

        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged(string _)
    {
        if (_disposed)
            return;

        var tip = LocalizationService.Get("Loc_TrayTooltip");
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
        _openItem.Text = LocalizationService.Get("Loc_TrayOpen");
        _updateItem.Text = LocalizationService.Get("Loc_TrayUpdateNow");
        _open1080Item.Text = LocalizationService.Get("Loc_TrayOpen1080");
        _open4KItem.Text = LocalizationService.Get("Loc_TrayOpen4K");
        _exitItem.Text = LocalizationService.Get("Loc_TrayExit");
    }

    public void NotifyMinimizedToTray()
    {
        if (_balloonShownOnce)
            return;

        _balloonShownOnce = true;
        ShowNotification(
            LocalizationService.Get("Loc_TrayMinimizedTitle"),
            LocalizationService.Get("Loc_TrayMinimizedBody"),
            Forms.ToolTipIcon.Info);
    }

    public void ShowNotification(string title, string message, Forms.ToolTipIcon icon = Forms.ToolTipIcon.Info)
    {
        if (_disposed)
            return;

        try
        {
            _notifyIcon.ShowBalloonTip(3000, title, message, icon);
        }
        catch
        {
        }
    }

    private static Icon LoadTrayIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (streamInfo?.Stream is not null)
            {
                using var s = streamInfo.Stream;
                return new Icon(s);
            }
        }
        catch
        {
        }

        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
            {
                var extracted = Icon.ExtractAssociatedIcon(exePath);
                if (extracted is not null)
                    return extracted;
            }
        }
        catch
        {
        }

        return SystemIcons.Application;
    }

    private static void OpenFolderSafe(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{path}\"",
                UseShellExecute = true
            });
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
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
