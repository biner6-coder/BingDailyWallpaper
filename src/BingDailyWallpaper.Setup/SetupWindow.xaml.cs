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
    private string _currentLangCode;
    private Dictionary<string, string> _loc;

    public SetupWindow(SetupOptions? elevatedInitialOptions = null)
    {
        InitializeComponent();

        _currentLangCode = elevatedInitialOptions?.Language ?? SetupLocalization.DetectDefaultLanguage();
        _loc = SetupLocalization.GetTable(_currentLangCode);

        SetupLangComboBox.ItemsSource = SetupLangItem.All;
        SetupLangComboBox.SelectedItem = SetupLangItem.All.FirstOrDefault(x =>
            x.Code.Equals(_currentLangCode, StringComparison.OrdinalIgnoreCase)) ?? SetupLangItem.All[0];

        var defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "BingDailyWallpaper");

        if (elevatedInitialOptions is not null)
        {
            InstallDirTextBox.Text = elevatedInitialOptions.InstallDirectory;
            DesktopShortcutCheckBox.IsChecked = elevatedInitialOptions.CreateDesktopShortcut;
            StartMenuShortcutCheckBox.IsChecked = elevatedInitialOptions.CreateStartMenuShortcut;
            AutoStartCheckBox.IsChecked = elevatedInitialOptions.EnableAutoStart;
            ApplyLanguageStrings();

            Loaded += async (_, _) => await RunInstallationAsync(elevatedInitialOptions);
        }
        else
        {
            InstallDirTextBox.Text = defaultDir;
            ApplyLanguageStrings();
        }
    }

    private void OnSetupLangSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SetupLangComboBox.SelectedItem is not SetupLangItem item)
            return;

        _currentLangCode = item.Code;
        _loc = SetupLocalization.GetTable(_currentLangCode);
        ApplyLanguageStrings();
    }

    private void ApplyLanguageStrings()
    {
        if (_loc is null || HeaderTitleText is null)
            return;

        Title = _loc["WindowTitle"];
        HeaderTitleText.Text = _loc["HeaderTitle"];
        HeaderSubtitleText.Text = _loc["HeaderSubtitle"];
        InstallDirLabelText.Text = _loc["InstallDirLabel"];
        BrowseDirButton.Content = _loc["BrowseBtn"];
        OptionsLabelText.Text = _loc["OptionsLabel"];
        DesktopShortcutCheckBox.Content = _loc["ChkDesktop"];
        StartMenuShortcutCheckBox.Content = _loc["ChkStartMenu"];
        AutoStartCheckBox.Content = _loc["ChkAutoStart"];
        CancelButton.Content = _loc["BtnCancel"];
        LaunchAfterFinishCheckBox.Content = _loc["ChkLaunchNow"];

        if (_installCompleted)
        {
            ProgressHeadlineText.Text = _loc["InstalledTitle"];
            ProgressDetailText.Text = string.Format(_loc["InstalledSubFmt"], _installedDirectory);
            PrimaryActionButton.Content = _loc["BtnFinish"];
        }
        else
        {
            if (_isInstalling)
                ProgressHeadlineText.Text = _loc["InstallingTitle"];
            PrimaryActionButton.Content = _loc["BtnInstall"];
        }

        UpdateDiskSpaceHint(InstallDirTextBox.Text);
    }

    private void OnInstallDirTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateDiskSpaceHint(InstallDirTextBox.Text);
    }

    private void UpdateDiskSpaceHint(string path)
    {
        if (DiskSpaceText is null || _loc is null)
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
                    DiskSpaceText.Text = string.Format(_loc["DiskSpaceFmt"], drive.Name.TrimEnd('\\'), freeGb);
                    return;
                }
            }
        }
        catch
        {
        }

        DiskSpaceText.Text = _loc["DiskSpaceFallback"];
    }

    private void OnBrowseInstallDirClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = _loc["InstallDirLabel"],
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
            System.Windows.MessageBox.Show(this, _loc["ErrEmptyDir"], "BingDailyWallpaper", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var options = new SetupOptions
        {
            InstallDirectory = targetDir,
            Language = _currentLangCode,
            CreateDesktopShortcut = DesktopShortcutCheckBox.IsChecked == true,
            CreateStartMenuShortcut = StartMenuShortcutCheckBox.IsChecked == true,
            EnableAutoStart = AutoStartCheckBox.IsChecked == true
        };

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
                        Arguments = $"--elevated-gui --lang=\"{options.Language}\" --dir=\"{targetDir}\" --desktop={options.CreateDesktopShortcut} --startmenu={options.CreateStartMenuShortcut} --autostart={options.EnableAutoStart}",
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
                        _loc["NeedAdminMsg"],
                        "BingDailyWallpaper",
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
        SetupLangComboBox.IsEnabled = false;
        ConfigStepPanel.Visibility = Visibility.Collapsed;
        ProgressStepPanel.Visibility = Visibility.Visible;
        ProgressHeadlineText.Text = _loc["InstallingTitle"];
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

            SetupLangComboBox.IsEnabled = true;
            ProgressHeadlineText.Text = _loc["InstalledTitle"];
            ProgressDetailText.Text = string.Format(_loc["InstalledSubFmt"], _installedDirectory);
            LaunchAfterFinishCheckBox.Visibility = Visibility.Visible;
            CancelButton.Visibility = Visibility.Collapsed;
            PrimaryActionButton.Content = _loc["BtnFinish"];
            PrimaryActionButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _isInstalling = false;
            SetupLangComboBox.IsEnabled = true;
            ConfigStepPanel.Visibility = Visibility.Visible;
            ProgressStepPanel.Visibility = Visibility.Collapsed;
            PrimaryActionButton.IsEnabled = true;
            CancelButton.IsEnabled = true;

            System.Windows.MessageBox.Show(
                this,
                ex.Message,
                "BingDailyWallpaper",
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
        catch
        {
            return true;
        }
    }
}
