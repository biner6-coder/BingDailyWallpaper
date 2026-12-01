using System.IO;

namespace BingDailyWallpaper.Services;

public static class LoggerService
{
    private static readonly object SyncRoot = new();

    public static event Action<string>? LogAdded;

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? ex = null)
    {
        var full = ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}";
        Write("ERROR", full);
    }

    private static void Write(string level, string message)
    {
        var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}";
        try
        {
            lock (SyncRoot)
            {
                AppPaths.EnsureDataDirectories();
                var logPath = AppPaths.LogFilePath;
                if (File.Exists(logPath) && new FileInfo(logPath).Length > 2 * 1024 * 1024)
                {
                    var backup = logPath + ".old";
                    File.Move(logPath, backup, overwrite: true);
                }
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
        }
        catch
        {
            // Ignore logging IO failures so app never crashes due to log lock
        }

        try
        {
            LogAdded?.Invoke(line);
        }
        catch
        {
        }
    }
}
