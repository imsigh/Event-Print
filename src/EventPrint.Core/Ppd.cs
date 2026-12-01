using System.Globalization;
using System.Text.RegularExpressions;

namespace EventPrint.Core;

/// <summary>
/// Reads the paper sizes out of a printer's PPD file: the description macOS keeps for every printer in
/// /etc/cups/ppd. Three kinds of line matter:
///   *PageSize 4x6.NMgn/4 x 6 in (Borderless): "..."      the driver's name and the label a person reads
///   *PaperDimension 4x6.NMgn/...: "288 432"               the sheet, in points
///   *ImageableArea 4x6.NMgn/...: "0 0 288 432"            the part ink can reach; the whole sheet = borderless
/// </summary>
public static partial class Ppd
{
    [GeneratedRegex(@"^\*(PageSize|PaperDimension|ImageableArea)\s+([^/:]+)(?:/([^:]*))?:\s*""([^""]*)""", RegexOptions.Multiline)]
    private static partial Regex Line();

    public static IReadOnlyList<PaperSize> Papers(string ppdText)
    {
        var order = new List<string>();
        var labels = new Dictionary<string, string>();
        var sheets = new Dictionary<string, (double W, double H)>();
        var areas = new Dictionary<string, double[]>();

        foreach (Match m in Line().Matches(ppdText))
        {
            var name = m.Groups[2].Value.Trim();
            var label = m.Groups[3].Value.Trim();
            var numbers = Numbers(m.Groups[4].Value);
            switch (m.Groups[1].Value)
            {
                case "PageSize":
                    if (!labels.ContainsKey(name)) order.Add(name);
                    labels[name] = label.Length > 0 ? label : name;
                    break;
                case "PaperDimension" when numbers.Length >= 2:
                    sheets[name] = (numbers[0], numbers[1]);
                    break;
                case "ImageableArea" when numbers.Length >= 4:
                    areas[name] = numbers;
                    break;
            }
        }

        var papers = new List<PaperSize>();
        foreach (var name in order)
        {
            if (!sheets.TryGetValue(name, out var sheet) || sheet.W <= 0 || sheet.H <= 0) continue;
            // Borderless when ink reaches every edge (within a point), or when the driver says so in the name.
            var borderless = areas.TryGetValue(name, out var a)
                ? a[0] <= 1 && a[1] <= 1 && a[2] >= sheet.W - 1 && a[3] >= sheet.H - 1
                : false;
            borderless |= labels[name].Contains("borderless", StringComparison.OrdinalIgnoreCase);
            papers.Add(new PaperSize(name, labels[name], sheet.W, sheet.H, borderless));
        }
        return papers;
    }

    private static double[] Numbers(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN)
            .Where(v => !double.IsNaN(v)).ToArray();
}
