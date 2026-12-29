using Avalonia;
using MedicalStore.Core;

namespace MedicalStore.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var paths = new AppPaths();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => paths.Log("FATAL " + e.ExceptionObject);
        if (args.Contains("--smoke")) return SmokeTest.Run(paths).GetAwaiter().GetResult();
        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception e)
        {
            paths.Log("FATAL " + e);
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
