using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text.Json;
using System.Windows;

namespace BingDailyWallpaper.Uninstaller;

public partial class UninstallWindow : Window
{
    private readonly string? _overrideDir;

    public UninstallWindow(string? overrideDir)
    {
        InitializeComponent();
        _overrideDir = overrideDir;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void OnConfirmUninstallClick(object sender, RoutedEventArgs e)
    {
        bool removeConfig = RemoveConfigCheckBox.IsChecked == true;
        var installDir = !string.IsNullOrWhiteSpace(_overrideDir)
            ? Path.GetFullPath(_overrideDir)
            : AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (!IsRunningAsAdministrator() && RequiresElevationForUninstall(installDir))
        {
            var selfExe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(selfExe) && File.Exists(selfExe))
            {
                try
                {
                    var dirArg = !string.IsNullOrWhiteSpace(_overrideDir) ? $" --dir=\"{_overrideDir}\"" : "";
                    var cfgArg = removeConfig ? " --remove-config" : "";
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = selfExe,
                        Arguments = $"--silent{dirArg}{cfgArg}",
                        UseShellExecute = true,
                        Verb = "runas"
                    });
                    Environment.Exit(0);
                    return;
                }
                catch
                {
                    MessageBox.Show(this, "卸载需要管理员授权，请点击允许继续。", "需要管理员权限", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }
        }

        UninstallBtn.IsEnabled = false;
        CancelBtn.IsEnabled = false;
        RemoveConfigCheckBox.IsEnabled = false;
        MessageText.Text = "正在移除程序文件、快捷方式及控制面板注册项，请稍候...";

        await Task.Run(() => App.ExecuteUninstall(_overrideDir, removeConfig));

        MessageBox.Show(
            this,
            "BingDailyWallpaper 已成功从您的电脑卸载！",
            "卸载完成",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        Environment.Exit(0);
    }

    private static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static bool RequiresElevationForUninstall(string installDir)
    {
        try
        {
            var manifestPath = Path.Combine(installDir, "install-info.json");
            if (File.Exists(manifestPath))
            {
                var manifest = JsonSerializer.Deserialize<InstallManifest>(File.ReadAllText(manifestPath));
                if (string.Equals(manifest?.RegistryScope, "HKLM", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            var probe = Path.Combine(installDir, $".bdw_uninst_probe_{Guid.NewGuid():N}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return false;
        }
        catch
        {
            return true;
        }
    }
}
