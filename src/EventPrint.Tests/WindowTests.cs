using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using EventPrint.App;
using EventPrint.Tests;
using SkiaSharp;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace EventPrint.Tests;

/// <summary>The real window, drawn off-screen with real fonts and pictures, so a test can press its buttons and save what it looks like.</summary>
public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>()
        .UseSkia().WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Stands in for the Mac's printing system and remembers what it was asked to print.</summary>
public sealed class FakePrinters : IPrintSystem
{
    public List<(string Queue, string Paper, string File, int Copies)> Sent { get; } = [];
    public PrintResult Answer { get; set; } = new(true, "request id is DX400-1 (1 file(s))");

    public string Name => "a stand-in for tests";
    public string FileKind => "pdf";
    public IReadOnlyList<string> Queues() => ["Office_Laser", "FUJIFILM_DX400"];
    public IReadOnlyList<PaperSize> Papers(string queue) => queue == "FUJIFILM_DX400"
        ? [new("4x6.NMgn", "4 x 6 in (Borderless)", 288, 432, true), new("5x7.NMgn", "5 x 7 in (Borderless)", 360, 504, true)]
        : [];
    public PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions)
    {
        Sent.Add((queue, paper.Name, file, copies));
        return Answer;
    }
}

public class WindowTests
{

    private static async Task Settle(MainWindow window)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
        }
        await window.LastPapers;
        await window.LastPreview;
        await window.LastPrint;
        Dispatcher.UIThread.RunJobs();
    }

    private static void Shoot(MainWindow window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Save(Pictures.File(name));
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [AvaloniaFact]
    public async Task AnEventFromFirstPhotoToPrint()
    {
        using var s = new Scratch();
        var camera = s.Folder("camera");
        Scratch.Photo(Path.Combine(camera, "IMG_0001.jpg"), 1800, 1200, SKColors.Tomato);
        await Task.Delay(30);
        Scratch.Photo(Path.Combine(camera, "IMG_0002.jpg"), 1200, 1800, SKColors.SteelBlue);
        var data = new AppData(s.Folder("data"));
        data.Save(new Settings { Folder = camera, Printer = "FUJIFILM_DX400" });
        var printers = new FakePrinters();

        var window = new MainWindow(data, printers);
        window.Show();
        await Settle(window);

        // what was in the folder is listed newest first, the newest is picked, and nothing has printed by itself
        Assert.Equal(["IMG_0002.jpg", "IMG_0001.jpg"], window.PhotoList.Items.Cast<PhotoRow>().Select(r => r.Name));
        Assert.Equal("IMG_0002.jpg", ((PhotoRow)window.PhotoList.SelectedItem!).Name);
        Assert.Equal("4 x 6 in (Borderless)", window.PaperBox.SelectedItem!.ToString());
        Assert.Equal("Print", window.PrintButton.Content);
        Assert.NotNull(window.Preview.Source);
        Assert.Empty(printers.Sent);
        Shoot(window, "1-ready.png");

        // a new photo arrives from the camera: it goes to the top and is picked
        var arrived = Scratch.Photo(Path.Combine(camera, "IMG_0003.jpg"), 1800, 1200, SKColors.SeaGreen);
        window.LookForNewPhotos();
        await Task.Delay(1200);
        window.LookForNewPhotos();
        await Settle(window);
        Assert.Equal("IMG_0003.jpg", ((PhotoRow)window.PhotoList.SelectedItem!).Name);

        // two copies, Print
        Click(window.MoreButton);
        Click(window.PrintButton);
        await Settle(window);
        var sent = Assert.Single(printers.Sent);
        Assert.Equal(("FUJIFILM_DX400", "4x6.NMgn", 2), (sent.Queue, sent.Paper, sent.Copies));
        Assert.True(File.Exists(sent.File) && sent.File.EndsWith(".pdf"));
        File.Copy(sent.File, Pictures.File("sample-print.pdf"), overwrite: true);   // the file a printer would be handed
        Assert.Equal(2, ((PhotoRow)window.PhotoList.SelectedItem!).Printed);
        Assert.StartsWith("Sent 2 × 4 x 6 in (Borderless) of IMG_0003.jpg", window.StatusText.Text);
        Assert.Equal(2, data.LoadPrinted()[arrived]);
        Shoot(window, "2-printed.png");

        // with a frame chosen, the preview shows it
        window.SetFrame(Scratch.BottomBand(Path.Combine(s.Root, "branding.png"), 1800, 1200, SKColors.DarkGreen));
        await Settle(window);
        Assert.Equal("branding.png", window.FrameButton.Content);
        Shoot(window, "3-framed.png");

        // a print the printer turns down says so, and is not counted
        printers.Answer = new(false, "lp: The printer or class does not exist.");
        Click(window.PrintButton);
        await Settle(window);
        Assert.StartsWith("NOT PRINTED", window.StatusText.Text);
        Assert.Equal(2, ((PhotoRow)window.PhotoList.SelectedItem!).Printed);
        Shoot(window, "4-refused.png");
        window.Close();
    }

    [AvaloniaFact]
    public async Task ANewPhotoWaitsForPrintToBePressed_AndPracticeUsesNoPaper()
    {
        using var s = new Scratch();
        var camera = s.Folder("camera");
        Scratch.Photo(Path.Combine(camera, "before.jpg"), 1800, 1200, SKColors.Tomato);
        var data = new AppData(s.Folder("data"));
        data.Save(new Settings { Folder = camera, Printer = "FUJIFILM_DX400" });
        var printers = new FakePrinters();
        var window = new MainWindow(data, printers);
        window.Show();
        await Settle(window);
        Assert.Empty(printers.Sent);                                    // the photo already there is not printed

        Scratch.Photo(Path.Combine(camera, "santa-1.jpg"), 1800, 1200, SKColors.SeaGreen);
        window.LookForNewPhotos();
        await Task.Delay(1200);
        window.LookForNewPhotos();
        await Settle(window);
        Assert.Empty(printers.Sent);                                    // arriving is not printing
        Assert.Equal("santa-1.jpg", ((PhotoRow)window.PhotoList.SelectedItem!).Name);
        Click(window.PrintButton);
        await Settle(window);
        Assert.Equal(1, Assert.Single(printers.Sent).Copies);          // Print sends the one on screen
        window.Close();

        // a rehearsal: "practice": true in settings.json. The window looks the same; Print makes the file and sends nothing.
        var settings = data.LoadSettings();
        settings.Practice = true;
        data.Save(settings);
        window = new MainWindow(data, printers);
        window.Show();
        await Settle(window);
        Assert.Equal("Print", window.PrintButton.Content);
        Click(window.PrintButton);
        await Settle(window);
        Assert.Single(printers.Sent);                                   // nothing more went to the printer
        Assert.StartsWith("Practice:", window.StatusText.Text);
        Assert.Single(Directory.GetFiles(data.PracticeFolder));
        window.Close();
    }

    [AvaloniaFact]
    public async Task WithNothingSetUpTheWindowSaysWhatToDoFirst()
    {
        using var s = new Scratch();
        var window = new MainWindow(new AppData(s.Folder("data")), printers: null);
        window.Show();
        await Settle(window);
        Assert.Equal("Print", window.PrintButton.Content);
        Assert.True(window.EmptyText.IsVisible);
        Shoot(window, "0-first-run.png");
        window.Close();
    }
}

