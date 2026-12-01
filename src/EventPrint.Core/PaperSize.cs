using System.Globalization;

namespace EventPrint.Core;

/// <summary>
/// One paper size the printer's driver offers. <see cref="Name"/> is what the driver calls it and is what is
/// sent with the print; <see cref="Label"/> is what a person reads. Sizes are in points (1/72 inch), as the
/// driver gives them.
/// </summary>
public sealed record PaperSize(string Name, string Label, double WidthPt, double HeightPt, bool Borderless)
{
    public double ShortIn => Math.Min(WidthPt, HeightPt) / 72.0;
    public double LongIn => Math.Max(WidthPt, HeightPt) / 72.0;

    /// <summary>Pixels of the page as the driver lays it out (width x height), at the given dots per inch.</summary>
    public (int W, int H) Pixels(int dpi) =>
        ((int)Math.Round(WidthPt / 72.0 * dpi), (int)Math.Round(HeightPt / 72.0 * dpi));

    /// <summary>What the paper list shows: the driver's label, saying "borderless" if the label does not.</summary>
    public override string ToString() =>
        Borderless && !Label.Contains("borderless", StringComparison.OrdinalIgnoreCase) ? $"{Label} · borderless" : Label;

    /// <summary>Sizes offered when no printer can be asked (practice on a PC with no printer set up).</summary>
    public static IReadOnlyList<PaperSize> BuiltIn { get; } =
    [
        new("4x6", "4 x 6 in", 288, 432, true),
        new("5x7", "5 x 7 in", 360, 504, true),
        new("6x8", "6 x 8 in", 432, 576, true),
        new("8x10", "8 x 10 in", 576, 720, true),
    ];

    internal static string Inches(double pt) => (pt / 72.0).ToString("0.##", CultureInfo.InvariantCulture);
}
