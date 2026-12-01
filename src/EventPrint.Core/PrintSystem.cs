using System.Diagnostics;

namespace EventPrint.Core;

public sealed record PrintResult(bool Ok, string Message);

/// <summary>The printers this computer has, what paper each offers, and the way to send one a file.</summary>
public interface IPrintSystem
{
    IReadOnlyList<string> Queues();
    string? DefaultQueue();
    IReadOnlyList<PaperSize> Papers(string queue);
    PrintResult Send(string queue, PaperSize paper, string file, int copies, IReadOnlyList<string> extraOptions);
}

/// <summary>
/// Printing on a Mac, through the printing system macOS comes with (CUPS) and its own commands:
/// <c>lpstat</c> lists the printers, the PPD file says what paper a printer offers, and <c>lp</c> sends a file.
/// Nothing here talks to the printer directly; the Fujifilm driver installed on the Mac does that.
/// </summary>
public sealed class CupsPrintSystem : IPrintSystem
{
    public static bool Available => OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();

    public IReadOnlyList<string> Queues()
    {
        var (ok, text) = Run("lpstat", ["-e"]);
        var names = ok ? Lines(text) : [];
        if (names.Count > 0) return names;
        // Older systems have no "-e": "lpstat -a" starts every line with the printer's name.
        (ok, text) = Run("lpstat", ["-a"]);
        return ok ? Lines(text).Select(l => l.Split(' ')[0]).Distinct().ToList() : [];
    }

    public string? DefaultQueue()
    {
        var (ok, text) = Run("lpstat", ["-d"]);   // "system default destination: NAME"
        var at = text.LastIndexOf(": ", StringComparison.Ordinal);
        return ok && at >= 0 ? text[(at + 2)..].Trim() : null;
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
