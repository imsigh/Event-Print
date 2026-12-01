namespace EventPrint.Core;

public sealed record PrintResult(bool Ok, string Message);

/// <summary>
/// THE ONE PART THAT DIFFERS BETWEEN MAC AND WINDOWS: the printers this computer has, the paper each offers, and
/// the way to send one a finished page. Everything else in the app (the folder watch, cropping, branding, the
/// window) is the same code on both.
///
/// There is one of these per operating system, each in its own project:
///   src/EventPrint.Printing.Mac      CupsPrintSystem     (macOS's own printing commands)
///   src/EventPrint.Printing.Windows  WindowsPrintSystem  (the Windows printer driver)
/// and src/EventPrint.App/Platform.cs picks the one for the computer it is running on. To change how printing
/// works on one system, change or replace that one class; nothing else needs to know.
///
/// What every implementation must do:
///   * Talk only to the operating system's print queue. That is what makes USB work with no network.
///   * Never throw: give back an empty list, or a PrintResult with Ok false and a message a person can act on.
///   * Be safe to call off the main thread, and return within about 20 seconds even if a printer is not answering.
/// </summary>
public interface IPrintSystem
{
    /// <summary>A few words for the diagnostics report, e.g. "macOS (lp)".</summary>
    string Name { get; }

    /// <summary>The kind of file <see cref="Send"/> wants: "pdf" or "jpeg". The app makes the page as that.</summary>
    string FileKind { get; }

    /// <summary>The names of the printers set up on this computer. Must not ask any driver anything.</summary>
    IReadOnlyList<string> Queues();

    /// <summary>
    /// The paper sizes this printer's driver offers. <see cref="PaperSize.Name"/> must be whatever <see cref="Send"/>
    /// needs to ask for that size again; the width and height must be the sheet as the driver lays it out, because
    /// the page is made at exactly that size and the photo is turned to fit it.
    /// </summary>
    IReadOnlyList<PaperSize> Papers(string queue);

    /// <summary>
    /// Prints <paramref name="file"/> (already exactly the size of <paramref name="paper"/>, edge to edge)
    /// <paramref name="copies"/> times, at 100%, with no scaling, margins or rotation added. Ok means the queue
    /// accepted it, not that paper has come out.
    /// </summary>
    PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions);
}
