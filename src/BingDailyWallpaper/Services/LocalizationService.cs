using System.Windows;

namespace BingDailyWallpaper.Services;

public sealed record LanguageOption(string Code, string NativeName)
{
    public override string ToString() => NativeName;

    public static IReadOnlyList<LanguageOption> Supported { get; } =
    [
        new("zh-CN", "简体中文"),
        new("zh-TW", "繁體中文"),
        new("en-US", "English"),
        new("ja-JP", "日本語"),
        new("ko-KR", "한국어")
    ];
}

public static class LocalizationService
{
    private static ResourceDictionary? _activeLangDict;
    private static Dictionary<string, string> _currentTable = BuildZhCn();

    public static string CurrentLanguage { get; private set; } = "zh-CN";

    public static event Action<string>? LanguageChanged;

    public static string Get(string key)
    {
        if (_currentTable.TryGetValue(key, out var val))
            return val;
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        var pattern = Get(key);
        try
        {
            return string.Format(pattern, args);
        }
        catch
        {
            return pattern;
        }
    }

    public static void ApplyLanguage(string? languageCode)
    {
        var code = NormalizeCode(languageCode);
        CurrentLanguage = code;
        _currentTable = code switch
        {
            "zh-TW" => BuildZhTw(),
            "en-US" => BuildEnUs(),
            "ja-JP" => BuildJaJp(),
            "ko-KR" => BuildKoKr(),
            _ => BuildZhCn()
        };

        var dict = new ResourceDictionary();
        foreach (var kv in _currentTable)
        {
            dict[kv.Key] = kv.Value;
        }

        var app = System.Windows.Application.Current;
        if (app is not null)
        {
            if (_activeLangDict is not null)
            {
                app.Resources.MergedDictionaries.Remove(_activeLangDict);
            }
            app.Resources.MergedDictionaries.Add(dict);
            _activeLangDict = dict;
        }

        LanguageChanged?.Invoke(code);
    }

    private static string NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return "zh-CN";

