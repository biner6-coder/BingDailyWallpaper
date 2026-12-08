using System.Runtime.InteropServices;

namespace BingDailyWallpaper.Services;

public static class ChineseScriptConverter
{
    private const uint LCMAP_TRADITIONAL_CHINESE = 0x04000000;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int LCMapStringEx(
        string lpLocaleName,
        uint dwMapFlags,
        string lpSrcStr,
        int cchSrc,
        [Out] char[]? lpDestStr,
        int cchDest,
        IntPtr lpVersionInformation,
        IntPtr lpReserved,
        IntPtr sortHandle);

    public static string ToTraditional(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return input ?? string.Empty;

        try
        {
            int len = LCMapStringEx("zh-CN", LCMAP_TRADITIONAL_CHINESE, input, input.Length, null, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (len <= 0)
                return input;

            var buffer = new char[len];
            int written = LCMapStringEx("zh-CN", LCMAP_TRADITIONAL_CHINESE, input, input.Length, buffer, len, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            return written > 0 ? new string(buffer, 0, written) : input;
        }
        catch
        {
            return input;
        }
    }

    public static bool ContainsChineseCharacters(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        foreach (var ch in text)
        {
            if (ch >= '\u4E00' && ch <= '\u9FFF')
                return true;
        }
        return false;
    }
}
