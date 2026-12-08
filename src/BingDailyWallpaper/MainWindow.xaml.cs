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
        LocalizationService.LanguageChanged += lang => Dispatcher.BeginInvoke(() => OnLanguageSwitchedAsync(lang));

        RefreshHistoryAndInitialPreview();
    }

    private void PopulateComboBoxes()
    {
        LanguageComboBox.ItemsSource = LanguageOption.Supported;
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
        PastDaysComboBox.SelectedItem = choices.FirstOrDefault(c => c.Days == prevDays) ?? choices[1];
    }

    private void RefreshRegionComboBoxLocalization()
    {
        var selected = RegionComboBox.SelectedItem as RegionOption;
        RegionComboBox.ItemsSource = null;
        RegionComboBox.ItemsSource = RegionOption.SupportedRegions;
        RegionComboBox.SelectedItem = selected ?? RegionOption.SupportedRegions[0];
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

        AutoStartCheckBox.IsChecked = s.AutoStartWithWindows;
        MinimizeToTrayCheckBox.IsChecked = s.MinimizeToTrayOnClose;

        var matchedRegion = RegionOption.SupportedRegions.FirstOrDefault(r =>
            r.Code.Equals(s.Region, StringComparison.OrdinalIgnoreCase)) ?? RegionOption.SupportedRegions[0];
        RegionComboBox.SelectedItem = matchedRegion;

        StartupDelayCheckBox.IsChecked = s.StartupDelayFetchEnabled;
        StartupDelayMinutesTextBox.Text = s.StartupDelayMinutes.ToString();

        DailyScheduleCheckBox.IsChecked = s.DailyScheduleEnabled;
        ScheduleHourTextBox.Text = $"{Math.Clamp(s.UpdateHour, 0, 23):D2}";
        ScheduleMinuteTextBox.Text = $"{Math.Clamp(s.UpdateMinute, 0, 59):D2}";

        ModeBothRadio.IsChecked = s.DownloadMode == DownloadResolutionMode.Both;
        Mode1080Radio.IsChecked = s.DownloadMode == DownloadResolutionMode.Only1080P;
        Mode4KRadio.IsChecked = s.DownloadMode == DownloadResolutionMode.Only4K;

        Folder1080TextBox.Text = s.Folder1080P;
        Folder4KTextBox.Text = s.Folder4K;

        AutoCleanupCheckBox.IsChecked = s.AutoCleanupEnabled;
        RetentionDaysTextBox.Text = s.RetentionDays.ToString();
    }

    private async void OnLanguageSwitchedAsync(string newLangCode)
    {
        RebuildPastDaysComboBox();
        RefreshRegionComboBoxLocalization();
        UpdateLocalizedDynamicStrings();

        if (_currentDisplayedMetadata is not null)
        {
            // Immediately refresh DisplayTitle/DisplayCopyright (e.g. Traditional Chinese conversion or localized fallback)
            DisplayMetadataOnHero(_currentDisplayedMetadata);

            // Asynchronously fetch pure target-language metadata from Bing if script doesn't match (e.g. English UI replacing Chinese caption)
            var localized = await _coordinator.RefreshDisplayedMetadataLanguageAsync(_currentDisplayedMetadata, newLangCode);
            if (localized is not null)
            {
                DisplayMetadataOnHero(localized);
            }
        }

        RefreshHistoryAndInitialPreview();
    }

    private void UpdateLocalizedDynamicStrings()
    {
        var s = _coordinator.CurrentSettings;
        SidebarScheduleText.Text = s.DailyScheduleEnabled
            ? LocalizationService.Format("Loc_SidebarScheduleFmt", s.FormattedScheduleTime, s.Region)
            : LocalizationService.Format("Loc_SidebarScheduleOffFmt", s.Region);

        HistorySummaryText.Text = LocalizationService.Format("Loc_HistorySummaryFmt", _historyItems.Count);
        UpdateNowButton.Content = LocalizationService.Get(_isCoordinatorBusy ? "Loc_BtnUpdating" : "Loc_BtnUpdateNow");
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressAppearanceEvents || LanguageComboBox.SelectedItem is not LanguageOption selected)
            return;

        var theme = ThemeDarkRadio.IsChecked == true ? AppThemeMode.Dark : AppThemeMode.Light;
        _coordinator.SaveAppearancePreference(selected.Code, theme);
        LocalizationService.ApplyLanguage(selected.Code);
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
            _ = EnsureHeroLocalizedOnStartupAsync(latest);
        }
    }

    private async Task EnsureHeroLocalizedOnStartupAsync(WallpaperMetadata initial)
    {
        var uiLang = _coordinator.CurrentSettings.Language;
        bool needsRefresh =
            (uiLang.Equals("en-US", StringComparison.OrdinalIgnoreCase) &&
             (BingApiService.ContainsCjkOrKanaOrHangul(initial.Title) || BingApiService.ContainsCjkOrKanaOrHangul(initial.Copyright))) ||
            (uiLang.Equals("ko-KR", StringComparison.OrdinalIgnoreCase) &&
             (ChineseScriptConverter.ContainsChineseCharacters(initial.Title) || ChineseScriptConverter.ContainsChineseCharacters(initial.Copyright)));

        if (needsRefresh)
        {
            var updated = await _coordinator.RefreshDisplayedMetadataLanguageAsync(initial, uiLang);
            if (updated is not null)
            {
                await Dispatcher.InvokeAsync(() => DisplayMetadataOnHero(updated));
            }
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
        TodayCopyrightText.Text = string.IsNullOrWhiteSpace(meta.DisplayCopyright)
            ? $"{previewPath}"
            : meta.DisplayCopyright;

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

    private void OnNumericPreviewTextInput(object sender, TextCompositionEventArgs e)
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

        int startupDelayMin = _coordinator.CurrentSettings.StartupDelayMinutes;
        if (StartupDelayCheckBox.IsChecked == true)
        {
            if (!int.TryParse(StartupDelayMinutesTextBox.Text.Trim(), out startupDelayMin) || startupDelayMin < 1 || startupDelayMin > 1440)
            {
                if (showErrorMessages)
                    System.Windows.MessageBox.Show(this, LocalizationService.Get("Loc_ValidationStartupMin"), AppInfo.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
        }
        else if (int.TryParse(StartupDelayMinutesTextBox.Text.Trim(), out int parsedStartupInactive) && parsedStartupInactive >= 1)
        {
            startupDelayMin = Math.Clamp(parsedStartupInactive, 1, 1440);
        }

        int scheduleHour = _coordinator.CurrentSettings.UpdateHour;
        int scheduleMin = _coordinator.CurrentSettings.UpdateMinute;
        if (DailyScheduleCheckBox.IsChecked == true)
        {
            if (!int.TryParse(ScheduleHourTextBox.Text.Trim(), out scheduleHour) || scheduleHour < 0 || scheduleHour > 23 ||
                !int.TryParse(ScheduleMinuteTextBox.Text.Trim(), out scheduleMin) || scheduleMin < 0 || scheduleMin > 59)
            {
                if (showErrorMessages)
                    System.Windows.MessageBox.Show(this, LocalizationService.Get("Loc_ValidationScheduleTime"), AppInfo.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
        }
        else
        {
            if (int.TryParse(ScheduleHourTextBox.Text.Trim(), out int hInactive) && hInactive is >= 0 and <= 23)
                scheduleHour = hInactive;
            if (int.TryParse(ScheduleMinuteTextBox.Text.Trim(), out int mInactive) && mInactive is >= 0 and <= 59)
                scheduleMin = mInactive;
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
        updated.AutoStartWithWindows = AutoStartCheckBox.IsChecked == true;
        updated.MinimizeToTrayOnClose = MinimizeToTrayCheckBox.IsChecked == true;

        updated.Region = (RegionComboBox.SelectedItem as RegionOption)?.Code ?? "zh-CN";
        updated.StartupDelayFetchEnabled = StartupDelayCheckBox.IsChecked == true;
        updated.StartupDelayMinutes = startupDelayMin;
        updated.DailyScheduleEnabled = DailyScheduleCheckBox.IsChecked == true;
        updated.UpdateHour = scheduleHour;
        updated.UpdateMinute = scheduleMin;

        updated.DownloadMode = Mode1080Radio.IsChecked == true
            ? DownloadResolutionMode.Only1080P
            : (Mode4KRadio.IsChecked == true ? DownloadResolutionMode.Only4K : DownloadResolutionMode.Both);

        updated.Folder1080P = Path.GetFullPath(folder1080);
        updated.Folder4K = Path.GetFullPath(folder4K);
        updated.AutoCleanupEnabled = AutoCleanupCheckBox.IsChecked == true;
        updated.RetentionDays = retentionDays;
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
