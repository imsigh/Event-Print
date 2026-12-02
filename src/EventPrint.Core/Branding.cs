namespace EventPrint.Core;

/// <summary>
/// The picture laid over every photo, and where it goes.
///
/// There are two kinds, told apart by shape:
///   * a FRAME is the shape of the print (a band along the bottom, a border all round, with a see-through part
///     for the photo). It covers the whole sheet, decides which way round the print is, and the photo is fitted
///     into its see-through part.
///   * a LOGO is any other shape. It sits on top of the photo, which fills the sheet as usual, and it can be
///     moved and made bigger or smaller.
///
/// <see cref="X"/> and <see cref="Y"/> are where the middle of the logo goes, as a fraction of the way across and
/// down the print (0.5, 0.5 is the centre). <see cref="Size"/> is how wide it is, as a fraction of the print's
/// long side, so it prints the same size whichever way round the photo is. All three empty means "where it goes by
/// itself": a frame fills the sheet; a logo sits in the bottom right corner at 30%. Setting any of them turns a
/// frame into a logo: it is then placed like one.
/// </summary>
public sealed record Branding(string File, double? X = null, double? Y = null, double? Size = null)
{
    public const double DefaultSize = 0.30;
    public const double SmallestSize = 0.05;
    public const double BiggestSize = 1.5;

    /// <summary>The gap a logo is given from the edges when it is put in the corner, as a fraction of the long side.</summary>
    public const double Margin = 0.035;

    public bool Placed => X is not null || Y is not null || Size is not null;

    /// <summary>A file name on its own is branding with nothing adjusted.</summary>
    public static implicit operator Branding?(string? file) => file is { Length: > 0 } ? new Branding(file) : null;
}

/// <summary>
/// Where the branding ended up on a print, as fractions of the print's width and height: for showing a person
/// what they can take hold of. <see cref="Movable"/> is false for a frame filling the sheet.
/// </summary>
public readonly record struct BrandingPlace(double Left, double Top, double Width, double Height, double Size, bool Movable)
{
    public double CentreX => Left + Width / 2;
    public double CentreY => Top + Height / 2;
    public bool Contains(double x, double y) => x >= Left && x <= Left + Width && y >= Top && y <= Top + Height;
}
