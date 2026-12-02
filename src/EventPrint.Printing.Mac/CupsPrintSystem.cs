using System.Diagnostics;
using EventPrint.Core;

namespace EventPrint.Printing.Mac;

/// <summary>
/// Printing on a Mac, through the printing system macOS comes with (CUPS) and its own commands:
/// <c>lpstat</c> lists the printers, the PPD file says what paper a printer offers, and <c>lp</c> sends a file.
/// Nothing here talks to the printer directly; the Fujifilm driver installed on the Mac does that, over USB.
///
/// NOT YET RUN ON A MAC (2026-12-01). Written from how macOS printing works in general, without the DX400's Mac
/// driver to hand. docs/PORTING-MAC.md lists what to check and what is most likely to need changing.
/// </summary>
public sealed class CupsPrintSystem : IPrintSystem, IPrinterSetup
{
    // ---- this system's part of the Settings page. A STARTING POINT, never run on a Mac: docs/PORTING-MAC.md says
    //      how to build it out once the DX400's Mac driver can be looked at. ----

    public bool UsesExtraOptions => true;

    public string Describe(string queue) =>
        $"On a Mac, borderless is chosen with the paper: pick a paper size marked borderless. Anything else {queue}'s driver offers (paper type, quality) can be set for every print by typing it into Extra printer options below, one per line, as Name=Value. Press Show this printer's options to see the names and values it accepts.";

    public IReadOnlyList<SetupAction> Actions(string queue) =>
    [
        new("Show this printer's options", "Lists every choice the driver offers, with the one in use marked by a star.",
            () => { var (ok, text) = Run("lpoptions", ["-p", queue, "-l"]); return ok && text.Trim().Length > 0 ? text.Trim() : $"The Mac did not list any options for {queue}. {text}".Trim(); }),
    ];

    // ---- printing ----

    public string Name => "macOS (lpstat, lp, the PPD in /etc/cups/ppd)";
    public string FileKind => "pdf";

    public IReadOnlyList<string> Queues()
    {
        var (ok, text) = Run("lpstat", ["-e"]);
        var names = ok ? Lines(text) : [];
        if (names.Count > 0) return names;
        // Older systems have no "-e": "lpstat -a" starts every line with the printer's name.
        (ok, text) = Run("lpstat", ["-a"]);
        return ok ? Lines(text).Select(l => l.Split(' ')[0]).Distinct().ToList() : [];
    }

    public IReadOnlyList<PaperSize> Papers(string queue)
    {
        try
        {
            var path = $"/etc/cups/ppd/{queue}.ppd";
            return File.Exists(path) ? Ppd.Papers(File.ReadAllText(path)) : [];
        }
        catch (Exception) { return []; }
    }

    public PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions)
    {
        var args = new List<string> { "-d", queue, "-n", Math.Max(1, copies).ToString(), "-o", $"PageSize={paper.Name}" };
        foreach (var option in extraOptions.Where(o => !string.IsNullOrWhiteSpace(o))) { args.Add("-o"); args.Add(option.Trim()); }
        args.Add("-t"); args.Add(Path.GetFileNameWithoutExtension(file));
        args.Add(file);
        var (ok, text) = Run("lp", args);
        return new PrintResult(ok, text.Trim());
    }

    private static List<string> Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static (bool Ok, string Text) Run(string command, IReadOnlyList<string> args)
    {
        try
        {
            var start = new ProcessStartInfo(command)
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            };
            foreach (var a in args) start.ArgumentList.Add(a);
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(20_000))
            {
                try { process.Kill(); } catch (Exception) { }
                return (false, $"{command} did not answer in 20 seconds");
            }
            var ok = process.ExitCode == 0;
            return (ok, ok ? output.Result : (error.Result + output.Result).Trim());
        }
        catch (Exception e) { return (false, e.Message); }
    }
}
