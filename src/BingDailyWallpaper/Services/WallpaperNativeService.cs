using System.IO;
using System.Runtime.InteropServices;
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
            throw new FileNotFoundException("Wallpaper image file not found.", imagePath);
        }

        var fullPath = Path.GetFullPath(imagePath);

        try
        {
            using var desktopKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", writable: true);
            if (desktopKey is not null)
            {
                // WallpaperStyle = 10 (Fill) for Windows 10 & 11 crisp aspect-ratio scaling
                desktopKey.SetValue("WallpaperStyle", "10", RegistryValueKind.String);
                desktopKey.SetValue("TileWallpaper", "0", RegistryValueKind.String);
            }
        }
        catch (Exception ex)
        {
            LoggerService.Warn($"Registry WallpaperStyle update warning: {ex.Message}");
        }

        var ok = SystemParametersInfoW(
            SPI_SETDESKWALLPAPER,
            0,
            fullPath,
            SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);

        if (!ok)
        {
            var err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"SystemParametersInfoW failed to set desktop wallpaper (Win32 Error: {err}).");
        }

        LoggerService.Info($"Desktop wallpaper updated: {fullPath}");
    }
}
