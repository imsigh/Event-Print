using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using EventPrint.App;
using EventPrint.Printing.Windows;
using SkiaSharp;

namespace EventPrint.Tests;

/// <summary>The part of printing that differs by system. No test here sends anything to a printer.</summary>
public class PrintingPartsTests
{
    [Fact]
    public void OnWindowsThePaperListComesFromThePrintersOwnDriver()
    {
        if (!OperatingSystem.IsWindows()) return;
        var windows = new WindowsPrintSystem(Path.Combine(Path.GetTempPath(), "eventprint-tests", "driver"));
        // The PDF printer Windows comes with: always there, and asking it questions moves no paper.
        var queue = windows.Queues().FirstOrDefault(q => q == "Microsoft Print to PDF");
        if (queue is null) return;

        var papers = windows.Papers(queue);
        var letter = papers.First(p => p.Label == "Letter");
        Assert.Equal((8.5, 11.0), (Math.Round(letter.ShortIn, 2), Math.Round(letter.LongIn, 2)));
        Assert.Equal("1", letter.Name);                                    // the driver's own number for the size
        Assert.Empty(windows.Papers("no such printer"));
        Assert.False(windows.Send("no such printer", letter, "nothing.jpg", 1, []).Ok);
    }

    [Fact]
    public void ThePrintingPartCanBeAskedWhatAComputerHasWithoutOpeningTheWindow()
    {
        using var s = new Scratch();
        var data = new AppData(s.Folder("data"));
        var printers = new FakePrinters();
        var photo = Scratch.Photo(Path.Combine(s.Root, "a.jpg"), 1800, 1200, SKColors.Tomato);

        Assert.Null(Cli.Run([], data, printers));                         // nothing asked: the window opens
        Assert.Equal(0, Cli.Run(["--check", "FUJIFILM_DX400"], data, printers));
        var report = File.ReadAllText(Path.Combine(data.Root, "check.txt"));
        Assert.Contains("4x6.NMgn | 4 x 6 in (Borderless) | 4 x 6 | yes", report);

        Assert.Equal(0, Cli.Run(["--print", photo, "--paper", "5x7", "--practice"], data, printers));
        Assert.Empty(printers.Sent);
        Assert.Single(Directory.GetFiles(data.PracticeFolder));

        Assert.Equal(0, Cli.Run(["--print", photo, "--printer", "FUJIFILM_DX400", "--paper", "5x7.NMgn", "--copies", "3"], data, printers));
        Assert.Equal(("FUJIFILM_DX400", "5x7.NMgn", 3), (printers.Sent[0].Queue, printers.Sent[0].Paper, printers.Sent[0].Copies));
    }

    [AvaloniaFact]
    public async Task TheFirstTimeTheDx400IsPickedIfThereIsOne_AndNoOtherPrinterIsPickedUnasked()
    {
        using var s = new Scratch();
        var window = new MainWindow(new AppData(s.Folder("with")), new FakePrinters());
        window.Show();
        await window.LastPapers;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("FUJIFILM_DX400", window.PrinterBox.SelectedItem);
        Assert.Equal("Print", window.PrintButton.Content);
        window.Close();

        var none = new MainWindow(new AppData(s.Folder("without")), new OnlyAnOfficePrinter());
        none.Show();
        await none.LastPapers;
        Dispatcher.UIThread.RunJobs();
        Assert.Null(none.PrinterBox.SelectedItem);
        Assert.Equal("Choose the printer to begin.", none.StatusText.Text);

        // picking one by hand asks it for its paper and makes real printing possible
        none.PrinterBox.SelectedItem = "Office_Laser";
        await none.LastPapers;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Letter", none.PaperBox.SelectedItem!.ToString());
        none.Close();
    }

    private sealed class OnlyAnOfficePrinter : IPrintSystem
    {
        public string Name => "a stand-in for tests";
        public string FileKind => "jpeg";
        public IReadOnlyList<string> Queues() => ["Office_Laser"];
        public IReadOnlyList<PaperSize> Papers(string queue) => [new("1", "Letter", 612, 792, false)];
        public PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions) => new(true, "");
    }
}

