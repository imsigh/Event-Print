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
        var windows = new WindowsPrintSystem();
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
        Assert.Equal("Practice print", none.PrintButton.Content);
        Assert.False(none.PracticeBox.IsEnabled);

        // picking one by hand asks it for its paper and makes real printing possible
        none.PrinterBox.SelectedItem = "Office_Laser";
        await none.LastPapers;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Print", none.PrintButton.Content);
        Assert.True(none.PracticeBox.IsEnabled);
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
