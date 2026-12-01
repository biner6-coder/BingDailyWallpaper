using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace BingDailyWallpaper.Services;

public static class WallpaperNativeService
{
    private const uint SPI_SETDESKWALLPAPER = 0x0014;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDWININICHANGE = 0x02;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoW(
        uint uiAction,
        uint uiParam,
        string pvParam,
        uint fWinIni);

    public static void SetDesktopWallpaper(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            throw new FileNotFoundException("找不到要设置的壁纸文件。", imagePath);
        }

        var fullPath = Path.GetFullPath(imagePath);

        try
        {
            using var desktopKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", writable: true);
            if (desktopKey is not null)
            {
                // WallpaperStyle = 10 (Fill / 填充) for Windows 10 & 11 crisp aspect-ratio scaling
                desktopKey.SetValue("WallpaperStyle", "10", RegistryValueKind.String);
                desktopKey.SetValue("TileWallpaper", "0", RegistryValueKind.String);
            }
        }
        catch (Exception ex)
        {
            LoggerService.Warn($"写入桌面壁纸填充样式注册表项时出现警告: {ex.Message}");
        }

        var ok = SystemParametersInfoW(
            SPI_SETDESKWALLPAPER,
            0,
            fullPath,
            SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);

        if (!ok)
        {
            var err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"调用系统 API 设置桌面壁纸失败 (Win32 Error: {err})。");
        }

        LoggerService.Info($"已设置桌面壁纸: {fullPath}");
    }

    public static async Task<bool> SetLockScreenWallpaperAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            return false;

        var fullPath = Path.GetFullPath(imagePath);

        const string psScript = @"
$ErrorActionPreference = 'Stop'
$imgPath = $env:BDW_LOCK_IMG
[Windows.System.UserProfile.LockScreen,Windows.System.UserProfile,ContentType=WindowsRuntime] | Out-Null
[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime] | Out-Null
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$methods = [System.WindowsRuntimeSystemExtensions].GetMethods()
$asTaskGeneric = ($methods | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
$asTaskAction = ($methods | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' })[0]
$getFileTask = $asTaskGeneric.MakeGenericMethod([Windows.Storage.StorageFile]).Invoke($null, @([Windows.Storage.StorageFile]::GetFileFromPathAsync($imgPath)))
$storageFile = $getFileTask.GetAwaiter().GetResult()
$setLockTask = $asTaskAction.Invoke($null, @([Windows.System.UserProfile.LockScreen]::SetImageFileAsync($storageFile)))
$setLockTask.GetAwaiter().GetResult()
";

        try
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(psScript));
            var systemPs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(systemPs))
            {
                systemPs = "powershell.exe";
            }

            var psi = new ProcessStartInfo
            {
                FileName = systemPs,
                Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -EncodedCommand {encoded}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            psi.Environment["BDW_LOCK_IMG"] = fullPath;

            using var proc = Process.Start(psi);
            if (proc is null)
                return false;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(20));

            await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            if (proc.ExitCode == 0)
            {
                LoggerService.Info($"已同步设置锁屏壁纸: {fullPath}");
                return true;
            }

            var stderr = await proc.StandardError.ReadToEndAsync(CancellationToken.None).ConfigureAwait(false);
            LoggerService.Warn($"设置锁屏壁纸返回非零状态 ({proc.ExitCode}): {stderr.Trim()}");
            return false;
        }
        catch (Exception ex)
        {
            LoggerService.Warn($"同步锁屏壁纸失败: {ex.Message}");
            return false;
        }
    }
}
