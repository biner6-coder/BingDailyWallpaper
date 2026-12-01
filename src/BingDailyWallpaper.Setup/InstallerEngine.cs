using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace BingDailyWallpaper.Setup;

public sealed class SetupOptions
{
    public string InstallDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        "BingDailyWallpaper");

    public string Language { get; set; } = SetupLocalization.DetectDefaultLanguage();

    public bool CreateDesktopShortcut { get; set; } = true;

    public bool CreateStartMenuShortcut { get; set; } = true;

    public bool EnableAutoStart { get; set; } = true;

    public string? CustomDesktopFolder { get; set; }

    public string? CustomStartMenuProgramsFolder { get; set; }

    public bool PreferUserRegistry { get; set; } = false;
}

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

public static class InstallerEngine
{
    public const string AppDisplayName = "BingDailyWallpaper";
    public const string AppVersion = "0.2";
    public const string UninstallSubKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\BingDailyWallpaper";

    public static async Task InstallAsync(
        SetupOptions options,
        IProgress<(int Percent, string Message)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var loc = SetupLocalization.GetTable(options.Language);
        var installDir = Path.GetFullPath(options.InstallDirectory.Trim());

        progress?.Report((5, loc["StepStopOld"]));
        StopExistingProcesses();

        progress?.Report((12, string.Format(loc["StepCreateDirFmt"], installDir)));
        Directory.CreateDirectory(installDir);

        await Task.Run(() =>
        {
            // 1. Copy shared self-contained .NET 8 Windows Desktop runtime files from Setup's extracted base directory
            var setupBaseDir = AppContext.BaseDirectory;
            if (!string.IsNullOrWhiteSpace(setupBaseDir) && Directory.Exists(setupBaseDir))
            {
                var runtimeFiles = Directory.GetFiles(setupBaseDir, "*", SearchOption.AllDirectories);
                int rtTotal = Math.Max(1, runtimeFiles.Length);
                int rtCopied = 0;

                foreach (var srcFile in runtimeFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var relPath = Path.GetRelativePath(setupBaseDir, srcFile);
                    var fileName = Path.GetFileName(srcFile);

                    // Skip Setup's own entry binaries (e.g. BingDailyWallpaper_v0.2-windows-x64.*)
                    if (fileName.StartsWith("BingDailyWallpaper_v", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var dstFile = Path.Combine(installDir, relPath);
                    var dstParent = Path.GetDirectoryName(dstFile);
                    if (!string.IsNullOrWhiteSpace(dstParent))
                        Directory.CreateDirectory(dstParent);

                    File.Copy(srcFile, dstFile, overwrite: true);
                    rtCopied++;
                    if (rtCopied % 15 == 0 || rtCopied == rtTotal)
                    {
                        int pct = 15 + (int)(rtCopied * 45.0 / rtTotal);
                        progress?.Report((pct, string.Format(loc["StepRuntimeFmt"], rtCopied, rtTotal)));
                    }
                }
            }

            // 2. Extract application & uninstaller binaries from payload.zip
            using var payloadStream = LoadEmbeddedPayloadStream()
                ?? throw new InvalidOperationException("Embedded payload.zip stream missing.");

            using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read);
            int totalEntries = Math.Max(1, archive.Entries.Count);
            int processed = 0;

            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var destinationPath = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                if (!destinationPath.StartsWith(installDir, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(destinationPath);
                }
                else
                {
                    var entryDir = Path.GetDirectoryName(destinationPath);
                    if (!string.IsNullOrWhiteSpace(entryDir))
                    {
                        Directory.CreateDirectory(entryDir);
                    }
                    entry.ExtractToFile(destinationPath, overwrite: true);
                }

                processed++;
                int pct = 60 + (int)(processed * 18.0 / totalEntries);
                progress?.Report((pct, string.Format(loc["StepAppFmt"], processed, totalEntries)));
            }
        }, cancellationToken).ConfigureAwait(false);

        var mainExePath = Path.Combine(installDir, "BingDailyWallpaper.exe");
        var uninstallExePath = Path.Combine(installDir, "Uninstall.exe");

        progress?.Report((82, loc["StepShortcuts"]));

        string createdDesktopShortcut = string.Empty;
        if (options.CreateDesktopShortcut)
        {
            var desktopDir = !string.IsNullOrWhiteSpace(options.CustomDesktopFolder)
                ? options.CustomDesktopFolder!
                : TryGetWritableFolder(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));

            createdDesktopShortcut = Path.Combine(desktopDir, "BingDailyWallpaper.lnk");
            ShortcutHelper.CreateShortcut(
                shortcutFilePath: createdDesktopShortcut,
                targetExePath: mainExePath,
                workingDirectory: installDir,
                description: "BingDailyWallpaper",
                iconPath: mainExePath);
        }

        string createdStartMenuFolder = string.Empty;
        if (options.CreateStartMenuShortcut)
        {
            var programsRoot = !string.IsNullOrWhiteSpace(options.CustomStartMenuProgramsFolder)
                ? options.CustomStartMenuProgramsFolder!
                : TryGetWritableFolder(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs));

            createdStartMenuFolder = Path.Combine(programsRoot, "BingDailyWallpaper");
            Directory.CreateDirectory(createdStartMenuFolder);

            ShortcutHelper.CreateShortcut(
                shortcutFilePath: Path.Combine(createdStartMenuFolder, "BingDailyWallpaper.lnk"),
                targetExePath: mainExePath,
                workingDirectory: installDir,
                description: "BingDailyWallpaper",
                iconPath: mainExePath);

            if (File.Exists(uninstallExePath))
            {
                var uninstLinkName = options.Language switch
                {
                    "zh-TW" => "解除安裝 BingDailyWallpaper.lnk",
                    "en-US" => "Uninstall BingDailyWallpaper.lnk",
                    "ja-JP" => "BingDailyWallpaper をアンインストール.lnk",
                    "ko-KR" => "BingDailyWallpaper 제거.lnk",
                    _ => "卸载 BingDailyWallpaper.lnk"
                };
                ShortcutHelper.CreateShortcut(
                    shortcutFilePath: Path.Combine(createdStartMenuFolder, uninstLinkName),
                    targetExePath: uninstallExePath,
                    workingDirectory: installDir,
                    description: "Uninstall BingDailyWallpaper",
                    iconPath: uninstallExePath);
            }
        }

