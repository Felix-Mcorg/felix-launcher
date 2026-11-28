using Avalonia;
using Felix.Core.Settings;

namespace Felix.Launcher;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        StartupArgs.Current = StartupArgs.Parse(args);
        CrashLog.Install(StartupArgs.Current.InstallRoot ?? LauncherPaths.DefaultInstallRoot);

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            CrashLog.Write("Impossible de démarrer l'interface", ex);
            throw;
        }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect();
}
