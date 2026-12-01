using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace BingDailyWallpaper.Uninstaller;

public sealed class InstallManifest
{
    public string AppName { get; set; } = "BingDailyWallpaper";
    public string Version { get; set; } = "0.2";
    public string Language { get; set; } = "zh-CN";
    public string InstallDirectory { get; set; } = string.Empty;
    public string DesktopShortcutPath { get; set; } = string.Empty;
    public string StartMenuFolderPath { get; set; } = string.Empty;
    public string RegistryScope { get; set; } = "HKLM";
}

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool silent = e.Args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase) ||
                                      a.Equals("/S", StringComparison.OrdinalIgnoreCase));

        string? overrideDir = e.Args
            .FirstOrDefault(a => a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))?["--dir=".Length..]?.Trim('"');

        if (silent)
        {
            bool removeCfg = e.Args.Any(a => a.Equals("--remove-config", StringComparison.OrdinalIgnoreCase));
            ExecuteUninstall(overrideDir, removeUserSettingsCache: removeCfg);
            Environment.Exit(0);
            return;
        }

        var win = new UninstallWindow(overrideDir);
        MainWindow = win;
        win.Show();
    }

    public static void ExecuteUninstall(string? explicitInstallDir, bool removeUserSettingsCache)
    {
        var installDir = !string.IsNullOrWhiteSpace(explicitInstallDir)
            ? Path.GetFullPath(explicitInstallDir)
            : AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        InstallManifest? manifest = null;
        var manifestPath = Path.Combine(installDir, "install-info.json");
        if (File.Exists(manifestPath))
        {
            try
            {
                manifest = JsonSerializer.Deserialize<InstallManifest>(File.ReadAllText(manifestPath));
            }
            catch
            {
            }
        }

        // 1. Stop running BingDailyWallpaper instances gracefully
        StopRunningApplication(installDir);

        // 2. Delete Desktop shortcut(s)
        var desktopCandidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(manifest?.DesktopShortcutPath))
            desktopCandidates.Add(manifest.DesktopShortcutPath);
        desktopCandidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "BingDailyWallpaper.lnk"));
        desktopCandidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "BingDailyWallpaper.lnk"));

        foreach (var lnk in desktopCandidates.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
        }

        // 3. Delete Start Menu folder(s)
        var startMenuCandidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(manifest?.StartMenuFolderPath))
            startMenuCandidates.Add(manifest.StartMenuFolderPath);
        startMenuCandidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "BingDailyWallpaper"));
        startMenuCandidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BingDailyWallpaper"));

        foreach (var dir in startMenuCandidates.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); } catch { }
        }

        // 4. Remove AutoStart registry entry
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            runKey?.DeleteValue("BingDailyWallpaper", throwOnMissingValue: false);
        }
        catch
        {
        }

        // 5. Remove Control Panel Uninstall registry entries (both HKLM and HKCU)
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            hklm.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\BingDailyWallpaper", throwOnMissingSubKey: false);
        }
        catch
        {
        }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BingDailyWallpaper", throwOnMissingSubKey: false);
        }
        catch
        {
        }

        // 6. Optional: remove settings cache in LocalAppData (downloaded wallpapers in Pictures are ALWAYS preserved)
        if (removeUserSettingsCache)
        {
            try
            {
                var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BingDailyWallpaper");
                if (Directory.Exists(appData))
                {
                    Directory.Delete(appData, recursive: true);
                }
            }
            catch
            {
            }
        }

        // 7. Schedule directory removal immediately after Uninstall.exe exits (do not delete runtime DLLs while still executing)
        if (Directory.Exists(installDir) && IsSafeDirectoryToDelete(installDir))
        {
            var currentBase = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(Path.GetFullPath(installDir).TrimEnd(Path.DirectorySeparatorChar), currentBase, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Directory.Delete(installDir, recursive: true);
                    return;
                }
                catch
                {
                }
            }

            ScheduleSelfDirectoryRemoval(installDir);
        }
    }

    private static void StopRunningApplication(string installDir)
    {
        try
        {
            foreach (var proc in Process.GetProcessesByName("BingDailyWallpaper"))
            {
                try
                {
                    proc.Kill();
                    proc.WaitForExit(3000);
                }
                catch
                {
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
        }
    }

    private static bool IsSafeDirectoryToDelete(string path)
    {
        var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
        var root = Path.GetPathRoot(full)?.TrimEnd(Path.DirectorySeparatorChar);
        if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            return false;

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd(Path.DirectorySeparatorChar);
        var pfx86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).TrimEnd(Path.DirectorySeparatorChar);
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd(Path.DirectorySeparatorChar);

        return !string.Equals(full, pf, StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(full, pfx86, StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(full, win, StringComparison.OrdinalIgnoreCase);
    }

    private static void ScheduleSelfDirectoryRemoval(string installDir)
    {
        try
        {
            var cmdArgs = $"/c ping 127.0.0.1 -n 2 >nul & for /L %i in (1,1,12) do @(if exist \"{installDir}\" (rmdir /s /q \"{installDir}\" >nul 2>&1 & ping 127.0.0.1 -n 2 >nul))";
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = cmdArgs,
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetTempPath()
            });
        }
        catch
        {
        }
    }
}