public class LegibilityTests
{
    /// <summary>The window at its smallest, with the longest names and messages it will meet: saved as a picture to be looked at.</summary>
    [AvaloniaFact]
    public async Task TheSmallestWindowWithTheLongestNames()
    {
        using var s = new Scratch();
        var camera = s.Folder("Santa at the Riverside Mall 2026 - Saturday morning session");
        Scratch.Photo(Path.Combine(camera, "DSC_20261205_103455_riverside_santa_0001.jpg"), 1800, 1200, SKColors.Tomato);
        var data = new AppData(s.Folder("data"));
        data.Save(new Settings { Folder = camera, Printer = "FUJIFILM DX400 long queue name (USB001)" });
        var window = new MainWindow(data, new LongNames()) { Width = 1120, Height = 640 };
        window.Show();
        window.SetFrame(Scratch.BottomBand(Path.Combine(s.Root, "Focal Point Photography Santa 2026 bottom band v3 FINAL.png"), 1800, 1200, SKColors.DarkGreen));
        for (var i = 0; i < 40; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); await Task.Delay(50); }
        await window.LastPapers;
        await window.LastPreview;
        window.PrintButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        await window.LastPrint;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.StartsWith("NOT PRINTED", window.StatusText.Text);
        Assert.Equal("Santa at t…g session", window.FolderButton.Content);
        window.CaptureRenderedFrame()?.Save(Pictures.File("5-small-long.png"));
        window.Close();
    }

    private sealed class LongNames : IPrintSystem
    {
        public string Name => "a stand-in for tests";
        public string FileKind => "jpeg";
        public IReadOnlyList<string> Queues() => ["FUJIFILM DX400 long queue name (USB001)"];
        public IReadOnlyList<PaperSize> Papers(string queue) => [new("670", "152 x 102 mm (6 x 4 in)", 432, 288, false)];
        public PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions) =>
            new(false, "The printer is out of paper or the roll that is loaded does not match this size. Load the 6 inch roll and try again.");
    }
}

public class LogoOnScreenTests
{
    [AvaloniaFact]
    public async Task TheLogoIsMovedAndSizedOnTheWindow_AndPrintsWhereItWasPut()
    {
        using var s = new Scratch();
        var camera = s.Folder("camera");
        Scratch.Photo(Path.Combine(camera, "IMG_0001.jpg"), 1800, 1200, SKColors.SeaGreen);
        var data = new AppData(s.Folder("data"));
        data.Save(new Settings { Folder = camera, Printer = "FUJIFILM_DX400" });
        var printers = new FakePrinters();
        var window = new MainWindow(data, printers);
        window.Show();

        async Task Settle()
        {
            for (var i = 0; i < 20; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(50); }
            await window.LastPapers; await window.LastPreview; await window.LastPrint;
            Dispatcher.UIThread.RunJobs();
        }
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        await Settle();
        Assert.False(window.LogoTools.IsVisible);                           // no branding, no logo keys

        window.SetFrame(Logos.Make(Path.Combine(s.Root, "studio-logo.png")));
        await Settle();
        Assert.True(window.LogoTools.IsVisible);
        Assert.False(window.LogoReset.IsEnabled);                           // nothing to put back yet

        Click(window.LogoBigger);
        await Settle();
        Assert.Equal(0.33, data.LoadSettings().BrandSize!.Value, 3);

        window.MoveLogoTo(0.22, 0.2);                                       // what dragging it does
        await Settle();
        Assert.True(window.LogoReset.IsEnabled);
        window.CaptureRenderedFrame()?.Save(Pictures.File("7-logo.png"));

        Click(window.PrintButton);
        await Settle();
        var sent = Assert.Single(printers.Sent);
        Assert.True(File.Exists(sent.File));

        Click(window.LogoReset);
        await Settle();
        var back = data.LoadSettings();
        Assert.Equal((null, null, null), (back.BrandX, back.BrandY, back.BrandSize));
        window.Close();
    }
}
