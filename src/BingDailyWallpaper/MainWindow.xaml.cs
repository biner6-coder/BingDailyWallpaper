using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BingDailyWallpaper.Models;
using BingDailyWallpaper.Services;
using Microsoft.Win32;

namespace BingDailyWallpaper;

public partial class MainWindow : Window
{
    private readonly WallpaperCoordinatorService _coordinator;
    private readonly HistoryService _historyService;
    private readonly Action _exitCallback;
    private readonly ObservableCollection<HistoryCardViewModel> _historyItems = [];

    private WallpaperMetadata? _currentDisplayedMetadata;

    public MainWindow(
        WallpaperCoordinatorService coordinator,
        HistoryService historyService,
        Action exitCallback)
    {
        InitializeComponent();

        _coordinator = coordinator;
        _historyService = historyService;
        _exitCallback = exitCallback;

        HistoryItemsControl.ItemsSource = _historyItems;

        PopulateComboBoxes();
        LoadSettingsIntoForm(_coordinator.CurrentSettings);
        UpdateSidebarSummary();

        _coordinator.WallpaperUpdated += OnWallpaperUpdated;
        _coordinator.StatusChanged += OnCoordinatorStatusChanged;

        RefreshHistoryAndInitialPreview();
    }

    private void PopulateComboBoxes()
    {
        for (int h = 0; h < 24; h++)
        {
            HourComboBox.Items.Add($"{h:D2}");
        }

        for (int m = 0; m < 60; m++)
        {
            MinuteComboBox.Items.Add($"{m:D2}");
        }

        RegionComboBox.ItemsSource = RegionOption.SupportedRegions;
    }

    private void LoadSettingsIntoForm(AppSettings s)
    {
        ModeBothRadio.IsChecked = s.DownloadMode == DownloadResolutionMode.Both;
        Mode1080Radio.IsChecked = s.DownloadMode == DownloadResolutionMode.Only1080P;
        Mode4KRadio.IsChecked = s.DownloadMode == DownloadResolutionMode.Only4K;

        Folder1080TextBox.Text = s.Folder1080P;
        Folder4KTextBox.Text = s.Folder4K;

        HourComboBox.SelectedIndex = Math.Clamp(s.UpdateHour, 0, 23);
        MinuteComboBox.SelectedIndex = Math.Clamp(s.UpdateMinute, 0, 59);

        var matchedRegion = RegionOption.SupportedRegions.FirstOrDefault(r =>
            r.Code.Equals(s.Region, StringComparison.OrdinalIgnoreCase)) ?? RegionOption.SupportedRegions[0];
        RegionComboBox.SelectedItem = matchedRegion;

        AutoCleanupCheckBox.IsChecked = s.AutoCleanupEnabled;
        RetentionDaysTextBox.Text = s.RetentionDays.ToString();

        AutoStartCheckBox.IsChecked = s.AutoStartWithWindows;
        MinimizeToTrayCheckBox.IsChecked = s.MinimizeToTrayOnClose;
        SyncLockScreenCheckBox.IsChecked = s.SyncLockScreen;
    }

    private void UpdateSidebarSummary()
    {
        var s = _coordinator.CurrentSettings;
        SidebarScheduleText.Text = $"每日定时：{s.FormattedScheduleTime} ({s.Region})";
    }