        var match = LanguageOption.Supported.FirstOrDefault(l =>
            l.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase));
        return match?.Code ?? "zh-CN";
    }

    private static Dictionary<string, string> BuildZhCn() => new()
    {
        ["Loc_BrandSubtitle"] = "v0.3 · 微软必应每日壁纸",
        ["Loc_NavToday"] = "今日必应壁纸",
        ["Loc_NavHistory"] = "本地历史壁纸",
        ["Loc_NavSettings"] = "应用设置",
        ["Loc_SidebarScheduleFmt"] = "定时更换：{0} ({1})",
        ["Loc_SidebarScheduleOffFmt"] = "定时更换：已关闭 ({0})",
        ["Loc_StatusReady"] = "就绪",
        ["Loc_BtnExitApp"] = "完全退出程序",
        ["Loc_DefaultWallpaperTitle"] = "必应每日壁纸",
        ["Loc_BadgeOnline"] = "在线",

        ["Loc_TodayHeader"] = "今日必应高清壁纸",
        ["Loc_TodaySubHeader"] = "微软 Bing 官方每日精选图源 · 自动下载并更新桌面壁纸",
        ["Loc_BtnUpdateNow"] = "立即获取并更换今日壁纸",
        ["Loc_BtnUpdating"] = "正在获取并下载...",
        ["Loc_PreviewEmptyLine1"] = "正在获取或等待加载今日必应壁纸...",
        ["Loc_PreviewEmptyLine2"] = "点击右上角“立即获取并更换今日壁纸”即可立即拉取",
        ["Loc_TodayDefaultTitle"] = "尚未加载今日必应壁纸",
        ["Loc_TodayDefaultDesc"] = "应用会按设定策略自动从微软必应官方源下载 1080P / 4K 壁纸并设为桌面壁纸。",
        ["Loc_BtnOpen1080"] = "打开 1080P 文件夹",
        ["Loc_BtnOpen4K"] = "打开 4K 文件夹",
        ["Loc_BtnViewCopyright"] = "查看必应壁纸详情",

        ["Loc_HistoryHeader"] = "本地已下载历史壁纸",
        ["Loc_HistorySummaryFmt"] = "共找到 {0} 张本地已下载壁纸（支持一键设为桌面壁纸）",
        ["Loc_BtnRefreshList"] = "刷新列表",
        ["Loc_HistoryEmptyTitle"] = "暂无本地已下载壁纸",
        ["Loc_HistoryEmptyDesc"] = "可在设置页点击“下载前几天壁纸”，或在主页点击“立即获取”拉取壁纸。",
        ["Loc_BadgeCurrent"] = "当前壁纸",
        ["Loc_BtnSetDesktop"] = "设为桌面壁纸",
        ["Loc_BtnOpenLocation"] = "打开位置",
        ["Loc_LocalSavedCaption"] = "本地已保存高清壁纸",

        ["Loc_SettingsHeader"] = "应用设置",
        ["Loc_SettingsSubHeader"] = "配置界面外观、自动获取与定时更换、下载目录与往期拉取、自动清理及版本更新",

        // Section 1: General & Appearance
        ["Loc_SecGeneralTitle"] = "1. 常规与界面外观",
        ["Loc_SecGeneralDesc"] = "切换界面显示语言、白天/黑夜主题配色以及开机启动与托盘行为",
        ["Loc_LabelLanguage"] = "界面显示语言：",
        ["Loc_LabelTheme"] = "界面主题模式：",
        ["Loc_ThemeLight"] = "☀️ 白天主题",
        ["Loc_ThemeDark"] = "🌙 黑夜主题",
        ["Loc_ChkAutoStart"] = "开机自动启动（后台静默驻留系统托盘）",
        ["Loc_ChkMinToTray"] = "关闭主界面窗口时最小化到系统托盘常驻（不中断后台自动更换任务）",

        // Section 2: Auto Fetch & Schedule
        ["Loc_SecScheduleTitle"] = "2. 自动获取与定时更换",
        ["Loc_SecScheduleDesc"] = "设置必应图片源地区、软件启动后延迟拉取以及每日定时获取并更换最新壁纸的时间",
        ["Loc_LabelRegion"] = "必应图片源地区：",
        ["Loc_ChkStartupDelayPrefix"] = "启动本软件",
        ["Loc_ChkStartupDelaySuffix"] = "分钟后，获取一次最新壁纸并设为当前桌面壁纸",
        ["Loc_ChkDailySchedule"] = "每日定时更换最新壁纸（更换壁纸前会自动获取一次最新壁纸）：",
        ["Loc_LabelScheduleTime"] = "更换时间：",
        ["Loc_Label24Hour"] = "（24 小时制，可手动输入 00:00 ~ 23:59）",

        // Section 3: Resolution, Folders & Past Wallpapers
        ["Loc_SecDownloadTitle"] = "3. 壁纸清晰度、保存位置与往期拉取",
        ["Loc_SecDownloadDesc"] = "默认保存在系统“图片 (Pictures)”目录下的 1080P 和 4K 两个文件夹，也可分别指定任意位置",
        ["Loc_LabelResMode"] = "自动下载清晰度选择：",
        ["Loc_ModeBoth"] = "1080P 和 4K 都下载（优先用 4K 设为壁纸）",
        ["Loc_Mode1080"] = "仅下载 1080P (1920×1080)",
        ["Loc_Mode4K"] = "仅下载 4K 超清 (3840×2160)",
        ["Loc_LabelFolder1080"] = "1080P 壁纸保存位置：",
        ["Loc_LabelFolder4K"] = "4K 壁纸保存位置：",
        ["Loc_BtnBrowse"] = "选择目录...",
        ["Loc_BtnOpenShort"] = "打开",
        ["Loc_LabelPastWallpapers"] = "拉取前几天的壁纸：",
        ["Loc_PastDays3"] = "前 3 天",
        ["Loc_PastDays7"] = "前 7 天",
        ["Loc_PastDays14"] = "前 14 天",
        ["Loc_BtnDownloadPast"] = "下载前几天壁纸",
        ["Loc_DownloadingPastFmt"] = "正在拉取往期壁纸 ({0}/{1})...",
        ["Loc_DownloadPastDoneFmt"] = "成功下载并导入 {0} 张往期必应壁纸！可在“本地历史壁纸”页一键切换。",

        // Section 4: Auto Cleanup
        ["Loc_SecCleanupTitle"] = "4. 自动清理历史壁纸",
        ["Loc_SecCleanupDesc"] = "自动清理 1080P 与 4K 保存文件夹中超过保留天数的旧壁纸，释放磁盘空间（关闭后永久保留）",
        ["Loc_ChkAutoCleanup"] = "开启自动清理过期壁纸（取消勾选则关闭自动清理）",
        ["Loc_LabelKeepRecent"] = "保留最近",
        ["Loc_LabelKeepDaysSuffix"] = "天的壁纸（默认 30 天，可输入 1 ~ 3650）",
        ["Loc_BtnCleanNow"] = "立即执行清理",

        // Section 5: About & Updates
        ["Loc_SecAboutTitle"] = "5. 关于与版本更新",
        ["Loc_LabelCurrentVersion"] = "当前版本：",
        ["Loc_LabelGitHubRepo"] = "开源仓库：",
        ["Loc_BtnOpenGitHub"] = "访问 GitHub 主页",
        ["Loc_BtnCheckUpdate"] = "检查更新",
        ["Loc_CheckingUpdate"] = "正在检查更新...",
        ["Loc_UpdateUpToDateFmt"] = "当前已是最新版本 (v{0})",
        ["Loc_UpdateFoundFmt"] = "发现新版本 {0}！是否立即打开下载页面？\n\n{1}",
        ["Loc_UpdateErrorFmt"] = "检查更新失败：{0}",

        ["Loc_SaveHintDefault"] = "修改定时、目录或清理策略后请点击右侧“保存设置”生效",
        ["Loc_SaveHintSavedFmt"] = "✓ 设置已于 {0} 保存并生效",
        ["Loc_BtnSaveSettings"] = "保存设置",

        ["Loc_TrayTooltip"] = "BingDailyWallpaper - 必应每日高清壁纸",
        ["Loc_TrayOpen"] = "打开主界面",
        ["Loc_TrayUpdateNow"] = "立即获取并更换今日壁纸",
        ["Loc_TrayOpen1080"] = "打开 1080P 保存文件夹",
        ["Loc_TrayOpen4K"] = "打开 4K 保存文件夹",
        ["Loc_TrayExit"] = "退出程序",
        ["Loc_TrayMinimizedTitle"] = "BingDailyWallpaper 正在后台运行",
        ["Loc_TrayMinimizedBody"] = "已最小化到系统托盘，将按设定时间自动获取并更换最新壁纸。",

        ["Loc_StatusFetchingFmt"] = "正在从微软必应 ({0}) 获取最新高清壁纸...",
        ["Loc_StatusDownloadingFmt"] = "正在下载壁纸《{0}》...",
        ["Loc_StatusUpdatedFmt"] = "壁纸已更新为《{0}》({1})",
        ["Loc_StatusSwitchedFmt"] = "已切换壁纸为《{0}》",
        ["Loc_StatusFailedFmt"] = "更新失败：{0}",
        ["Loc_CleanupDoneFmt"] = "清理完成：已删除 {0} 张超过 {1} 天的旧壁纸（释放 {2:F2} MB 空间）。",
        ["Loc_CleanupNoneFmt"] = "当前没有超过 {0} 天的过期壁纸需要清理。",
        ["Loc_ValidationEmptyFolder"] = "1080P 和 4K 保存路径不能为空。",
        ["Loc_ValidationDays"] = "请输入有效的保留天数（1 ~ 3650 之间的整数）。",
        ["Loc_ValidationStartupMin"] = "启动后等待分钟数请输入 1 ~ 1440 之间的整数。",
        ["Loc_ValidationScheduleTime"] = "请输入有效的 24 小时制更换时间（小时 0 ~ 23，分钟 0 ~ 59）。"
    };

    private static Dictionary<string, string> BuildZhTw() => new()
    {
        ["Loc_BrandSubtitle"] = "v0.3 · 微軟必應每日桌布",
        ["Loc_NavToday"] = "今日必應桌布",
        ["Loc_NavHistory"] = "本機歷史桌布",
        ["Loc_NavSettings"] = "應用程式設定",
        ["Loc_SidebarScheduleFmt"] = "定時更換：{0} ({1})",
        ["Loc_SidebarScheduleOffFmt"] = "定時更換：已關閉 ({0})",
        ["Loc_StatusReady"] = "就緒",
        ["Loc_BtnExitApp"] = "完全結束程式",
        ["Loc_DefaultWallpaperTitle"] = "必應每日桌布",
        ["Loc_BadgeOnline"] = "線上",

        ["Loc_TodayHeader"] = "今日必應高畫質桌布",
        ["Loc_TodaySubHeader"] = "微軟 Bing 官方每日精選圖源 · 自動下載並更換桌面桌布",
        ["Loc_BtnUpdateNow"] = "立即取得並更換今日桌布",
        ["Loc_BtnUpdating"] = "正在取得並下載...",
        ["Loc_PreviewEmptyLine1"] = "正在取得或等待載入今日必應桌布...",
        ["Loc_PreviewEmptyLine2"] = "點擊右上角「立即取得並更換今日桌布」即可立即拉取",
        ["Loc_TodayDefaultTitle"] = "尚未載入今日必應桌布",
        ["Loc_TodayDefaultDesc"] = "程式會依設定策略自動從微軟必應官方來源下載 1080P / 4K 桌布並設為桌面桌布。",
        ["Loc_BtnOpen1080"] = "開啟 1080P 資料夾",
        ["Loc_BtnOpen4K"] = "開啟 4K 資料夾",
        ["Loc_BtnViewCopyright"] = "查看必應桌布詳情",

        ["Loc_HistoryHeader"] = "本機已下載歷史桌布",
        ["Loc_HistorySummaryFmt"] = "共找到 {0} 張本機已下載桌布（支援一鍵設為桌面桌布）",
        ["Loc_BtnRefreshList"] = "重新整理",
        ["Loc_HistoryEmptyTitle"] = "尚無本機已下載桌布",
        ["Loc_HistoryEmptyDesc"] = "可在設定頁點擊「下載前幾天桌布」，或在首頁點擊「立即取得」拉取桌布。",
        ["Loc_BadgeCurrent"] = "目前桌布",
        ["Loc_BtnSetDesktop"] = "設為桌面桌布",
        ["Loc_BtnOpenLocation"] = "開啟位置",
        ["Loc_LocalSavedCaption"] = "本機已儲存高畫質桌布",

        ["Loc_SettingsHeader"] = "應用程式設定",
        ["Loc_SettingsSubHeader"] = "設定介面外觀、自動取得與定時更換、下載目錄與往期拉取、自動清理及版本更新",

        ["Loc_SecGeneralTitle"] = "1. 一般與介面外觀",
        ["Loc_SecGeneralDesc"] = "切換介面顯示語言、白天/黑夜主題配色以及開機啟動與系統匣行為",
        ["Loc_LabelLanguage"] = "介面顯示語言：",
        ["Loc_LabelTheme"] = "介面主題模式：",
        ["Loc_ThemeLight"] = "☀️ 白天主題",
        ["Loc_ThemeDark"] = "🌙 黑夜主題",
        ["Loc_ChkAutoStart"] = "開機自動啟動（背景常駐系統匣）",
        ["Loc_ChkMinToTray"] = "關閉主視窗時最小化至系統匣常駐（不中斷背景自動更換任務）",

        ["Loc_SecScheduleTitle"] = "2. 自動取得與定時更換",
        ["Loc_SecScheduleDesc"] = "設定必應圖片來源地區、軟體啟動後延遲拉取以及每日定時取得並更換最新桌布的時間",
        ["Loc_LabelRegion"] = "必應圖片來源地區：",
        ["Loc_ChkStartupDelayPrefix"] = "啟動本軟體",
        ["Loc_ChkStartupDelaySuffix"] = "分鐘後，取得一次最新桌布並設為目前桌面桌布",
        ["Loc_ChkDailySchedule"] = "每日定時更換最新桌布（更換桌布前會自動取得一次最新桌布）：",
        ["Loc_LabelScheduleTime"] = "更換時間：",
        ["Loc_Label24Hour"] = "（24 小時制，可手動輸入 00:00 ~ 23:59）",

        ["Loc_SecDownloadTitle"] = "3. 桌布畫質、儲存位置與往期拉取",
        ["Loc_SecDownloadDesc"] = "預設儲存在系統「圖片 (Pictures)」目錄下的 1080P 和 4K 兩個資料夾，也可分別指定任意位置",
        ["Loc_LabelResMode"] = "自動下載畫質選擇：",
        ["Loc_ModeBoth"] = "1080P 和 4K 都下載（優先用 4K 設為桌布）",
        ["Loc_Mode1080"] = "僅下載 1080P (1920×1080)",
        ["Loc_Mode4K"] = "僅下載 4K 超高畫質 (3840×2160)",
        ["Loc_LabelFolder1080"] = "1080P 桌布儲存位置：",
        ["Loc_LabelFolder4K"] = "4K 桌布儲存位置：",
        ["Loc_BtnBrowse"] = "選擇目錄...",
        ["Loc_BtnOpenShort"] = "開啟",
        ["Loc_LabelPastWallpapers"] = "拉取前幾天的桌布：",
        ["Loc_PastDays3"] = "前 3 天",
        ["Loc_PastDays7"] = "前 7 天",
        ["Loc_PastDays14"] = "前 14 天",
        ["Loc_BtnDownloadPast"] = "下載前幾天桌布",
        ["Loc_DownloadingPastFmt"] = "正在拉取往期桌布 ({0}/{1})...",
        ["Loc_DownloadPastDoneFmt"] = "成功下載並匯入 {0} 張往期必應桌布！可在「本機歷史桌布」頁一鍵切換。",

        ["Loc_SecCleanupTitle"] = "4. 自動清理歷史桌布",
        ["Loc_SecCleanupDesc"] = "自動清理 1080P 與 4K 資料夾中超過保留天數的舊桌布（關閉後永久保留）",
        ["Loc_ChkAutoCleanup"] = "開啟自動清理過期桌布（取消勾選則關閉自動清理）",
        ["Loc_LabelKeepRecent"] = "保留最近",
        ["Loc_LabelKeepDaysSuffix"] = "天的桌布（預設 30 天，可輸入 1 ~ 3650）",
        ["Loc_BtnCleanNow"] = "立即執行清理",

        ["Loc_SecAboutTitle"] = "5. 關於與版本更新",
        ["Loc_LabelCurrentVersion"] = "目前版本：",
        ["Loc_LabelGitHubRepo"] = "開源專案：",
        ["Loc_BtnOpenGitHub"] = "造訪 GitHub 主頁",
        ["Loc_BtnCheckUpdate"] = "檢查更新",
        ["Loc_CheckingUpdate"] = "正在檢查更新...",
        ["Loc_UpdateUpToDateFmt"] = "目前已是最新版本 (v{0})",
        ["Loc_UpdateFoundFmt"] = "發現新版本 {0}！是否立即開啟下載頁面？\n\n{1}",
        ["Loc_UpdateErrorFmt"] = "檢查更新失敗：{0}",

        ["Loc_SaveHintDefault"] = "修改定時、目錄或清理策略後請點擊右側「儲存設定」生效",
        ["Loc_SaveHintSavedFmt"] = "✓ 設定已於 {0} 儲存並生效",
        ["Loc_BtnSaveSettings"] = "儲存設定",

        ["Loc_TrayTooltip"] = "BingDailyWallpaper - 必應每日高畫質桌布",
        ["Loc_TrayOpen"] = "開啟主介面",
        ["Loc_TrayUpdateNow"] = "立即取得並更換今日桌布",
        ["Loc_TrayOpen1080"] = "開啟 1080P 儲存資料夾",
        ["Loc_TrayOpen4K"] = "開啟 4K 儲存資料夾",
        ["Loc_TrayExit"] = "結束程式",
        ["Loc_TrayMinimizedTitle"] = "BingDailyWallpaper 正在背景執行",
        ["Loc_TrayMinimizedBody"] = "已最小化至系統匣，將依設定時間自動取得並更換最新桌布。",

        ["Loc_StatusFetchingFmt"] = "正在從微軟必應 ({0}) 取得最新高畫質桌布...",
        ["Loc_StatusDownloadingFmt"] = "正在下載桌布《{0}》...",
        ["Loc_StatusUpdatedFmt"] = "桌布已更新為《{0}》({1})",
        ["Loc_StatusSwitchedFmt"] = "已切換桌布為《{0}》",
        ["Loc_StatusFailedFmt"] = "更新失敗：{0}",
        ["Loc_CleanupDoneFmt"] = "清理完成：已刪除 {0} 張超過 {1} 天的舊桌布（釋放 {2:F2} MB 空間）。",
        ["Loc_CleanupNoneFmt"] = "目前沒有超過 {0} 天的過期桌布需要清理。",
        ["Loc_ValidationEmptyFolder"] = "1080P 和 4K 儲存路徑不能為空。",
        ["Loc_ValidationDays"] = "請輸入有效的保留天數（1 ~ 3650 之間的整數）。",
        ["Loc_ValidationStartupMin"] = "啟動後等待分鐘數請輸入 1 ~ 1440 之間的整數。",
        ["Loc_ValidationScheduleTime"] = "請輸入有效的 24 小時制更換時間（小時 0 ~ 23，分鐘 0 ~ 59）。"
    };

    private static Dictionary<string, string> BuildEnUs() => new()
    {
        ["Loc_BrandSubtitle"] = "v0.3 · Bing Daily Wallpaper",
        ["Loc_NavToday"] = "Today's Wallpaper",
        ["Loc_NavHistory"] = "Local History",
        ["Loc_NavSettings"] = "Settings",
        ["Loc_SidebarScheduleFmt"] = "Daily at {0} ({1})",
        ["Loc_SidebarScheduleOffFmt"] = "Schedule: Off ({0})",
        ["Loc_StatusReady"] = "Ready",
        ["Loc_BtnExitApp"] = "Quit Application",
        ["Loc_DefaultWallpaperTitle"] = "Bing Daily Wallpaper",
        ["Loc_BadgeOnline"] = "Online",

        ["Loc_TodayHeader"] = "Today's Bing Wallpaper",
        ["Loc_TodaySubHeader"] = "Official Microsoft Bing daily feed · Auto download & desktop switcher",
        ["Loc_BtnUpdateNow"] = "Fetch & Apply Today's Wallpaper",
        ["Loc_BtnUpdating"] = "Fetching & Downloading...",
        ["Loc_PreviewEmptyLine1"] = "Waiting to load today's Bing wallpaper...",
        ["Loc_PreviewEmptyLine2"] = "Click \"Fetch & Apply Today's Wallpaper\" at the top right to download now",
        ["Loc_TodayDefaultTitle"] = "Today's wallpaper not loaded yet",
        ["Loc_TodayDefaultDesc"] = "Automatically downloads 1080P / 4K UHD wallpapers from Microsoft Bing and updates your desktop.",
        ["Loc_BtnOpen1080"] = "Open 1080P Folder",
        ["Loc_BtnOpen4K"] = "Open 4K Folder",
        ["Loc_BtnViewCopyright"] = "View Story on Bing",

        ["Loc_HistoryHeader"] = "Downloaded Wallpaper History",
        ["Loc_HistorySummaryFmt"] = "{0} downloaded wallpaper(s) found locally (one-click apply to desktop)",
        ["Loc_BtnRefreshList"] = "Refresh",
        ["Loc_HistoryEmptyTitle"] = "No downloaded wallpapers yet",
        ["Loc_HistoryEmptyDesc"] = "Use \"Fetch wallpapers from past days\" in Settings or click \"Fetch & Apply\" on Today's tab.",
        ["Loc_BadgeCurrent"] = "Active",
        ["Loc_BtnSetDesktop"] = "Set as Desktop",
        ["Loc_BtnOpenLocation"] = "Show in Folder",
        ["Loc_LocalSavedCaption"] = "Locally saved high-resolution wallpaper",

        ["Loc_SettingsHeader"] = "Application Settings",
        ["Loc_SettingsSubHeader"] = "Configure appearance, startup & scheduled updates, save folders, past wallpapers, cleanup & updates",

        ["Loc_SecGeneralTitle"] = "1. General & Appearance",
        ["Loc_SecGeneralDesc"] = "Switch display language, Light / Dark theme, Windows startup, and system tray behavior",
        ["Loc_LabelLanguage"] = "Display Language:",
        ["Loc_LabelTheme"] = "Appearance Theme:",
        ["Loc_ThemeLight"] = "☀️ Light Theme (Day)",
        ["Loc_ThemeDark"] = "🌙 Dark Theme (Night)",
        ["Loc_ChkAutoStart"] = "Start automatically with Windows (runs quietly in system tray)",
        ["Loc_ChkMinToTray"] = "Minimize to system tray when closing main window",

        ["Loc_SecScheduleTitle"] = "2. Automatic Fetch & Schedule",
        ["Loc_SecScheduleDesc"] = "Configure Bing region, delayed fetch after app launch, and manual daily wallpaper update time",
        ["Loc_LabelRegion"] = "Bing Market / Region:",
        ["Loc_ChkStartupDelayPrefix"] = "Fetch and set the latest desktop wallpaper",
        ["Loc_ChkStartupDelaySuffix"] = "minute(s) after launching this app",
        ["Loc_ChkDailySchedule"] = "Change to latest wallpaper daily at a set time (fetches latest wallpaper right before changing):",
        ["Loc_LabelScheduleTime"] = "Change Time:",
        ["Loc_Label24Hour"] = "(24-hour format, manual input 00:00 ~ 23:59)",

        ["Loc_SecDownloadTitle"] = "3. Resolution, Save Folders & Past Wallpapers",
        ["Loc_SecDownloadDesc"] = "Defaults to 1080P and 4K folders inside your Pictures library, or pick any two custom folders",
        ["Loc_LabelResMode"] = "Download Resolution:",
        ["Loc_ModeBoth"] = "Download both 1080P & 4K (prefer 4K for desktop)",
        ["Loc_Mode1080"] = "1080P Full HD only (1920×1080)",
        ["Loc_Mode4K"] = "4K UHD only (3840×2160)",
        ["Loc_LabelFolder1080"] = "1080P Save Folder:",
        ["Loc_LabelFolder4K"] = "4K Save Folder:",
        ["Loc_BtnBrowse"] = "Browse...",
        ["Loc_BtnOpenShort"] = "Open",
        ["Loc_LabelPastWallpapers"] = "Fetch wallpapers from past days:",
        ["Loc_PastDays3"] = "Past 3 days",
        ["Loc_PastDays7"] = "Past 7 days",
        ["Loc_PastDays14"] = "Past 14 days",
        ["Loc_BtnDownloadPast"] = "Download Past Wallpapers",
        ["Loc_DownloadingPastFmt"] = "Fetching past wallpapers ({0}/{1})...",
        ["Loc_DownloadPastDoneFmt"] = "Downloaded {0} past Bing wallpapers! Switch anytime in Local History.",

        ["Loc_SecCleanupTitle"] = "4. Automatic Wallpaper Cleanup",
        ["Loc_SecCleanupDesc"] = "Automatically deletes wallpapers older than the retention period (uncheck to keep forever)",
        ["Loc_ChkAutoCleanup"] = "Enable automatic cleanup of expired wallpapers",
        ["Loc_LabelKeepRecent"] = "Keep recent",
        ["Loc_LabelKeepDaysSuffix"] = "days of wallpapers (default 30, 1 ~ 3650)",
        ["Loc_BtnCleanNow"] = "Clean Up Now",

        ["Loc_SecAboutTitle"] = "5. About & Updates",
        ["Loc_LabelCurrentVersion"] = "Current Version:",
        ["Loc_LabelGitHubRepo"] = "GitHub Repository:",
        ["Loc_BtnOpenGitHub"] = "Open GitHub Repo",
        ["Loc_BtnCheckUpdate"] = "Check for Updates",
        ["Loc_CheckingUpdate"] = "Checking...",
        ["Loc_UpdateUpToDateFmt"] = "You are on the latest version (v{0})",
        ["Loc_UpdateFoundFmt"] = "New version {0} is available! Open the download page now?\n\n{1}",
        ["Loc_UpdateErrorFmt"] = "Update check failed: {0}",

        ["Loc_SaveHintDefault"] = "Click \"Save Settings\" on the right to apply schedule, folder, or cleanup changes",
        ["Loc_SaveHintSavedFmt"] = "✓ Settings saved at {0}",
        ["Loc_BtnSaveSettings"] = "Save Settings",

        ["Loc_TrayTooltip"] = "BingDailyWallpaper - Bing Daily Wallpaper",
        ["Loc_TrayOpen"] = "Open Main Window",
        ["Loc_TrayUpdateNow"] = "Fetch & Apply Today's Wallpaper",
        ["Loc_TrayOpen1080"] = "Open 1080P Folder",
        ["Loc_TrayOpen4K"] = "Open 4K Folder",
        ["Loc_TrayExit"] = "Quit",
        ["Loc_TrayMinimizedTitle"] = "BingDailyWallpaper is running in the tray",
        ["Loc_TrayMinimizedBody"] = "Minimized to the system tray so automatic wallpaper updates continue on schedule.",

        ["Loc_StatusFetchingFmt"] = "Fetching latest wallpaper from Microsoft Bing ({0})...",
        ["Loc_StatusDownloadingFmt"] = "Downloading \"{0}\"...",
        ["Loc_StatusUpdatedFmt"] = "Wallpaper updated to \"{0}\" ({1})",
        ["Loc_StatusSwitchedFmt"] = "Switched wallpaper to \"{0}\"",
        ["Loc_StatusFailedFmt"] = "Update failed: {0}",
        ["Loc_CleanupDoneFmt"] = "Cleanup complete: removed {0} file(s) older than {1} days ({2:F2} MB freed).",
        ["Loc_CleanupNoneFmt"] = "No wallpapers older than {0} days found.",
        ["Loc_ValidationEmptyFolder"] = "1080P and 4K folder paths cannot be empty.",
        ["Loc_ValidationDays"] = "Please enter a valid retention period between 1 and 3650 days.",
        ["Loc_ValidationStartupMin"] = "Startup delay must be an integer between 1 and 1440 minutes.",
        ["Loc_ValidationScheduleTime"] = "Please enter a valid 24-hour time (Hour 0 ~ 23, Minute 0 ~ 59)."
    };

    private static Dictionary<string, string> BuildJaJp() => new()
    {
        ["Loc_BrandSubtitle"] = "v0.3 · Microsoft Bing 毎日の壁紙",
        ["Loc_NavToday"] = "今日の壁紙",
        ["Loc_NavHistory"] = "ダウンロード履歴",
        ["Loc_NavSettings"] = "設定",
        ["Loc_SidebarScheduleFmt"] = "毎日更新：{0} ({1})",
        ["Loc_SidebarScheduleOffFmt"] = "定時更新：オフ ({0})",
        ["Loc_StatusReady"] = "待機中",
        ["Loc_BtnExitApp"] = "アプリを終了",
        ["Loc_DefaultWallpaperTitle"] = "Bing 毎日の壁紙",
        ["Loc_BadgeOnline"] = "オンライン",

        ["Loc_TodayHeader"] = "今日の Bing 高画質壁紙",
        ["Loc_TodaySubHeader"] = "Microsoft Bing 公式日替わり壁紙 · 自動ダウンロード＆壁紙変更",
        ["Loc_BtnUpdateNow"] = "今すぐ取得して壁紙を変更",
        ["Loc_BtnUpdating"] = "取得・ダウンロード中...",
        ["Loc_PreviewEmptyLine1"] = "今日の Bing 壁紙を読み込んでいます...",
        ["Loc_PreviewEmptyLine2"] = "右上の「今すぐ取得して壁紙を変更」をクリックするとすぐに取得できます",
        ["Loc_TodayDefaultTitle"] = "今日の壁紙はまだ読み込まれていません",
        ["Loc_TodayDefaultDesc"] = "設定したスケジュールに従い Microsoft Bing から 1080P / 4K 壁紙をダウンロードしてデスクトップに設定します。",
        ["Loc_BtnOpen1080"] = "1080P フォルダーを開く",
        ["Loc_BtnOpen4K"] = "4K フォルダーを開く",
        ["Loc_BtnViewCopyright"] = "Bing で詳細を見る",

        ["Loc_HistoryHeader"] = "保存済みの壁紙履歴",
        ["Loc_HistorySummaryFmt"] = "保存済みの壁紙が {0} 枚あります（ワンクリックでデスクトップ壁紙に設定可能）",
        ["Loc_BtnRefreshList"] = "リストを更新",
        ["Loc_HistoryEmptyTitle"] = "保存済みの壁紙がありません",
        ["Loc_HistoryEmptyDesc"] = "設定画面の「過去数日分の壁紙を取得」またはホーム画面の「今すぐ取得」をご利用ください。",
        ["Loc_BadgeCurrent"] = "使用中",
        ["Loc_BtnSetDesktop"] = "デスクトップに設定",
        ["Loc_BtnOpenLocation"] = "場所を開く",
        ["Loc_LocalSavedCaption"] = "ローカルに保存された高画質壁紙",

        ["Loc_SettingsHeader"] = "アプリケーション設定",
        ["Loc_SettingsSubHeader"] = "外観テーマ、自動取得・スケジュール、保存先と過去の壁紙取得、自動整理、アップデート確認",

        ["Loc_SecGeneralTitle"] = "1. 一般と外観テーマ",
        ["Loc_SecGeneralDesc"] = "表示言語、ライト（昼）/ ダーク（夜）テーマ、自動起動とタスクトレイ常駐を設定します",
        ["Loc_LabelLanguage"] = "表示言語：",
        ["Loc_LabelTheme"] = "カラーテーマ：",
        ["Loc_ThemeLight"] = "☀️ ライトテーマ（昼）",
        ["Loc_ThemeDark"] = "🌙 ダークテーマ（夜）",
        ["Loc_ChkAutoStart"] = "Windows 起動時に自動実行（システムトレイに常駐）",
        ["Loc_ChkMinToTray"] = "メイン画面を閉じるときにタスクトレイへ最小化する",

        ["Loc_SecScheduleTitle"] = "2. 自動取得とスケジュール更新",
        ["Loc_SecScheduleDesc"] = "Bing 画像ソース地域、アプリ起動後の遅延取得、および毎日の壁紙更新時刻を設定します",
        ["Loc_LabelRegion"] = "Bing 画像ソース地域：",
        ["Loc_ChkStartupDelayPrefix"] = "アプリ起動から",
        ["Loc_ChkStartupDelaySuffix"] = "分後に最新の壁紙を取得してデスクトップに設定する",
        ["Loc_ChkDailySchedule"] = "毎日指定した時刻に最新の壁紙へ変更する（変更前に最新画像を自動取得します）：",
        ["Loc_LabelScheduleTime"] = "更新時刻：",
        ["Loc_Label24Hour"] = "（24時間表記、00:00 〜 23:59 を直接入力可能）",

        ["Loc_SecDownloadTitle"] = "3. 解像度・保存先フォルダー・過去の壁紙取得",
        ["Loc_SecDownloadDesc"] = "既定では「ピクチャ」内の 1080P / 4K フォルダーに保存され、任意の場所を個別に指定できます",
        ["Loc_LabelResMode"] = "自動ダウンロード解像度：",
        ["Loc_ModeBoth"] = "1080P と 4K の両方を保存（壁紙には 4K を優先使用）",
        ["Loc_Mode1080"] = "1080P フル HD のみ (1920×1080)",
        ["Loc_Mode4K"] = "4K UHD のみ (3840×2160)",
        ["Loc_LabelFolder1080"] = "1080P 保存先フォルダー：",
        ["Loc_LabelFolder4K"] = "4K 保存先フォルダー：",
        ["Loc_BtnBrowse"] = "参照...",
        ["Loc_BtnOpenShort"] = "開く",
        ["Loc_LabelPastWallpapers"] = "過去数日分の壁紙を取得：",
        ["Loc_PastDays3"] = "過去 3 日分",
        ["Loc_PastDays7"] = "過去 7 日分",
        ["Loc_PastDays14"] = "過去 14 日分",
        ["Loc_BtnDownloadPast"] = "過去の壁紙をダウンロード",
        ["Loc_DownloadingPastFmt"] = "過去の壁紙を取得中 ({0}/{1})...",
        ["Loc_DownloadPastDoneFmt"] = "直近 {0} 枚の Bing 壁紙を取得しました！「ダウンロード履歴」から切り替えられます。",

        ["Loc_SecCleanupTitle"] = "4. 古い壁紙の自動クリーンアップ",
        ["Loc_SecCleanupDesc"] = "保存日数を過ぎた古い壁紙を自動削除して容量を節約します（オフにすると永久保存）",
        ["Loc_ChkAutoCleanup"] = "古い壁紙の自動クリーンアップを有効にする",
        ["Loc_LabelKeepRecent"] = "直近",
        ["Loc_LabelKeepDaysSuffix"] = "日分を保持（既定 30 日、1〜3650）",
        ["Loc_BtnCleanNow"] = "今すぐ整理",

        ["Loc_SecAboutTitle"] = "5. バージョン情報とアップデート",
        ["Loc_LabelCurrentVersion"] = "現在のバージョン：",
        ["Loc_LabelGitHubRepo"] = "GitHub リポジトリ：",
        ["Loc_BtnOpenGitHub"] = "GitHub を開く",
        ["Loc_BtnCheckUpdate"] = "アップデートを確認",
        ["Loc_CheckingUpdate"] = "確認中...",
        ["Loc_UpdateUpToDateFmt"] = "最新バージョンを使用中です (v{0})",
        ["Loc_UpdateFoundFmt"] = "新しいバージョン {0} が見つかりました！ダウンロードページを開きますか？\n\n{1}",
        ["Loc_UpdateErrorFmt"] = "アップデート確認に失敗しました：{0}",

        ["Loc_SaveHintDefault"] = "スケジュールやフォルダーを変更した後は右側の「設定を保存」をクリックしてください",
        ["Loc_SaveHintSavedFmt"] = "✓ {0} に設定を保存しました",
        ["Loc_BtnSaveSettings"] = "設定を保存",

        ["Loc_TrayTooltip"] = "BingDailyWallpaper - Bing 毎日の壁紙",
        ["Loc_TrayOpen"] = "メイン画面を開く",
        ["Loc_TrayUpdateNow"] = "今すぐ今日の壁紙を取得",
        ["Loc_TrayOpen1080"] = "1080P フォルダーを開く",
        ["Loc_TrayOpen4K"] = "4K フォルダーを開く",
        ["Loc_TrayExit"] = "終了",
        ["Loc_TrayMinimizedTitle"] = "BingDailyWallpaper はバックグラウンドで実行中です",
        ["Loc_TrayMinimizedBody"] = "システムトレイに最小化されました。スケジュールに従い自動で壁紙を更新します。",

        ["Loc_StatusFetchingFmt"] = "Microsoft Bing ({0}) から最新の壁紙を取得中...",
        ["Loc_StatusDownloadingFmt"] = "壁紙「{0}」をダウンロード中...",
        ["Loc_StatusUpdatedFmt"] = "壁紙を「{0}」({1}) に更新しました",
        ["Loc_StatusSwitchedFmt"] = "壁紙を「{0}」に切り替えました",
        ["Loc_StatusFailedFmt"] = "更新失敗：{0}",
        ["Loc_CleanupDoneFmt"] = "整理完了：{1} 日以上前の壁紙 {0} 枚を削除しました（{2:F2} MB 解放）。",
        ["Loc_CleanupNoneFmt"] = "{0} 日以上経過した古い壁紙はありません。",
        ["Loc_ValidationEmptyFolder"] = "1080P と 4K の保存先パスを入力してください。",
        ["Loc_ValidationDays"] = "保持日数は 1 〜 3650 の整数で入力してください。",
        ["Loc_ValidationStartupMin"] = "起動後の待機分数は 1 〜 1440 の整数で入力してください。",
        ["Loc_ValidationScheduleTime"] = "有効な24時間表記の時刻を入力してください（時 0〜23、分 0〜59）。"
    };

    private static Dictionary<string, string> BuildKoKr() => new()
    {
        ["Loc_BrandSubtitle"] = "v0.3 · Microsoft Bing 오늘의 배경화면",
        ["Loc_NavToday"] = "오늘의 배경화면",
        ["Loc_NavHistory"] = "로컬 히스토리",
        ["Loc_NavSettings"] = "설정",
        ["Loc_SidebarScheduleFmt"] = "예약 변경: {0} ({1})",
        ["Loc_SidebarScheduleOffFmt"] = "예약 변경: 꺼짐 ({0})",
        ["Loc_StatusReady"] = "준비됨",
        ["Loc_BtnExitApp"] = "프로그램 완전 종료",
        ["Loc_DefaultWallpaperTitle"] = "Bing 오늘의 배경화면",
        ["Loc_BadgeOnline"] = "온라인",

        ["Loc_TodayHeader"] = "오늘의 Bing 고화질 배경화면",
        ["Loc_TodaySubHeader"] = "Microsoft Bing 공식 일일 이미지 · 자동 다운로드 및 바탕화면 변경",
        ["Loc_BtnUpdateNow"] = "지금 오늘 배경화면 가져오기",
        ["Loc_BtnUpdating"] = "가져오는 중...",
        ["Loc_PreviewEmptyLine1"] = "오늘의 Bing 배경화면을 불러오는 중입니다...",
        ["Loc_PreviewEmptyLine2"] = "오른쪽 상단의 '지금 오늘 배경화면 가져오기' 버튼을 클릭하세요",
        ["Loc_TodayDefaultTitle"] = "오늘의 배경화면이 아직 로드되지 않았습니다",
        ["Loc_TodayDefaultDesc"] = "설정된 일정에 따라 Microsoft Bing에서 1080P / 4K 배경화면을 다운로드하여 바탕화면으로 설정합니다.",
        ["Loc_BtnOpen1080"] = "1080P 폴더 열기",
        ["Loc_BtnOpen4K"] = "4K 폴더 열기",
        ["Loc_BtnViewCopyright"] = "Bing에서 자세히 보기",

        ["Loc_HistoryHeader"] = "다운로드한 이전 배경화면",
        ["Loc_HistorySummaryFmt"] = "저장된 배경화면 총 {0}장 (클릭 한 번으로 바탕화면 바로 적용)",
        ["Loc_BtnRefreshList"] = "목록 새로 고침",
        ["Loc_HistoryEmptyTitle"] = "저장된 로컬 배경화면이 없습니다",
        ["Loc_HistoryEmptyDesc"] = "설정에서 '지난 며칠간의 배경화면 가져오기'를 누르거나 홈에서 '지금 가져오기'를 클릭하세요.",
        ["Loc_BadgeCurrent"] = "현재 사용 중",
        ["Loc_BtnSetDesktop"] = "바탕화면 설정",
        ["Loc_BtnOpenLocation"] = "폴더 열기",
        ["Loc_LocalSavedCaption"] = "로컬에 저장된 고화질 배경화면",

        ["Loc_SettingsHeader"] = "애플리케이션 설정",
        ["Loc_SettingsSubHeader"] = "테마 및 언어, 시작 후 자동 업데이트 및 예약 변경, 저장 폴더, 이전 배경화면 가져오기, 자동 정리 및 업데이트",

        ["Loc_SecGeneralTitle"] = "1. 일반 및 외관 테마",
        ["Loc_SecGeneralDesc"] = "표시 언어, 낮(라이트) / 밤(다크) 테마, 시작프로그램 등록 및 시스템 트레이 동작을 설정합니다",
        ["Loc_LabelLanguage"] = "표시 언어:",
        ["Loc_LabelTheme"] = "테마 모드:",
        ["Loc_ThemeLight"] = "☀️ 라이트 테마 (낮)",
        ["Loc_ThemeDark"] = "🌙 다크 테마 (밤)",
        ["Loc_ChkAutoStart"] = "Windows 시작 시 자동 실행 (시스템 트레이에서 조용히 실행)",
        ["Loc_ChkMinToTray"] = "메인 창을 닫을 때 시스템 트레이로 최소화",

        ["Loc_SecScheduleTitle"] = "2. 자동 가져오기 및 예약 변경",
        ["Loc_SecScheduleDesc"] = "Bing 이미지 지역, 앱 실행 후 지연 업데이트 및 매일 최신 배경화면으로 변경할 시간을 설정합니다",
        ["Loc_LabelRegion"] = "Bing 이미지 지역:",
        ["Loc_ChkStartupDelayPrefix"] = "프로그램 시작",
        ["Loc_ChkStartupDelaySuffix"] = "분 후 최신 배경화면을 한 번 가져와 현재 바탕화면으로 설정",
        ["Loc_ChkDailySchedule"] = "매일 지정한 시간에 최신 배경화면으로 변경 (변경 직전에 최신 배경화면을 먼저 가져옵니다):",
        ["Loc_LabelScheduleTime"] = "변경 시간:",
        ["Loc_Label24Hour"] = "(24시간제, 00:00 ~ 23:59 직접 입력 가능)",

        ["Loc_SecDownloadTitle"] = "3. 화질, 저장 위치 및 이전 배경화면 가져오기",
        ["Loc_SecDownloadDesc"] = "기본적으로 시스템 '사진(Pictures)' 폴더 아래 1080P 및 4K 폴더에 저장되며 각각 변경 가능합니다",
        ["Loc_LabelResMode"] = "자동 다운로드 화질 선택:",
        ["Loc_ModeBoth"] = "1080P 및 4K 모두 다운로드 (바탕화면은 4K 우선 적용)",
        ["Loc_Mode1080"] = "1080P FHD만 다운로드 (1920×1080)",
        ["Loc_Mode4K"] = "4K UHD만 다운로드 (3840×2160)",
        ["Loc_LabelFolder1080"] = "1080P 저장 폴더:",
        ["Loc_LabelFolder4K"] = "4K 저장 폴더:",
        ["Loc_BtnBrowse"] = "찾아보기...",
        ["Loc_BtnOpenShort"] = "열기",
        ["Loc_LabelPastWallpapers"] = "지난 며칠간의 배경화면 가져오기:",
        ["Loc_PastDays3"] = "최근 3일",
        ["Loc_PastDays7"] = "최근 7일",
        ["Loc_PastDays14"] = "최근 14일",
        ["Loc_BtnDownloadPast"] = "지난 배경화면 다운로드",
        ["Loc_DownloadingPastFmt"] = "이전 배경화면 가져오는 중 ({0}/{1})...",
        ["Loc_DownloadPastDoneFmt"] = "{0}장의 이전 Bing 배경화면을 가져왔습니다! '로컬 히스토리'에서 바로 적용해 보세요.",

        ["Loc_SecCleanupTitle"] = "4. 오래된 배경화면 자동 정리",
        ["Loc_SecCleanupDesc"] = "보관 일수가 지난 오래된 배경화면을 자동으로 삭제합니다 (체크 해제 시 영구 보관)",
        ["Loc_ChkAutoCleanup"] = "오래된 배경화면 자동 정리 사용",
        ["Loc_LabelKeepRecent"] = "최근",
        ["Loc_LabelKeepDaysSuffix"] = "일간의 배경화면 보관 (기본 30일, 1 ~ 3650)",
        ["Loc_BtnCleanNow"] = "지금 정리 실행",

        ["Loc_SecAboutTitle"] = "5. 버전 정보 및 업데이트 확인",
        ["Loc_LabelCurrentVersion"] = "현재 버전:",
        ["Loc_LabelGitHubRepo"] = "GitHub 저장소:",
        ["Loc_BtnOpenGitHub"] = "GitHub 열기",
        ["Loc_BtnCheckUpdate"] = "업데이트 확인",
        ["Loc_CheckingUpdate"] = "확인 중...",
        ["Loc_UpdateUpToDateFmt"] = "현재 최신 버전입니다 (v{0})",
        ["Loc_UpdateFoundFmt"] = "새 버전 {0}이(가) 출시되었습니다! 지금 다운로드 페이지를 여시겠습니까?\n\n{1}",
        ["Loc_UpdateErrorFmt"] = "업데이트 확인 실패: {0}",

        ["Loc_SaveHintDefault"] = "예약 시간이나 저장 폴더를 변경한 후 오른쪽 '설정 저장' 버튼을 눌러 적용하세요",
        ["Loc_SaveHintSavedFmt"] = "✓ {0}에 설정이 저장되었습니다",
        ["Loc_BtnSaveSettings"] = "설정 저장",

        ["Loc_TrayTooltip"] = "BingDailyWallpaper - Bing 일일 고화질 배경화면",
        ["Loc_TrayOpen"] = "메인 창 열기",
        ["Loc_TrayUpdateNow"] = "지금 오늘 배경화면 업데이트",
        ["Loc_TrayOpen1080"] = "1080P 폴더 열기",
        ["Loc_TrayOpen4K"] = "4K 폴더 열기",
        ["Loc_TrayExit"] = "종료",
        ["Loc_TrayMinimizedTitle"] = "BingDailyWallpaper가 백그라운드에서 실행 중입니다",
        ["Loc_TrayMinimizedBody"] = "시스템 트레이로 최소화되었으며 예약된 일정에 따라 배경화면을 변경합니다.",

        ["Loc_StatusFetchingFmt"] = "Microsoft Bing ({0})에서 최신 배경화면을 가져오는 중...",
        ["Loc_StatusDownloadingFmt"] = "'{0}' 다운로드 중...",
        ["Loc_StatusUpdatedFmt"] = "배경화면이 '{0}' ({1})(으)로 변경되었습니다",
        ["Loc_StatusSwitchedFmt"] = "배경화면을 '{0}'(으)로 전환했습니다",
        ["Loc_StatusFailedFmt"] = "업데이트 실패: {0}",
        ["Loc_CleanupDoneFmt"] = "정리 완료: {1}일이 지난 배경화면 {0}장을 삭제했습니다 ({2:F2} MB 확보).",
        ["Loc_CleanupNoneFmt"] = "{0}일이 지난 만료된 배경화면이 없습니다.",
        ["Loc_ValidationEmptyFolder"] = "1080P 및 4K 저장 경로는 비워둘 수 없습니다.",
        ["Loc_ValidationDays"] = "보관 일수는 1 ~ 3650 사이의 정수로 입력해 주세요.",
        ["Loc_ValidationStartupMin"] = "시작 후 대기 시간(분)은 1 ~ 1440 사이의 정수로 입력해 주세요.",
        ["Loc_ValidationScheduleTime"] = "올바른 24시간제 시간을 입력해 주세요 (시 0 ~ 23, 분 0 ~ 59)."
    };
}
