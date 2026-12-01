using Avalonia;

namespace EventPrint.App;

internal static class Program
{
    /// <summary>"--data &lt;folder&gt;" keeps settings and print files somewhere else, for trying things out.</summary>
    public static string? DataFolder { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        var at = Array.IndexOf(args, "--data");
        if (at >= 0 && at + 1 < args.Length) DataFolder = args[at + 1];
        if (Cli.Run(args, new EventPrint.Core.AppData(DataFolder), Platform.PrintSystem(new EventPrint.Core.AppData(DataFolder))) is { } code)
        {
            Environment.ExitCode = code;
            return;
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
