using System.Security.Principal;
using System.Windows;

namespace BingDailyWallpaper.Setup;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool silent = e.Args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase) ||
                                      a.Equals("/S", StringComparison.OrdinalIgnoreCase));

        var parsedOpts = ParseOptions(e.Args);

        if (silent)
        {
            try
            {
                await InstallerEngine.InstallAsync(parsedOpts);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Silent install failed: {ex}");
                Shutdown(1);
            }
            return;
        }

        bool autoStartElevatedInstall = e.Args.Any(a => a.Equals("--elevated-gui", StringComparison.OrdinalIgnoreCase));
        var win = new SetupWindow(autoStartElevatedInstall ? parsedOpts : null);
        MainWindow = win;
        win.Show();
    }

    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static SetupOptions ParseOptions(string[] args)
    {
        var opts = new SetupOptions();
        foreach (var arg in args)
        {
            if (arg.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                opts.InstallDirectory = arg["--dir=".Length..].Trim('"');
            else if (arg.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))
                opts.Language = arg["--lang=".Length..].Trim('"');
            else if (arg.StartsWith("--desktop=", StringComparison.OrdinalIgnoreCase))
                opts.CreateDesktopShortcut = bool.Parse(arg["--desktop=".Length..]);
            else if (arg.StartsWith("--startmenu=", StringComparison.OrdinalIgnoreCase))
                opts.CreateStartMenuShortcut = bool.Parse(arg["--startmenu=".Length..]);
            else if (arg.StartsWith("--autostart=", StringComparison.OrdinalIgnoreCase))
                opts.EnableAutoStart = bool.Parse(arg["--autostart=".Length..]);
            else if (arg.StartsWith("--desktop-dir=", StringComparison.OrdinalIgnoreCase))
                opts.CustomDesktopFolder = arg["--desktop-dir=".Length..].Trim('"');
            else if (arg.StartsWith("--startmenu-dir=", StringComparison.OrdinalIgnoreCase))
                opts.CustomStartMenuProgramsFolder = arg["--startmenu-dir=".Length..].Trim('"');
            else if (arg.Equals("--user-registry", StringComparison.OrdinalIgnoreCase))
                opts.PreferUserRegistry = true;
        }
        return opts;
    }
}
