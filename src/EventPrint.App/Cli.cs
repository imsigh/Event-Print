using System.Text;
using EventPrint.Core;

namespace EventPrint.App;

/// <summary>
/// The printing part on its own, with no window, for finding out what a computer's printing can do:
///
///   EventPrint --check                      the printers this computer has
///   EventPrint --check "PRINTER NAME"       plus every paper size that printer offers
///   EventPrint --driver "PRINTER NAME"      (Windows) opens the driver's own settings to set borderless once; saved for every print
///   EventPrint --print PHOTO --printer "PRINTER NAME" --paper "PAPER" [--copies N] [--frame FRAME.png]
///                                           makes the page and SENDS IT TO THE PRINTER (paper will come out)
///   EventPrint --print PHOTO --paper 4x6 --practice
///                                           makes the page and saves it, sending nothing
///
/// PAPER is a size's name or label as --check lists it. What was done is printed, and also saved as check.txt
/// in the data folder (a windowed program on Windows has nowhere to print to).
/// </summary>
public static class Cli
{
    /// <summary>Null when the arguments ask for none of this and the window should open; otherwise the exit code.</summary>
    public static int? Run(string[] args, AppData data, IPrintSystem? printers)
    {
        if (!args.Contains("--check") && !args.Contains("--print") && !args.Contains("--driver")) return null;
        var report = new StringBuilder();
        void Line(string text = "") { report.AppendLine(text); Console.WriteLine(text); }
        string? After(string flag)
        {
            var at = Array.IndexOf(args, flag);
            return at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("--") ? args[at + 1] : null;
        }

        var code = 0;
        try
        {
            Line($"Event Print on {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
            Line($"Printing part: {printers?.Name ?? "none for this system (practice only)"}");
            Line($"Data folder: {data.Root}");
            code = args.Contains("--driver") ? Driver() : args.Contains("--print") ? Print() : Check();
        }
        catch (Exception e)
        {
            Line($"FAILED: {e}");
            code = 1;
        }
        try { File.WriteAllText(Path.Combine(data.Root, "check.txt"), report.ToString()); } catch (Exception) { }
        return code;

        // Windows only: opens the driver's own settings window for the printer, to set borderless and paper type once.
        int Driver()
        {
            if (!OperatingSystem.IsWindows() || printers is not EventPrint.Printing.Windows.WindowsPrintSystem windows)
            {
                Line("--driver is for Windows. On a Mac, borderless is part of the paper size's name.");
                return 2;
            }
            var queue = After("--driver") ?? throw new ArgumentException("--driver needs the printer's name.");
            var ok = windows.Driver.Capture(queue, out var message);
            Line(message);
            return ok ? 0 : 2;
        }

        int Check()
        {
            var queues = printers?.Queues() ?? [];
            Line();
            Line($"Printers ({queues.Count}):");
            foreach (var q in queues) Line($"  {q}");
            if (After("--check") is not { } queue)
            {
                Line();
                Line("For a printer's paper sizes: --check \"PRINTER NAME\"");
                return 0;
            }
            var papers = printers?.Papers(queue) ?? [];
            Line();
            Line($"Paper sizes {queue} offers ({papers.Count}):");
            Line("  name | label | inches (as the driver holds the sheet) | borderless");
            foreach (var p in papers)
                Line($"  {p.Name} | {p.Label} | {p.WidthPt / 72:0.##} x {p.HeightPt / 72:0.##} | {(p.Borderless ? "yes" : "not known / no")}");
            if (papers.Count == 0) Line("  (none: the printer did not list any, or there is no printer by that name)");
            return papers.Count > 0 ? 0 : 2;
        }

        int Print()
        {
            var photo = After("--print") ?? throw new ArgumentException("--print needs a photo.");
            var queue = After("--printer");
            var practice = args.Contains("--practice") || printers is null || queue is null;
            var copies = int.TryParse(After("--copies"), out var n) ? Math.Clamp(n, 1, 20) : 1;
            var wanted = After("--paper") ?? "4x6";
            var papers = queue is not null && printers is not null ? printers.Papers(queue) : [];
            if (papers.Count == 0) papers = PaperSize.BuiltIn;
            var paper = papers.FirstOrDefault(p => p.Name == wanted)
                ?? papers.FirstOrDefault(p => string.Equals(p.Label, wanted, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"No paper size called \"{wanted}\". Run --check \"{queue}\" to see the list.");

            var settings = data.LoadSettings();
            var kind = settings.SendAs is { Length: > 0 } asked ? asked : printers?.FileKind ?? "pdf";
            var file = PrintFile.Make(photo, After("--frame"), paper, settings.Dpi, kind, practice ? data.PracticeFolder : data.Outbox);
            Line();
            Line($"Made {file}");
            Line($"  for {paper.Label} ({paper.Name}), {paper.WidthPt / 72:0.##} x {paper.HeightPt / 72:0.##} in, at {settings.Dpi} dpi");
            if (practice) { Line("Practice: nothing was sent to a printer."); return 0; }

            var result = printers!.Send(queue!, paper, file, copies, settings.ExtraOptions);
            Line(result.Ok ? $"SENT {copies} to {queue}: {result.Message}" : $"NOT SENT to {queue}: {result.Message}");
            return result.Ok ? 0 : 3;
        }
    }
}
