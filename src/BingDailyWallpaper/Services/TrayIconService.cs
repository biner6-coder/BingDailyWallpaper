using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows;
using Forms = System.Windows.Forms;

namespace BingDailyWallpaper.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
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
            Text = "BingDailyWallpaper - 必应每日高清壁纸",
            Icon = LoadTrayIcon(),
            Visible = true
        };

        var menu = new Forms.ContextMenuStrip();
        var openItem = new Forms.ToolStripMenuItem("打开主界面", null, (_, _) => _showMainWindow())
        {
            Font = new Font(menu.Font, System.Drawing.FontStyle.Bold)
        };
        var updateItem = new Forms.ToolStripMenuItem("立即获取并更换今日壁纸", null, async (_, _) =>
        {
            try
            {
                await _updateNowAsync();
            }
            catch (Exception ex)
            {
                ShowNotification("更新壁纸失败", ex.Message, Forms.ToolTipIcon.Warning);
            }
        });
        var open1080Item = new Forms.ToolStripMenuItem("打开 1080P 保存文件夹", null, (_, _) => OpenFolderSafe(_get1080Folder()));
        var open4KItem = new Forms.ToolStripMenuItem("打开 4K 保存文件夹", null, (_, _) => OpenFolderSafe(_get4KFolder()));
        var exitItem = new Forms.ToolStripMenuItem("退出程序", null, (_, _) => _exitApplication());

        menu.Items.Add(openItem);
        menu.Items.Add(updateItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(open1080Item);
        menu.Items.Add(open4KItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                _showMainWindow();
            }
        };
        _notifyIcon.DoubleClick += (_, _) => _showMainWindow();
    }

    public void NotifyMinimizedToTray()
    {
        if (_balloonShownOnce)
            return;

        _balloonShownOnce = true;
        ShowNotification("BingDailyWallpaper 正在后台运行", "已最小化到系统托盘，将按设定时间每天自动更换壁纸。", Forms.ToolTipIcon.Info);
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
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
