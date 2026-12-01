using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text.Json;
using System.Windows;

namespace BingDailyWallpaper.Uninstaller;

public partial class UninstallWindow : Window
{
    private readonly string? _overrideDir;
    private readonly string _langCode;

    public UninstallWindow(string? overrideDir)
    {
        InitializeComponent();
        _overrideDir = overrideDir;
        _langCode = DetectLanguage(overrideDir);
        ApplyLocalization(_langCode);
    }

    private static string DetectLanguage(string? overrideDir)
    {
        try
        {
            var installDir = !string.IsNullOrWhiteSpace(overrideDir)
                ? Path.GetFullPath(overrideDir)
                : AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var manifestPath = Path.Combine(installDir, "install-info.json");
            if (File.Exists(manifestPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                if (doc.RootElement.TryGetProperty("Language", out var l) && !string.IsNullOrWhiteSpace(l.GetString()))
                {
                    return l.GetString()!;
                }
            }
        }
        catch
        {
        }

        var ui = CultureInfo.CurrentUICulture.Name;
        if (ui.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) || ui.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase)) return "zh-TW";
        if (ui.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh-CN";
        if (ui.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return "ja-JP";
        if (ui.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) return "ko-KR";
        return "en-US";
    }

    private void ApplyLocalization(string code)
    {
        switch (code)
        {
            case "zh-TW":
                Title = "解除安裝 BingDailyWallpaper";
                UninstHeaderTitle.Text = "解除安裝 BingDailyWallpaper v0.2";
                UninstHeaderSub.Text = "從您的電腦移除 BingDailyWallpaper 程式";
                MessageText.Text = "確定要解除安裝 BingDailyWallpaper 嗎？您先前下載在圖片目錄中的 1080P / 4K 桌布將完整保留。";
                RemoveConfigCheckBox.Content = "同時刪除設定檔與快取（仍保留已下載的桌布圖片）";
                CancelBtn.Content = "取消";
                UninstallBtn.Content = "確認解除安裝";
                break;
            case "en-US":
                Title = "Uninstall BingDailyWallpaper";
                UninstHeaderTitle.Text = "Uninstall BingDailyWallpaper v0.2";
                UninstHeaderSub.Text = "Remove BingDailyWallpaper from your computer";
                MessageText.Text = "Are you sure you want to uninstall BingDailyWallpaper? All 1080P / 4K wallpapers already saved in your Pictures folders will be preserved.";
                RemoveConfigCheckBox.Content = "Also delete app configuration & log cache (keeps downloaded wallpapers)";
                CancelBtn.Content = "Cancel";
                UninstallBtn.Content = "Uninstall";
                break;
            case "ja-JP":
                Title = "BingDailyWallpaper のアンインストール";
                UninstHeaderTitle.Text = "BingDailyWallpaper v0.2 のアンインストール";
                UninstHeaderSub.Text = "お使いの PC から BingDailyWallpaper を削除します";
                MessageText.Text = "BingDailyWallpaper をアンインストールしますか？ピクチャフォルダーに保存済みの 1080P / 4K 壁紙画像はそのまま保持されます。";
                RemoveConfigCheckBox.Content = "設定ファイルとログキャッシュも削除する（保存済みの壁紙は残す）";
                CancelBtn.Content = "キャンセル";
                UninstallBtn.Content = "アンインストール";
                break;
            case "ko-KR":
                Title = "BingDailyWallpaper 제거";
                UninstHeaderTitle.Text = "BingDailyWallpaper v0.2 제거";
                UninstHeaderSub.Text = "컴퓨터에서 BingDailyWallpaper 프로그램을 제거합니다";
                MessageText.Text = "BingDailyWallpaper를 제거하시겠습니까? 사진 폴더에 이미 다운로드한 1080P / 4K 배경화면 이미지는 그대로 유지됩니다.";
                RemoveConfigCheckBox.Content = "앱 설정 및 로그 캐시도 함께 삭제 (다운로드한 배경화면은 유지)";
                CancelBtn.Content = "취소";
                UninstallBtn.Content = "제거 확인";
                break;
            default:
                Title = "卸载 BingDailyWallpaper";
                UninstHeaderTitle.Text = "卸载 BingDailyWallpaper v0.2";
                UninstHeaderSub.Text = "从您的计算机移除 BingDailyWallpaper 程序";
                MessageText.Text = "确定要卸载 BingDailyWallpaper 吗？您以前下载保存在照片目录中的 1080P / 4K 壁纸图片将被完整保留。";
                RemoveConfigCheckBox.Content = "同时删除应用配置文件与日志缓存（仍保留已下载的壁纸图片）";
                CancelBtn.Content = "取消";
                UninstallBtn.Content = "确认卸载";
                break;
        }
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
                    return;
                }
            }
        }

        UninstallBtn.IsEnabled = false;
        CancelBtn.IsEnabled = false;
        RemoveConfigCheckBox.IsEnabled = false;

        await Task.Run(() => App.ExecuteUninstall(_overrideDir, removeConfig));

        var doneMsg = _langCode switch
        {
            "zh-TW" => "BingDailyWallpaper 已成功解除安裝！",
            "en-US" => "BingDailyWallpaper has been uninstalled successfully!",
            "ja-JP" => "BingDailyWallpaper をアンインストールしました！",
            "ko-KR" => "BingDailyWallpaper가 성공적으로 제거되었습니다!",
            _ => "BingDailyWallpaper 已成功从您的电脑卸载！"
        };

        MessageBox.Show(this, doneMsg, "BingDailyWallpaper", MessageBoxButton.OK, MessageBoxImage.Information);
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
