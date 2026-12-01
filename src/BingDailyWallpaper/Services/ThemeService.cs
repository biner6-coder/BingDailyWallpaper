using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using BingDailyWallpaper.Models;

namespace BingDailyWallpaper.Services;

public static class ThemeService
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    private static ResourceDictionary? _activeThemeDict;

    public static AppThemeMode CurrentTheme { get; private set; } = AppThemeMode.Light;

    public static event Action<AppThemeMode>? ThemeChanged;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyTheme(AppThemeMode theme, Window? targetWindow = null)
    {
        CurrentTheme = theme;
        var dict = BuildThemeDictionary(theme);

        var app = System.Windows.Application.Current;
        if (app is not null)
        {
            if (_activeThemeDict is not null)
            {
                app.Resources.MergedDictionaries.Remove(_activeThemeDict);
            }
            app.Resources.MergedDictionaries.Add(dict);
            _activeThemeDict = dict;

            foreach (Window win in app.Windows)
            {
                ApplyWindowTitleBarTheme(win, theme == AppThemeMode.Dark);
            }
        }

        if (targetWindow is not null)
        {
            ApplyWindowTitleBarTheme(targetWindow, theme == AppThemeMode.Dark);
        }

        ThemeChanged?.Invoke(theme);
    }

    public static void ApplyWindowTitleBarTheme(Window window, bool isDark)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
                return;

            int useDark = isDark ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDark, sizeof(int));
            }
        }
        catch
        {
        }
    }

    private static ResourceDictionary BuildThemeDictionary(AppThemeMode mode)
    {
        var d = new ResourceDictionary();
        static SolidColorBrush BrushHex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            b.Freeze();
            return b;
        }

        if (mode == AppThemeMode.Dark)
        {
            d["AppBgBrush"] = BrushHex("#0F172A");
            d["SidebarBgBrush"] = BrushHex("#151F32");
            d["CardBgBrush"] = BrushHex("#1E293B");
            d["SubtleCardBgBrush"] = BrushHex("#162033");
            d["CardBorderBrush"] = BrushHex("#334155");
            d["HoverBgBrush"] = BrushHex("#243247");
            d["InputBgBrush"] = BrushHex("#0F172A");
            d["InputDisabledBgBrush"] = BrushHex("#1A2436");
            d["InputBorderBrush"] = BrushHex("#475569");
            d["PrimaryBrush"] = BrushHex("#10B981");
            d["PrimaryHoverBrush"] = BrushHex("#059669");
            d["PrimaryPressedBrush"] = BrushHex("#047857");
            d["PrimaryLightBrush"] = BrushHex("#133B34");
            d["PrimaryTextAccentBrush"] = BrushHex("#34D399");
            d["SecondaryBtnBgBrush"] = BrushHex("#263449");
            d["SecondaryBtnHoverBrush"] = BrushHex("#334155");
            d["SecondaryBtnPressedBrush"] = BrushHex("#475569");
            d["SecondaryBtnTextBrush"] = BrushHex("#F1F5F9");
            d["SecondaryBtnBorderBrush"] = BrushHex("#475569");
            d["TagNeutralBgBrush"] = BrushHex("#334155");
            d["TagNeutralFgBrush"] = BrushHex("#E2E8F0");
            d["TagRegionBgBrush"] = BrushHex("#1E3A5F");
            d["TagRegionFgBrush"] = BrushHex("#93C5FD");
            d["TextPrimaryBrush"] = BrushHex("#F8FAFC");
            d["TextSecondaryBrush"] = BrushHex("#CBD5E1");
            d["TextMutedBrush"] = BrushHex("#94A3B8");
        }
        else
        {
            d["AppBgBrush"] = BrushHex("#F4F7F9");
            d["SidebarBgBrush"] = BrushHex("#FFFFFF");
            d["CardBgBrush"] = BrushHex("#FFFFFF");
            d["SubtleCardBgBrush"] = BrushHex("#F8FAFC");
            d["CardBorderBrush"] = BrushHex("#E3E8EE");
            d["HoverBgBrush"] = BrushHex("#F3F6F8");
            d["InputBgBrush"] = BrushHex("#FFFFFF");
            d["InputDisabledBgBrush"] = BrushHex("#F3F4F6");
            d["InputBorderBrush"] = BrushHex("#D1D5DB");
            d["PrimaryBrush"] = BrushHex("#0D9F6E");
            d["PrimaryHoverBrush"] = BrushHex("#09875D");
            d["PrimaryPressedBrush"] = BrushHex("#066E4B");
            d["PrimaryLightBrush"] = BrushHex("#ECFDF5");
            d["PrimaryTextAccentBrush"] = BrushHex("#065F46");
            d["SecondaryBtnBgBrush"] = BrushHex("#FFFFFF");
            d["SecondaryBtnHoverBrush"] = BrushHex("#F3F4F6");
            d["SecondaryBtnPressedBrush"] = BrushHex("#E5E7EB");
            d["SecondaryBtnTextBrush"] = BrushHex("#1F2937");
            d["SecondaryBtnBorderBrush"] = BrushHex("#D1D5DB");
            d["TagNeutralBgBrush"] = BrushHex("#F3F4F6");
            d["TagNeutralFgBrush"] = BrushHex("#374151");
            d["TagRegionBgBrush"] = BrushHex("#EFF6FF");
            d["TagRegionFgBrush"] = BrushHex("#1D4ED8");
            d["TextPrimaryBrush"] = BrushHex("#111827");
            d["TextSecondaryBrush"] = BrushHex("#374151");
            d["TextMutedBrush"] = BrushHex("#6B7280");
        }

        return d;
    }
}
