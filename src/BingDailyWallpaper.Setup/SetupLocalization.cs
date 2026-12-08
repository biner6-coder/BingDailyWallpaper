using System.Globalization;

namespace BingDailyWallpaper.Setup;

public sealed record SetupLangItem(string Code, string DisplayName)
{
    public override string ToString() => DisplayName;

    public static IReadOnlyList<SetupLangItem> All { get; } =
    [
        new("zh-CN", "简体中文"),
        new("zh-TW", "繁體中文"),
        new("en-US", "English"),
        new("ja-JP", "日本語"),
        new("ko-KR", "한국어")
    ];
}

public static class SetupLocalization
{
    public static string DetectDefaultLanguage()
    {
        try
        {
            var name = CultureInfo.CurrentUICulture.Name;
            if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Hant", StringComparison.OrdinalIgnoreCase))
            {
                return "zh-TW";
            }
            if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return "zh-CN";
            if (name.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
                return "ja-JP";
            if (name.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
                return "ko-KR";
            if (name.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                return "en-US";
        }
        catch
        {
        }
        return "zh-CN";
    }

    public static Dictionary<string, string> GetTable(string code) => code switch
    {
        "zh-TW" => new()
        {
            ["WindowTitle"] = "BingDailyWallpaper v0.3 安裝精靈",
            ["HeaderTitle"] = "安裝 BingDailyWallpaper v0.3",
            ["HeaderSubtitle"] = "微軟必應每日高畫質桌布工具（Windows 10 / 11 x64）",
            ["InstallDirLabel"] = "選擇安裝位置：",
            ["BrowseBtn"] = "瀏覽...",
            ["DiskSpaceFmt"] = "目標磁碟 ({0}) 可用空間：{1:F1} GB  |  支援從控制台隨時解除安裝",
            ["DiskSpaceFallback"] = "安裝後可於 Windows「控制台 → 程式和功能」隨時解除安裝",
            ["OptionsLabel"] = "捷徑與啟動選項：",
            ["ChkDesktop"] = "在桌面建立快速啟動圖示",
            ["ChkStartMenu"] = "在開始功能表建立快速啟動圖示",
            ["ChkAutoStart"] = "開機自動啟動（每日定時更換必應桌布）",
            ["BtnCancel"] = "取消",
            ["BtnInstall"] = "立即安裝",
            ["BtnFinish"] = "完成",
            ["InstallingTitle"] = "正在安裝 BingDailyWallpaper...",
            ["InstalledTitle"] = "✓ BingDailyWallpaper v0.3 安裝完成！",
            ["InstalledSubFmt"] = "已安裝至：{0}",
            ["ChkLaunchNow"] = "立即啟動 BingDailyWallpaper",
            ["StepStopOld"] = "正在檢查執行中的舊版程序...",
            ["StepCreateDirFmt"] = "正在建立安裝目錄：{0}",
            ["StepRuntimeFmt"] = "正在部署執行階段元件 ({0}/{1})...",
            ["StepAppFmt"] = "正在安裝主程式檔案 ({0}/{1})...",
            ["StepShortcuts"] = "正在建立桌面與開始功能表捷徑...",
            ["StepRegistry"] = "正在註冊控制台解除安裝資訊...",
            ["ErrEmptyDir"] = "請選擇有效的安裝目錄。",
            ["NeedAdminMsg"] = "安裝至系統受保護目錄（如 Program Files）需要系統管理員權限。請點擊允許授權，或點擊「瀏覽...」改選其他資料夾。"
        },
        "en-US" => new()
        {
            ["WindowTitle"] = "BingDailyWallpaper v0.3 Setup",
            ["HeaderTitle"] = "Install BingDailyWallpaper v0.3",
            ["HeaderSubtitle"] = "Microsoft Bing Daily Wallpaper Switcher (Windows 10 / 11 x64)",
            ["InstallDirLabel"] = "Destination Folder:",
            ["BrowseBtn"] = "Browse...",
            ["DiskSpaceFmt"] = "Free space on drive ({0}): {1:F1} GB  |  Uninstallable anytime from Control Panel",
            ["DiskSpaceFallback"] = "Can be uninstalled anytime from Windows Control Panel → Programs and Features",
            ["OptionsLabel"] = "Shortcuts & Startup Options:",
            ["ChkDesktop"] = "Create a Desktop shortcut",
            ["ChkStartMenu"] = "Create Start Menu shortcuts",
            ["ChkAutoStart"] = "Start automatically with Windows (daily scheduled updates)",
            ["BtnCancel"] = "Cancel",
            ["BtnInstall"] = "Install Now",
            ["BtnFinish"] = "Finish",
            ["InstallingTitle"] = "Installing BingDailyWallpaper...",
            ["InstalledTitle"] = "✓ BingDailyWallpaper v0.3 Installed Successfully!",
            ["InstalledSubFmt"] = "Installed to: {0}",
            ["ChkLaunchNow"] = "Launch BingDailyWallpaper now",
            ["StepStopOld"] = "Checking for running instances...",
            ["StepCreateDirFmt"] = "Creating folder: {0}",
            ["StepRuntimeFmt"] = "Deploying runtime components ({0}/{1})...",
            ["StepAppFmt"] = "Extracting application files ({0}/{1})...",
            ["StepShortcuts"] = "Creating Desktop & Start Menu shortcuts...",
            ["StepRegistry"] = "Registering uninstaller in Control Panel...",
            ["ErrEmptyDir"] = "Please choose a valid installation directory.",
            ["NeedAdminMsg"] = "Installing into a system folder (such as Program Files) requires Administrator permission. Please approve the prompt or pick another folder."
        },
        "ja-JP" => new()
        {
            ["WindowTitle"] = "BingDailyWallpaper v0.3 セットアップ",
            ["HeaderTitle"] = "BingDailyWallpaper v0.3 のインストール",
            ["HeaderSubtitle"] = "Microsoft Bing 毎日の高画質壁紙ツール（Windows 10 / 11 x64）",
            ["InstallDirLabel"] = "インストール先フォルダー：",
            ["BrowseBtn"] = "参照...",
            ["DiskSpaceFmt"] = "ドライブ ({0}) の空き容量：{1:F1} GB  |  コントロールパネルからいつでも削除可能",
            ["DiskSpaceFallback"] = "インストール後はコントロールパネルからいつでもアンインストールできます",
            ["OptionsLabel"] = "ショートカットと起動オプション：",
            ["ChkDesktop"] = "デスクトップにショートカットを作成する",
            ["ChkStartMenu"] = "スタートメニューにショートカットを作成する",
            ["ChkAutoStart"] = "Windows 起動時に自動実行する（毎日自動で壁紙を更新）",
            ["BtnCancel"] = "キャンセル",
            ["BtnInstall"] = "インストール",
            ["BtnFinish"] = "完了",
            ["InstallingTitle"] = "BingDailyWallpaper をインストールしています...",
            ["InstalledTitle"] = "✓ BingDailyWallpaper v0.3 のインストールが完了しました！",
            ["InstalledSubFmt"] = "インストール先：{0}",
            ["ChkLaunchNow"] = "今すぐ BingDailyWallpaper を起動する",
            ["StepStopOld"] = "実行中のプロセスを確認中...",
            ["StepCreateDirFmt"] = "フォルダーを作成中：{0}",
            ["StepRuntimeFmt"] = "ランタイムコンポーネントを展開中 ({0}/{1})...",
            ["StepAppFmt"] = "アプリ本体をインストール中 ({0}/{1})...",
            ["StepShortcuts"] = "ショートカットを作成中...",
            ["StepRegistry"] = "アンインストール情報を登録中...",
            ["ErrEmptyDir"] = "有効なインストール先フォルダーを指定してください。",
            ["NeedAdminMsg"] = "Program Files などの保護されたフォルダーへのインストールには管理者権限が必要です。許可するか、別のフォルダーを選択してください。"
        },
        "ko-KR" => new()
        {
            ["WindowTitle"] = "BingDailyWallpaper v0.3 설치 마법사",
            ["HeaderTitle"] = "BingDailyWallpaper v0.3 설치",
            ["HeaderSubtitle"] = "Microsoft Bing 일일 고화질 배경화면 도구 (Windows 10 / 11 x64)",
            ["InstallDirLabel"] = "설치 위치 선택:",
            ["BrowseBtn"] = "찾아보기...",
            ["DiskSpaceFmt"] = "대상 드라이브 ({0}) 여유 공간: {1:F1} GB  |  제어판에서 언제든지 제거 가능",
            ["DiskSpaceFallback"] = "설치 후 Windows 제어판 → 프로그램 제거에서 언제든지 삭제할 수 있습니다",
            ["OptionsLabel"] = "바로 가기 및 시작 옵션:",
            ["ChkDesktop"] = "바탕화면에 빠른 실행 아이콘 생성",
            ["ChkStartMenu"] = "시작 메뉴에 빠른 실행 아이콘 생성",
            ["ChkAutoStart"] = "Windows 시작 시 자동 실행 (매일 예약된 시간에 배경화면 변경)",
            ["BtnCancel"] = "취소",
            ["BtnInstall"] = "지금 설치",
            ["BtnFinish"] = "완료",
            ["InstallingTitle"] = "BingDailyWallpaper 설치 중...",
            ["InstalledTitle"] = "✓ BingDailyWallpaper v0.3 설치가 완료되었습니다!",
            ["InstalledSubFmt"] = "설치 경로: {0}",
            ["ChkLaunchNow"] = "지금 BingDailyWallpaper 실행",
            ["StepStopOld"] = "실행 중인 이전 프로세스 확인 중...",
            ["StepCreateDirFmt"] = "설치 폴더 생성 중: {0}",
            ["StepRuntimeFmt"] = "런타임 구성 요소 배포 중 ({0}/{1})...",
            ["StepAppFmt"] = "프로그램 파일 설치 중 ({0}/{1})...",
            ["StepShortcuts"] = "바로 가기 아이콘 생성 중...",
            ["StepRegistry"] = "제어판 제거 정보 등록 중...",
            ["ErrEmptyDir"] = "유효한 설치 폴더를 선택해 주세요.",
            ["NeedAdminMsg"] = "Program Files 등 시스템 폴더에 설치하려면 관리자 권한이 필요합니다. 권한을 허용하거나 다른 폴더를 선택해 주세요."
        },
        _ => new()
        {
            ["WindowTitle"] = "BingDailyWallpaper v0.3 安装向导",
            ["HeaderTitle"] = "安装 BingDailyWallpaper v0.3",
            ["HeaderSubtitle"] = "微软必应每日高清壁纸自动获取与更换工具（Windows 10 / 11 x64）",
            ["InstallDirLabel"] = "选择安装位置：",
            ["BrowseBtn"] = "浏览...",
            ["DiskSpaceFmt"] = "目标磁盘 ({0}) 可用空间：{1:F1} GB  |  安装后可在“控制面板 -> 卸载程序”随时卸载",
            ["DiskSpaceFallback"] = "安装后可在 Windows 控制面板“卸载程序”中随时卸载",
            ["OptionsLabel"] = "快捷方式与启动选项：",
            ["ChkDesktop"] = "生成桌面快速启动图标",
            ["ChkStartMenu"] = "在开始菜单建立快速启动图标",
            ["ChkAutoStart"] = "开机自动启动（每日定时自动更换必应壁纸）",
            ["BtnCancel"] = "取消",
            ["BtnInstall"] = "立即安装",
            ["BtnFinish"] = "完成",
            ["InstallingTitle"] = "正在安装 BingDailyWallpaper...",
            ["InstalledTitle"] = "✓ BingDailyWallpaper v0.3 安装完成！",
            ["InstalledSubFmt"] = "已安装至：{0}",
            ["ChkLaunchNow"] = "立即启动 BingDailyWallpaper",
            ["StepStopOld"] = "正在检查运行中的旧版本进程...",
            ["StepCreateDirFmt"] = "正在创建安装目录：{0}",
            ["StepRuntimeFmt"] = "正在部署运行时组件 ({0}/{1})...",
            ["StepAppFmt"] = "正在安装主程序组件 ({0}/{1})...",
            ["StepShortcuts"] = "正在生成桌面与开始菜单快捷方式...",
            ["StepRegistry"] = "正在注册控制面板卸载信息...",
            ["ErrEmptyDir"] = "请选择有效的安装目录。",
            ["NeedAdminMsg"] = "安装到系统受保护目录（如 Program Files）需要管理员权限。您可以点击允许授权，或点击“浏览...”选择其他磁盘目录安装。"
        }
    };
}