public class DriverSettingsTests
{
    /// <summary>A settings block shaped like the real thing: the printer's name, the two lengths, and a driver's own part after.</summary>
    private static byte[] Block(string printer, int driverPart = 300)
    {
        var bytes = new byte[220 + driverPart];
        System.Text.Encoding.Unicode.GetBytes(printer.Length > 31 ? printer[..31] : printer).CopyTo(bytes, 0);
        BitConverter.GetBytes((ushort)220).CopyTo(bytes, 68);
        BitConverter.GetBytes((ushort)driverPart).CopyTo(bytes, 70);
        bytes[^1] = 7;                                                    // something in the driver's own part
        return bytes;
    }

    [Fact]
    public void SavedDriverSettingsAreUsedOnlyForThePrinterTheyWereMadeFor()
    {
        using var s = new Scratch();
        var settings = new EventPrint.Printing.Windows.DriverSettings(s.Folder("driver"));
        Assert.Null(settings.Load("Some Printer Nobody Has"));

        settings.Save("Some Printer Nobody Has", Block("Some Printer Nobody Has"));
        var back = settings.Load("Some Printer Nobody Has");
        Assert.Equal(7, back!.Value.Bytes[^1]);
        Assert.Equal("its saved driver settings", back.Value.From);

        settings.Save("Another Printer", Block("Some Printer Nobody Has"));  // a block made for a different printer
        Assert.Null(settings.Load("Another Printer"));
        settings.Save("Cut Short", Block("Cut Short")[..230]);               // not all there
        Assert.Null(settings.Load("Cut Short"));
    }
}

public class SettingsPageTests
{
    /// <summary>A printing part with its own section for the Settings page, as the Mac and Windows ones have.</summary>
    private sealed class WithSetup : IPrintSystem, IPrinterSetup
    {
        public int Opened;
        public string Name => "a stand-in for tests";
        public string FileKind => "pdf";
        public IReadOnlyList<string> Queues() => ["FUJIFILM_DX400"];
        public IReadOnlyList<PaperSize> Papers(string queue) => PaperSize.BuiltIn;
        public PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions) => new(true, "");
        public bool UsesExtraOptions => true;
        public string Describe(string queue) => Opened == 0 ? $"{queue} is not set up for borderless yet." : $"{queue} prints borderless.";
        public IReadOnlyList<SetupAction> Actions(string queue) =>
            [new("Driver settings…", "Opens the driver's own window.", () => { Opened++; return "Saved the driver settings."; })];
    }

    [AvaloniaFact]
    public void TheSettingsPageShowsWhateverThePrintingPartOffers_AndSavesAsItGoes()
    {
        using var s = new Scratch();
        var data = new AppData(s.Folder("data"));
        var settings = data.LoadSettings();
        var printers = new WithSetup();
        var window = new SettingsWindow(data, settings, printers, "FUJIFILM_DX400");
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("FUJIFILM_DX400 is not set up for borderless yet.", window.SetupText.Text);
        var key = Assert.IsType<Avalonia.Controls.Button>(Assert.Single(window.SetupActions.Children));
        Assert.Equal("Driver settings…", key.Content);
        key.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Assert.Equal(1, printers.Opened);
        Assert.Equal("Saved the driver settings.", window.ResultText.Text);
        Assert.Equal("FUJIFILM_DX400 prints borderless.", window.SetupText.Text);      // the paragraph is asked for again

        window.ExtraBox.Text = "MediaType=Glossy\n\n  Quality=High ";
        window.PracticeBox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Save(Path.Combine(Path.GetTempPath(), "eventprint-shots", "6-settings.png"));
        window.CloseButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));

        var back = data.LoadSettings();
        Assert.True(back.Practice);
        Assert.Equal(["MediaType=Glossy", "Quality=High"], back.ExtraOptions);

        // a printing part with no setup of its own, and no printer chosen
        var plain = new SettingsWindow(data, settings, new FakePrinters(), null);
        plain.Show();
        Assert.Empty(plain.SetupActions.Children);
        Assert.False(plain.ExtraSection.IsVisible);
        plain.Close();
    }
}