    private void RefreshHistoryAndInitialPreview()
    {
        var list = _historyService.GetAvailableHistory(_coordinator.CurrentSettings);
        var currentPath = _coordinator.CurrentSettings.CurrentWallpaperPath;

        _historyItems.Clear();
        foreach (var item in list)
        {
            bool isCurrent = !string.IsNullOrWhiteSpace(currentPath) &&
                             (string.Equals(item.LocalPath4K, currentPath, StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(item.LocalPath1080P, currentPath, StringComparison.OrdinalIgnoreCase));
            var vm = new HistoryCardViewModel(item, isCurrent);
            _historyItems.Add(vm);
            vm.LoadThumbnailAsync();
        }

        HistorySummaryText.Text = $"共找到 {_historyItems.Count} 张本地已下载壁纸（支持一键设为桌面或锁屏壁纸）";
        HistoryEmptyBorder.Visibility = _historyItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryScrollViewer.Visibility = _historyItems.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        if (_currentDisplayedMetadata is null && list.Count > 0)
        {
            var latest = list.FirstOrDefault(x =>
                !string.IsNullOrWhiteSpace(currentPath) &&
                (string.Equals(x.LocalPath4K, currentPath, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(x.LocalPath1080P, currentPath, StringComparison.OrdinalIgnoreCase))) ?? list[0];
            DisplayMetadataOnHero(latest);
        }
    }

    private void DisplayMetadataOnHero(WallpaperMetadata meta)
    {
        _currentDisplayedMetadata = meta;
        var previewPath = meta.PreferredLocalPath;
        var bmp = HistoryCardViewModel.LoadFullPreviewNoLock(previewPath);
        if (bmp is not null)
        {
            TodayPreviewImage.Source = bmp;
            PreviewEmptyPlaceholder.Visibility = Visibility.Collapsed;
        }

        BadgeDateText.Text = string.IsNullOrWhiteSpace(meta.Date) ? DateTime.Today.ToString("yyyy-MM-dd") : meta.Date;
        BadgeResolutionText.Text = meta.ResolutionBadge;
        BadgeRegionText.Text = meta.Region;

        TodayTitleText.Text = meta.DisplayTitle;
        TodayCopyrightText.Text = string.IsNullOrWhiteSpace(meta.Copyright)
            ? $"保存路径：{previewPath}"
            : meta.Copyright;

        OpenCopyrightLinkButton.Visibility = !string.IsNullOrWhiteSpace(meta.CopyrightLink)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnWallpaperUpdated(WallpaperMetadata metadata)
    {
        Dispatcher.BeginInvoke(() =>
        {
            DisplayMetadataOnHero(metadata);
            RefreshHistoryAndInitialPreview();
        });
    }

    private void OnCoordinatorStatusChanged(string status, bool isBusy)
    {
        Dispatcher.BeginInvoke(() =>
        {
            SidebarStatusText.Text = status;
            TodaySubHeaderText.Text = status;
            UpdateNowButton.IsEnabled = !isBusy;
            UpdateNowButton.Content = isBusy ? "正在获取并下载..." : "立即获取并更换今日壁纸";
        });
    }

    private void OnNavSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (TodayPage is null || HistoryPage is null || SettingsPage is null)
            return;

        TodayPage.Visibility = NavTodayRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        HistoryPage.Visibility = NavHistoryRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = NavSettingsRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        if (NavHistoryRadio.IsChecked == true)
        {
            RefreshHistoryAndInitialPreview();
        }
    }

    private async void OnUpdateNowClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await _coordinator.TriggerDailyUpdateAsync(isManual: true);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                this,
                $"获取或更换必应壁纸失败：\n{ex.Message}\n\n请检查网络连接后重试。",
                "BingDailyWallpaper",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void OnSetCurrentToLockScreenClick(object sender, RoutedEventArgs e)
    {
        var path = _currentDisplayedMetadata?.PreferredLocalPath ?? _coordinator.CurrentSettings.CurrentWallpaperPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            System.Windows.MessageBox.Show(this, "当前没有可用的本地壁纸图片，请先点击“立即获取并更换今日壁纸”。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ApplyLockScreenNowButton.IsEnabled = false;
        ApplyLockScreenNowButton.Content = "正在设置锁屏...";
        try
        {
            var ok = await WallpaperNativeService.SetLockScreenWallpaperAsync(path);
            SidebarStatusText.Text = ok ? "已成功设置为 Windows 锁屏壁纸" : "锁屏壁纸设置未生效（可能受系统组策略限制）";
        }
        finally
        {
            ApplyLockScreenNowButton.Content = "设为 Windows 锁屏壁纸";
            ApplyLockScreenNowButton.IsEnabled = true;
        }
    }

    private void OnOpenCopyrightLinkClick(object sender, RoutedEventArgs e)
    {
        var link = _currentDisplayedMetadata?.CopyrightLink;
        if (string.IsNullOrWhiteSpace(link))
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = link,
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    private void OnOpen1080FolderClick(object sender, RoutedEventArgs e)
        => OpenDirectoryInExplorer(_coordinator.CurrentSettings.Folder1080P);

    private void OnOpen4KFolderClick(object sender, RoutedEventArgs e)
        => OpenDirectoryInExplorer(_coordinator.CurrentSettings.Folder4K);

    private void OnOpen1080FolderFromSettingsClick(object sender, RoutedEventArgs e)
        => OpenDirectoryInExplorer(Folder1080TextBox.Text);

    private void OnOpen4KFolderFromSettingsClick(object sender, RoutedEventArgs e)
        => OpenDirectoryInExplorer(Folder4KTextBox.Text);

    private void OnBrowse1080FolderClick(object sender, RoutedEventArgs e)
    {
        var picked = PickFolder("选择 1080P 壁纸保存目录", Folder1080TextBox.Text);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            Folder1080TextBox.Text = picked;
        }
    }

    private void OnBrowse4KFolderClick(object sender, RoutedEventArgs e)
    {
        var picked = PickFolder("选择 4K 壁纸保存目录", Folder4KTextBox.Text);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            Folder4KTextBox.Text = picked;
        }
    }

    private void OnResetDefaultFoldersClick(object sender, RoutedEventArgs e)
    {
        Folder1080TextBox.Text = AppSettings.GetDefaultFolder1080P();
        Folder4KTextBox.Text = AppSettings.GetDefaultFolder4K();
    }

    private string? PickFolder(string title, string currentPath)
    {
        var dlg = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(currentPath) && Directory.Exists(currentPath))
        {
            dlg.InitialDirectory = currentPath;
        }

        return dlg.ShowDialog(this) == true ? dlg.FolderName : null;
    }

    private void OnRetentionDaysPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !Regex.IsMatch(e.Text, "^[0-9]+$");
    }

