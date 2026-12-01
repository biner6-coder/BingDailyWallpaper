using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace BingDailyWallpaper.Setup;

public partial class SetupWindow : Window
{
    private bool _installCompleted;
    private bool _isInstalling;
    private string _installedDirectory = string.Empty;

    public SetupWindow(SetupOptions? elevatedInitialOptions = null)
    {
        InitializeComponent();

        var defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "BingDailyWallpaper");

        if (elevatedInitialOptions is not null)
        {
            InstallDirTextBox.Text = elevatedInitialOptions.InstallDirectory;
            DesktopShortcutCheckBox.IsChecked = elevatedInitialOptions.CreateDesktopShortcut;
            StartMenuShortcutCheckBox.IsChecked = elevatedInitialOptions.CreateStartMenuShortcut;
            AutoStartCheckBox.IsChecked = elevatedInitialOptions.EnableAutoStart;
            UpdateDiskSpaceHint(elevatedInitialOptions.InstallDirectory);

            Loaded += async (_, _) => await RunInstallationAsync(elevatedInitialOptions);
        }
        else
        {
            InstallDirTextBox.Text = defaultDir;
            UpdateDiskSpaceHint(defaultDir);
        }
    }

    private void OnInstallDirTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateDiskSpaceHint(InstallDirTextBox.Text);
    }

    private void UpdateDiskSpaceHint(string path)
    {
        if (DiskSpaceText is null)
            return;

        try
        {
            var root = Path.GetPathRoot(path.Trim());
            if (!string.IsNullOrWhiteSpace(root))
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady)
                {
                    double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    DiskSpaceText.Text = $"目标磁盘 ({drive.Name.TrimEnd('\\')}) 可用空间：{freeGb:F1} GB  |  安装后可在“控制面板 -> 卸载程序”中随时卸载";
                    return;
                }
            }
        }
        catch
        {
        }

        DiskSpaceText.Text = "安装后可在 Windows 控制面板“卸载程序”中随时卸载";
    }

    private void OnBrowseInstallDirClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "选择 BingDailyWallpaper 安装目录",
            Multiselect = false
        };

        var current = InstallDirTextBox.Text.Trim();
        var existingParent = Directory.Exists(current) ? current : Path.GetDirectoryName(current);
        if (!string.IsNullOrWhiteSpace(existingParent) && Directory.Exists(existingParent))
        {
            dlg.InitialDirectory = existingParent;
        }

        if (dlg.ShowDialog(this) == true)
        {
            var chosen = dlg.FolderName;
            if (!chosen.EndsWith("BingDailyWallpaper", StringComparison.OrdinalIgnoreCase))
            {
                chosen = Path.Combine(chosen, "BingDailyWallpaper");
            }
            InstallDirTextBox.Text = chosen;
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (_isInstalling)
            return;

        Close();
    }

    private async void OnPrimaryActionClick(object sender, RoutedEventArgs e)
    {
        if (_installCompleted)
        {
            if (LaunchAfterFinishCheckBox.IsChecked == true && !string.IsNullOrWhiteSpace(_installedDirectory))
            {
                InstallerEngine.LaunchInstalledApp(_installedDirectory);
            }
            Close();
            return;
        }

        var targetDir = InstallDirTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            System.Windows.MessageBox.Show(this, "请选择有效的安装目录。", "安装提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var options = new SetupOptions
        {
            InstallDirectory = targetDir,
            CreateDesktopShortcut = DesktopShortcutCheckBox.IsChecked == true,
            CreateStartMenuShortcut = StartMenuShortcutCheckBox.IsChecked == true,
            EnableAutoStart = AutoStartCheckBox.IsChecked == true
        };

        // If target directory requires administrator permission (e.g., C:\Program Files) and not currently elevated, request UAC elevation seamlessly
        if (!App.IsRunningAsAdministrator() && RequiresElevationForDirectory(targetDir))
        {
            var selfExe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(selfExe) && File.Exists(selfExe))
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = selfExe,
                        Arguments = $"--elevated-gui --dir=\"{targetDir}\" --desktop={options.CreateDesktopShortcut} --startmenu={options.CreateStartMenuShortcut} --autostart={options.EnableAutoStart}",
                        UseShellExecute = true,
                        Verb = "runas"
                    };
                    Process.Start(psi);
                    Close();
                    return;
                }
                catch
                {
                    System.Windows.MessageBox.Show(
                        this,
                        "安装到系统受保护目录（如 Program Files）需要管理员权限。您可以重新点击允许授权，或点击“浏览...”选择其他磁盘目录安装。",
                        "需要管理员权限",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }
            }
        }

        await RunInstallationAsync(options);
    }

    private async Task RunInstallationAsync(SetupOptions options)
    {
        _isInstalling = true;
        ConfigStepPanel.Visibility = Visibility.Collapsed;
        ProgressStepPanel.Visibility = Visibility.Visible;
        PrimaryActionButton.IsEnabled = false;
        CancelButton.IsEnabled = false;

        var progress = new Progress<(int Percent, string Message)>(report =>
        {
            InstallProgressBar.Value = report.Percent;
            ProgressDetailText.Text = report.Message;
        });

        try
        {
            await InstallerEngine.InstallAsync(options, progress);
            _installedDirectory = Path.GetFullPath(options.InstallDirectory);
            _installCompleted = true;
            _isInstalling = false;

            ProgressHeadlineText.Text = "✓ BingDailyWallpaper v0.1 安装完成！";
            ProgressDetailText.Text = $"已安装至：{_installedDirectory}";
            LaunchAfterFinishCheckBox.Visibility = Visibility.Visible;
            CancelButton.Visibility = Visibility.Collapsed;
            PrimaryActionButton.Content = "完成";
            PrimaryActionButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _isInstalling = false;
            ConfigStepPanel.Visibility = Visibility.Visible;
            ProgressStepPanel.Visibility = Visibility.Collapsed;
            PrimaryActionButton.IsEnabled = true;
            CancelButton.IsEnabled = true;

            System.Windows.MessageBox.Show(
                this,
                $"安装过程中发生错误：\n{ex.Message}",
                "安装失败",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private static bool RequiresElevationForDirectory(string targetDir)
    {
        try
        {
            var full = Path.GetFullPath(targetDir);
            var existingAncestor = full;
            while (!string.IsNullOrWhiteSpace(existingAncestor) && !Directory.Exists(existingAncestor))
            {
                existingAncestor = Path.GetDirectoryName(existingAncestor);
            }

            if (string.IsNullOrWhiteSpace(existingAncestor))
                return false;

            var probeFile = Path.Combine(existingAncestor, $".bdw_write_test_{Guid.NewGuid():N}");
            File.WriteAllText(probeFile, "");
            File.Delete(probeFile);
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        catch
        {
            return true;
        }
    }
}