        progress?.Report((92, loc["StepRegistry"]));
        var installedSizeKb = CalculateDirectorySizeKb(installDir);
        string regScope = RegisterUninstallerInControlPanel(installDir, mainExePath, uninstallExePath, installedSizeKb, options.PreferUserRegistry);

        if (options.EnableAutoStart)
        {
            try
            {
                using var runKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
                runKey?.SetValue("BingDailyWallpaper", $"\"{mainExePath}\" --minimized", RegistryValueKind.String);
            }
            catch
            {
            }
        }

        // Persist user's chosen setup language into app settings.json so app opens in that language immediately
        PersistInitialLanguageToAppSettings(options.Language);

        var manifest = new InstallManifest
        {
            AppName = AppDisplayName,
            Version = AppVersion,
            Language = options.Language,
            InstallDirectory = installDir,
            DesktopShortcutPath = createdDesktopShortcut,
            StartMenuFolderPath = createdStartMenuFolder,
            RegistryScope = regScope
        };

        var manifestJson = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(Path.Combine(installDir, "install-info.json"), manifestJson, cancellationToken).ConfigureAwait(false);

        progress?.Report((100, loc["InstalledTitle"]));
    }

    private static void PersistInitialLanguageToAppSettings(string languageCode)
    {
        try
        {
            var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BingDailyWallpaper");
            Directory.CreateDirectory(dataDir);
            var settingsPath = Path.Combine(dataDir, "settings.json");

            JsonObject rootObj;
            if (File.Exists(settingsPath))
            {
                rootObj = JsonNode.Parse(File.ReadAllText(settingsPath)) as JsonObject ?? new JsonObject();
            }
            else
            {
                rootObj = new JsonObject();
            }

            rootObj["Language"] = languageCode;
            File.WriteAllText(settingsPath, rootObj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
        }
    }

    public static void LaunchInstalledApp(string installDir)
    {
        var mainExePath = Path.Combine(installDir, "BingDailyWallpaper.exe");
        if (!File.Exists(mainExePath))
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{mainExePath}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = mainExePath,
                    WorkingDirectory = installDir,
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }
    }

    private static Stream? LoadEmbeddedPayloadStream()
    {
        var asm = Assembly.GetExecutingAssembly();
        return asm.GetManifestResourceStream("payload.zip");
    }

    private static string RegisterUninstallerInControlPanel(
        string installDir,
        string mainExePath,
        string uninstallExePath,
        int sizeKb,
        bool preferUserRegistry)
    {
        if (!preferUserRegistry)
        {
            try
            {
                using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var key = hklm.CreateSubKey(UninstallSubKeyPath, writable: true);
                if (key is not null)
                {
                    WriteUninstallValues(key, installDir, mainExePath, uninstallExePath, sizeKb);
                    return "HKLM";
                }
            }
            catch
            {
            }
        }

        using var hkcuKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BingDailyWallpaper", writable: true);
        if (hkcuKey is not null)
        {
            WriteUninstallValues(hkcuKey, installDir, mainExePath, uninstallExePath, sizeKb);
        }
        return "HKCU";
    }

    private static void WriteUninstallValues(
        RegistryKey key,
        string installDir,
        string mainExePath,
        string uninstallExePath,
        int sizeKb)
    {
        key.SetValue("DisplayName", AppDisplayName, RegistryValueKind.String);
        key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
        key.SetValue("Publisher", AppDisplayName, RegistryValueKind.String);
        key.SetValue("DisplayIcon", $"{mainExePath},0", RegistryValueKind.String);
        key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
        key.SetValue("UninstallString", $"\"{uninstallExePath}\"", RegistryValueKind.String);
        key.SetValue("QuietUninstallString", $"\"{uninstallExePath}\" --silent", RegistryValueKind.String);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
        key.SetValue("EstimatedSize", Math.Max(1, sizeKb), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static string TryGetWritableFolder(string preferredCommonFolder, string fallbackUserFolder)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(preferredCommonFolder))
            {
                Directory.CreateDirectory(preferredCommonFolder);
                var probe = Path.Combine(preferredCommonFolder, $".bdw_probe_{Guid.NewGuid():N}");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return preferredCommonFolder;
            }
        }
        catch
        {
        }

        Directory.CreateDirectory(fallbackUserFolder);
        return fallbackUserFolder;
    }

    private static int CalculateDirectorySizeKb(string dir)
    {
        try
        {
            long bytes = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                .Sum(f => new FileInfo(f).Length);
            return (int)(bytes / 1024);
        }
        catch
        {
            return 1024;
        }
    }

    private static void StopExistingProcesses()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("BingDailyWallpaper"))
            {
                try
                {
                    p.Kill();
                    p.WaitForExit(3000);
                }
                catch
                {
                }
                finally
                {
                    p.Dispose();
                }
            }
        }
        catch
        {
        }
    }
}
