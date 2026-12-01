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
    private bool _suppressAppearanceEvents;
    private bool _isCoordinatorBusy;

    private sealed record PastDaysChoice(int Days, string Label)
    {
        public override string ToString() => Label;
    }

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

        CurrentVersionValueText.Text = $"{AppInfo.AppName} v{AppInfo.Version} ({AppInfo.Architecture})";
        GitHubRepoValueText.Text = AppInfo.GitHubRepoUrl;

        PopulateComboBoxes();
        LoadSettingsIntoForm(_coordinator.CurrentSettings);
        UpdateLocalizedDynamicStrings();

        _coordinator.WallpaperUpdated += OnWallpaperUpdated;
        _coordinator.StatusChanged += OnCoordinatorStatusChanged;
        LocalizationService.LanguageChanged += _ => Dispatcher.BeginInvoke(OnLanguageSwitched);

        RefreshHistoryAndInitialPreview();
    }

    private void PopulateComboBoxes()
    {
        LanguageComboBox.ItemsSource = LanguageOption.Supported;

        for (int h = 0; h < 24; h++)
        {
            HourComboBox.Items.Add($"{h:D2}");
        }

        for (int m = 0; m < 60; m++)
        {
            MinuteComboBox.Items.Add($"{m:D2}");
        }

        RegionComboBox.ItemsSource = RegionOption.SupportedRegions;
        RebuildPastDaysComboBox();
    }

    private void RebuildPastDaysComboBox()
    {
        int prevDays = (PastDaysComboBox.SelectedItem as PastDaysChoice)?.Days ?? 7;
        var choices = new List<PastDaysChoice>
        {
            new(3, LocalizationService.Get("Loc_PastDays3")),
            new(7, LocalizationService.Get("Loc_PastDays7")),
            new(14, LocalizationService.Get("Loc_PastDays14"))
        };
        PastDaysComboBox.ItemsSource = choices;
        PastDaysComboBox.DisplayMemberPath = nameof(PastDaysChoice.Label);
        PastDaysComboBox.SelectedItem = choices.FirstOrDefault(c => c.Days == prevDays) ?? choices[1];
    }

    private void LoadSettingsIntoForm(AppSettings s)
    {
        _suppressAppearanceEvents = true;
        try
        {
            var langOpt = LanguageOption.Supported.FirstOrDefault(l =>
                l.Code.Equals(s.Language, StringComparison.OrdinalIgnoreCase)) ?? LanguageOption.Supported[0];
            LanguageComboBox.SelectedItem = langOpt;

            ThemeLightRadio.IsChecked = s.Theme == AppThemeMode.Light;
            ThemeDarkRadio.IsChecked = s.Theme == AppThemeMode.Dark;
        }
        finally
        {
            _suppressAppearanceEvents = false;
        }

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

    private void OnLanguageSwitched()
    {
        RebuildPastDaysComboBox();
        UpdateLocalizedDynamicStrings();
        RefreshHistoryAndInitialPreview();
    }

    private void UpdateLocalizedDynamicStrings()
    {
        var s = _coordinator.CurrentSettings;
        SidebarScheduleText.Text = LocalizationService.Format("Loc_SidebarScheduleFmt", s.FormattedScheduleTime, s.Region);
        HistorySummaryText.Text = LocalizationService.Format("Loc_HistorySummaryFmt", _historyItems.Count);
        UpdateNowButton.Content = LocalizationService.Get(_isCoordinatorBusy ? "Loc_BtnUpdating" : "Loc_BtnUpdateNow");
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressAppearanceEvents || LanguageComboBox.SelectedItem is not LanguageOption selected)
            return;

        LocalizationService.ApplyLanguage(selected.Code);
        var theme = ThemeDarkRadio.IsChecked == true ? AppThemeMode.Dark : AppThemeMode.Light;
        _coordinator.SaveAppearancePreference(selected.Code, theme);
    }

    private void OnThemeRadioChecked(object sender, RoutedEventArgs e)
    {
        if (_suppressAppearanceEvents)
            return;

        var theme = ThemeDarkRadio.IsChecked == true ? AppThemeMode.Dark : AppThemeMode.Light;
        ThemeService.ApplyTheme(theme, this);
        var lang = (LanguageComboBox.SelectedItem as LanguageOption)?.Code ?? _coordinator.CurrentSettings.Language;
        _coordinator.SaveAppearancePreference(lang, theme);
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

        HistorySummaryText.Text = LocalizationService.Format("Loc_HistorySummaryFmt", _historyItems.Count);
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
            ? $"{previewPath}"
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
            _isCoordinatorBusy = isBusy;
            SidebarStatusText.Text = status;
            TodaySubHeaderText.Text = status;
            UpdateNowButton.IsEnabled = !isBusy;
            UpdateNowButton.Content = LocalizationService.Get(isBusy ? "Loc_BtnUpdating" : "Loc_BtnUpdateNow");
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
                ex.Message,
                AppInfo.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void OnDownloadPastWallpapersClick(object sender, RoutedEventArgs e)
    {
        int days = (PastDaysComboBox.SelectedItem as PastDaysChoice)?.Days ?? 7;

        var tempFormSettings = BuildSettingsFromCurrentForm(showErrorMessages: true);
        if (tempFormSettings is null)
            return;

        DownloadPastButton.IsEnabled = false;
        PastDaysComboBox.IsEnabled = false;

        var progress = new Progress<(int Current, int Total)>(p =>
        {
            DownloadPastButton.Content = LocalizationService.Format("Loc_DownloadingPastFmt", p.Current, p.Total);
        });

        try
        {
            int count = await _coordinator.DownloadPastWallpapersAsync(days, tempFormSettings, progress);
            RefreshHistoryAndInitialPreview();
            System.Windows.MessageBox.Show(
                this,
                LocalizationService.Format("Loc_DownloadPastDoneFmt", count),
                AppInfo.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                this,
                ex.Message,
                AppInfo.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            DownloadPastButton.Content = LocalizationService.Get("Loc_BtnDownloadPast");
            DownloadPastButton.IsEnabled = true;
            PastDaysComboBox.IsEnabled = true;
        }
    }

    private void OnGitHubLinkClick(object sender, MouseButtonEventArgs e)
        => OpenUrlSafe(AppInfo.GitHubRepoUrl);

    private void OnOpenGitHubButtonClick(object sender, RoutedEventArgs e)
        => OpenUrlSafe(AppInfo.GitHubRepoUrl);

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        CheckUpdateButton.IsEnabled = false;
        CheckUpdateButton.Content = LocalizationService.Get("Loc_CheckingUpdate");
        UpdateCheckStatusText.Text = LocalizationService.Get("Loc_CheckingUpdate");

        try
        {
            var result = await UpdateCheckService.CheckLatestReleaseAsync();
            if (result.HasUpdate)
            {
                UpdateCheckStatusText.Text = $"★ {result.LatestTag}";
                var prompt = LocalizationService.Format("Loc_UpdateFoundFmt", result.LatestTag, result.ReleaseNotes);
                var answer = System.Windows.MessageBox.Show(
                    this,
                    prompt,
                    AppInfo.AppName,
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (answer == MessageBoxResult.Yes)
                {
                    OpenUrlSafe(result.DownloadOrReleaseUrl);
                }
            }
            else
            {
                UpdateCheckStatusText.Text = LocalizationService.Format("Loc_UpdateUpToDateFmt", AppInfo.Version);
            }
        }
        catch (Exception ex)
        {
            UpdateCheckStatusText.Text = LocalizationService.Format("Loc_UpdateErrorFmt", ex.Message);
        }
        finally
        {
            CheckUpdateButton.Content = LocalizationService.Get("Loc_BtnCheckUpdate");
            CheckUpdateButton.IsEnabled = true;
        }
    }

    private async void OnSetCurrentToLockScreenClick(object sender, RoutedEventArgs e)
    {
        var path = _currentDisplayedMetadata?.PreferredLocalPath ?? _coordinator.CurrentSettings.CurrentWallpaperPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        ApplyLockScreenNowButton.IsEnabled = false;
        ApplyLockScreenNowButton.Content = LocalizationService.Get("Loc_BtnSettingLockScreen");
        try
        {
            var ok = await WallpaperNativeService.SetLockScreenWallpaperAsync(path);
            SidebarStatusText.Text = LocalizationService.Get(ok ? "Loc_StatusLockOk" : "Loc_StatusLockFail");
        }
        finally
        {
            ApplyLockScreenNowButton.Content = LocalizationService.Get("Loc_BtnSetLockScreen");
            ApplyLockScreenNowButton.IsEnabled = true;
        }
    }

    private void OnOpenCopyrightLinkClick(object sender, RoutedEventArgs e)
    {
        var link = _currentDisplayedMetadata?.CopyrightLink;
        if (!string.IsNullOrWhiteSpace(link))
        {
            OpenUrlSafe(link);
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
        var picked = PickFolder(LocalizationService.Get("Loc_LabelFolder1080"), Folder1080TextBox.Text);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            Folder1080TextBox.Text = picked;
        }
    }

    private void OnBrowse4KFolderClick(object sender, RoutedEventArgs e)
    {
        var picked = PickFolder(LocalizationService.Get("Loc_LabelFolder4K"), Folder4KTextBox.Text);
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
            System.Windows.MessageBox.Show(this, LocalizationService.Get("Loc_ValidationDays"), AppInfo.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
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
                ? LocalizationService.Format("Loc_CleanupDoneFmt", res.DeletedFilesCount, days, mb)
                : LocalizationService.Format("Loc_CleanupNoneFmt", days),
            AppInfo.AppName,
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private AppSettings? BuildSettingsFromCurrentForm(bool showErrorMessages)
    {
        var folder1080 = Folder1080TextBox.Text.Trim();
        var folder4K = Folder4KTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(folder1080) || string.IsNullOrWhiteSpace(folder4K))
        {
            if (showErrorMessages)
                System.Windows.MessageBox.Show(this, LocalizationService.Get("Loc_ValidationEmptyFolder"), AppInfo.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }

        int retentionDays = _coordinator.CurrentSettings.RetentionDays;
        if (AutoCleanupCheckBox.IsChecked == true)
        {
            if (!int.TryParse(RetentionDaysTextBox.Text.Trim(), out retentionDays) || retentionDays < 1 || retentionDays > 3650)
            {
                if (showErrorMessages)
                    System.Windows.MessageBox.Show(this, LocalizationService.Get("Loc_ValidationDays"), AppInfo.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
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
            if (showErrorMessages)
                System.Windows.MessageBox.Show(this, ex.Message, AppInfo.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }

        var updated = _coordinator.CurrentSettings.Clone();
        updated.Language = (LanguageComboBox.SelectedItem as LanguageOption)?.Code ?? updated.Language;
        updated.Theme = ThemeDarkRadio.IsChecked == true ? AppThemeMode.Dark : AppThemeMode.Light;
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
        return updated;
    }

    private void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        var updated = BuildSettingsFromCurrentForm(showErrorMessages: true);
        if (updated is null)
            return;

        ThemeService.ApplyTheme(updated.Theme, this);
        LocalizationService.ApplyLanguage(updated.Language);

        _coordinator.UpdateSettings(updated);
        LoadSettingsIntoForm(_coordinator.CurrentSettings);
        UpdateLocalizedDynamicStrings();
        RefreshHistoryAndInitialPreview();

        SettingsSavedHintText.Text = LocalizationService.Format("Loc_SaveHintSavedFmt", DateTime.Now.ToString("HH:mm:ss"));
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
            System.Windows.MessageBox.Show(this, ex.Message, AppInfo.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void OnHistorySetLockScreenClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not HistoryCardViewModel vm)
            return;

        var path = vm.Metadata.PreferredLocalPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        var ok = await WallpaperNativeService.SetLockScreenWallpaperAsync(path);
        SidebarStatusText.Text = LocalizationService.Get(ok ? "Loc_StatusLockOk" : "Loc_StatusLockFail");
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

    private static void OpenUrlSafe(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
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
