using EventPrint.Core;
using EventPrint.Printing.Mac;
using EventPrint.Printing.Windows;

namespace EventPrint.App;

/// <summary>
/// The one place that knows which computer this is. It hands the app the printing part for that system; the app
/// only ever sees <see cref="IPrintSystem"/>. Null means this system has no printing part, and the app practises.
/// </summary>
public static class Platform
{
    public static IPrintSystem? PrintSystem(AppData data)
    {
        if (OperatingSystem.IsMacOS()) return new CupsPrintSystem();
        if (OperatingSystem.IsWindows()) return new WindowsPrintSystem(Path.Combine(data.Root, "driver"));
        return null;
    }
}
