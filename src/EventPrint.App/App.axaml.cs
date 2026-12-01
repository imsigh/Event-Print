using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using EventPrint.Core;

namespace EventPrint.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(new AppData(Program.DataFolder), CupsPrintSystem.Available ? new CupsPrintSystem() : null);
        base.OnFrameworkInitializationCompleted();
    }
}