    private void OnRunCleanupNowClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(RetentionDaysTextBox.Text.Trim(), out int days) || days < 1 || days > 3650)
        {
            System.Windows.MessageBox.Show(this, "请输入有效的保留天数（1 ~ 3650 之间的整数）。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var res = CleanupService.ExecuteCleanupForRetention(
            [Folder1080TextBox.Text.Trim(), Folder4KTextBox.Text.Trim()],
            days,
            _coordinator.CurrentSettings.CurrentWallpaperPath,
            DateTime.Today);

        RefreshHistoryAndInitialPreview();
        var mb = res.FreedBytes / (1024.0 * 1024.0);
        System.Windows.MessageBox.Show(
            this,
            res.DeletedFilesCount > 0
                ? $"清理完成：已删除 {res.DeletedFilesCount} 张超过 {days} 天的旧壁纸（释放 {mb:F2} MB 空间）。"
                : $"当前没有超过 {days} 天的过期壁纸需要清理。",
            "自动清理",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        var folder1080 = Folder1080TextBox.Text.Trim();
        var folder4K = Folder4KTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(folder1080) || string.IsNullOrWhiteSpace(folder4K))
        {
            System.Windows.MessageBox.Show(this, "1080P 和 4K 保存路径不能为空。", "设置校验", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int retentionDays = _coordinator.CurrentSettings.RetentionDays;
        if (AutoCleanupCheckBox.IsChecked == true)
        {
            if (!int.TryParse(RetentionDaysTextBox.Text.Trim(), out retentionDays) || retentionDays < 1 || retentionDays > 3650)
            {
                System.Windows.MessageBox.Show(this, "自动清理保留天数请输入 1 ~ 3650 之间的整数。", "设置校验", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        else if (int.TryParse(RetentionDaysTextBox.Text.Trim(), out int parsedInactive) && parsedInactive >= 1)
        {
            retentionDays = parsedInactive;
        }

        try
        {
            Directory.CreateDirectory(folder1080);
            Directory.CreateDirectory(folder4K);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"无法创建指定的壁纸保存文件夹：\n{ex.Message}", "路径错误", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var updated = _coordinator.CurrentSettings.Clone();
        updated.DownloadMode = Mode1080Radio.IsChecked == true
            ? DownloadResolutionMode.Only1080P
            : (Mode4KRadio.IsChecked == true ? DownloadResolutionMode.Only4K : DownloadResolutionMode.Both);

        updated.Folder1080P = Path.GetFullPath(folder1080);
        updated.Folder4K = Path.GetFullPath(folder4K);
        updated.UpdateHour = Math.Clamp(HourComboBox.SelectedIndex, 0, 23);
        updated.UpdateMinute = Math.Clamp(MinuteComboBox.SelectedIndex, 0, 59);
        updated.Region = (RegionComboBox.SelectedItem as RegionOption)?.Code ?? "zh-CN";
        updated.AutoCleanupEnabled = AutoCleanupCheckBox.IsChecked == true;
        updated.RetentionDays = retentionDays;
        updated.AutoStartWithWindows = AutoStartCheckBox.IsChecked == true;
        updated.MinimizeToTrayOnClose = MinimizeToTrayCheckBox.IsChecked == true;
        updated.SyncLockScreen = SyncLockScreenCheckBox.IsChecked == true;

        _coordinator.UpdateSettings(updated);
        LoadSettingsIntoForm(_coordinator.CurrentSettings);
        UpdateSidebarSummary();
        RefreshHistoryAndInitialPreview();

        SettingsSavedHintText.Text = $"✓ 设置已于 {DateTime.Now:HH:mm:ss} 保存并生效";
        SettingsSavedHintText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 150, 105));
    }

    private void OnRefreshHistoryClick(object sender, RoutedEventArgs e)
        => RefreshHistoryAndInitialPreview();

    private async void OnHistorySetDesktopClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not HistoryCardViewModel vm)
            return;

        try
        {
            await _coordinator.ApplyExistingWallpaperAsync(vm.Metadata);
            RefreshHistoryAndInitialPreview();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, "切换壁纸失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void OnHistorySetLockScreenClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not HistoryCardViewModel vm)
            return;

        var path = vm.Metadata.PreferredLocalPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            System.Windows.MessageBox.Show(this, "未找到该壁纸图片文件。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var ok = await WallpaperNativeService.SetLockScreenWallpaperAsync(path);
        SidebarStatusText.Text = ok ? $"已将《{vm.Title}》设为锁屏壁纸" : "锁屏壁纸设置未生效";
    }

    private void OnHistoryOpenFileLocationClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not HistoryCardViewModel vm)
            return;

        var path = vm.Metadata.PreferredLocalPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{path}\"",
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    private static void OpenDirectoryInExplorer(string path)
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

    private void OnExitAppClick(object sender, RoutedEventArgs e)
        => _exitCallback();
}
