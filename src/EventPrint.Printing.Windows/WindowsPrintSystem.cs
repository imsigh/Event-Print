using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Runtime.Versioning;
using EventPrint.Core;
using PaperSize = EventPrint.Core.PaperSize;

[assembly: SupportedOSPlatform("windows")]

namespace EventPrint.Printing.Windows;

/// <summary>
/// Printing on Windows, through the printer's own Windows driver.
///
/// The page goes out with the settings saved for that printer in Windows (Printers &amp; scanners → the printer →
/// Printing preferences), with only the paper size and the number of copies changed. On the DX400 that matters:
/// borderless can only be switched on in Printing preferences, so set it there once. The paper size is one of the
/// driver's own named sizes, asked for by its number, which is what lets the driver cut and go borderless properly.
///
/// The paper list is everything the driver offers, in both directions: on the DX400 "6 x 4 in" and "4 x 6 in" are
/// different sizes. The first number is the width across the roll, so pick the one that starts with the roll loaded.
/// </summary>
public sealed class WindowsPrintSystem(string settingsFolder) : IPrintSystem, IPrinterSetup
{
    // ---- this system's part of the Settings page ----

    public bool UsesExtraOptions => false;

    public string Describe(string queue) => Driver.Load(queue) is { } saved
        ? $"Prints to {queue} go out with {saved.From}. Borderless and the paper type are part of those settings. To change them, press Driver settings, change them in the window that opens, and press OK."
        : $"No driver settings are saved for {queue} yet, so prints use Windows' own printing preferences, which usually means a white border. Press Driver settings, switch borderless on, choose the paper type that is loaded, and press OK. That is saved and used for every print.";

    public IReadOnlyList<SetupAction> Actions(string queue) =>
    [
        new("Driver settings…", "Opens the printer driver's own window. This is the only place borderless can be switched on.",
            () => { Driver.Capture(queue, out var message); return message; }),
    ];

    // ---- printing ----

    /// <summary>The saved driver settings prints go out with: where borderless comes from. See <see cref="DriverSettings"/>.</summary>
    public DriverSettings Driver { get; } = new(settingsFolder);

    public string Name => "Windows (the printer's driver)";
    public string FileKind => "jpeg";

    public IReadOnlyList<string> Queues()
    {
        try { return PrinterSettings.InstalledPrinters.Cast<string>().ToList(); }
        catch (Exception) { return []; }
    }

    public IReadOnlyList<PaperSize> Papers(string queue)
    {
        try
        {
            var settings = new PrinterSettings { PrinterName = queue };
            if (!settings.IsValid) return [];
            var papers = new List<PaperSize>();
            foreach (System.Drawing.Printing.PaperSize p in settings.PaperSizes)
            {
                // 256 is "User-Defined": a size made up on the spot, which drivers will not cut or go borderless on.
                if (p.Width <= 0 || p.Height <= 0 || p.RawKind == 256) continue;
                // Width and Height are in hundredths of an inch; points are 72 to the inch.
                papers.Add(new PaperSize(p.RawKind.ToString(), p.PaperName, p.Width * 0.72, p.Height * 0.72, Borderless: false));
            }
            return papers;
        }
        catch (Exception) { return []; }
    }

    public PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions)
    {
        try
        {
            copies = Math.Max(1, copies);
            using var image = Image.FromFile(file);
            using var document = new PrintDocument();
            document.PrinterSettings.PrinterName = queue;
            if (!document.PrinterSettings.IsValid) return new(false, $"Windows has no printer called {queue}.");

            // Start from the saved driver settings (borderless is in there), then change only the paper and the copies.
            var saved = Driver.Load(queue);
            if (saved is { } block) Apply(document, block.Bytes);
            var with = saved is { } s ? s.From : "Windows' own printing preferences (no saved driver settings, so borderless is whatever is set there)";

            var size = document.PrinterSettings.PaperSizes.Cast<System.Drawing.Printing.PaperSize>()
                .FirstOrDefault(p => p.RawKind.ToString() == paper.Name);
            if (size is null) return new(false, $"{queue} no longer offers the paper size {paper.Label}.");

            document.DocumentName = Path.GetFileNameWithoutExtension(file);
            document.PrintController = new StandardPrintController();      // no "Printing…" pop-up
            document.OriginAtMargins = false;
            document.DefaultPageSettings.PaperSize = size;
            document.DefaultPageSettings.Landscape = false;                // the page was made the way round the driver holds it
            document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

            // Let the driver make the copies when it can; otherwise send the page that many times in one job.
            var driverCopies = document.PrinterSettings.MaximumCopies >= copies;
            if (driverCopies) document.PrinterSettings.Copies = (short)copies;
            var pagesLeft = driverCopies ? 1 : copies;

            document.PrintPage += (_, e) =>
            {
                var g = e.Graphics!;
                g.PageUnit = GraphicsUnit.Display;                         // hundredths of an inch, like PageBounds
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                // Drawing starts at the corner of the area the printer can reach; shift back to the corner of the sheet
                // so the picture covers the whole sheet.
                g.DrawImage(image, -e.PageSettings.HardMarginX, -e.PageSettings.HardMarginY, e.PageBounds.Width, e.PageBounds.Height);
                e.HasMorePages = --pagesLeft > 0;
            };
            document.Print();
            return new(true, $"Used {with}.");
        }
        catch (Exception e)
        {
            return new(false, e.Message);
        }
    }

    /// <summary>Hands a saved settings block to the document, the way Windows wants it: in memory it can lock.</summary>
    private static void Apply(PrintDocument document, byte[] block)
    {
        const uint moveableAndZeroed = 0x0042;
        var handle = GlobalAlloc(moveableAndZeroed, (UIntPtr)block.Length);
        if (handle == IntPtr.Zero) return;
        try
        {
            var pointer = GlobalLock(handle);
            if (pointer == IntPtr.Zero) return;
            System.Runtime.InteropServices.Marshal.Copy(block, 0, pointer, block.Length);
            GlobalUnlock(handle);
            document.PrinterSettings.SetHdevmode(handle);
            document.DefaultPageSettings.SetHdevmode(handle);
        }
        finally
        {
            GlobalFree(handle);
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr handle);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr handle);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr handle);
}
