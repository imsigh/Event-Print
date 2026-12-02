namespace EventPrint.Core;

/// <summary>
/// Which part of a photo goes on the print. The print's shape never changes (a 4x6 is always 2:3); this says
/// where in the photo that shape sits and how far it is zoomed in. <see cref="X"/> and <see cref="Y"/> are the
/// middle of the part that prints, as fractions of the way across and down the photo; <see cref="Zoom"/> is 1 for
/// as much of the photo as fits, 2 for half that width, and so on. The default is the middle, not zoomed.
///
/// It has nothing to do with the logo: the logo is placed on the print, so it stays where it was put however the
/// photo underneath is cropped.
/// </summary>
public sealed record PhotoCrop(double X = 0.5, double Y = 0.5, double Zoom = 1)
{
    public const double MostZoom = 6;
    public bool IsDefault => Math.Abs(X - 0.5) < 0.0005 && Math.Abs(Y - 0.5) < 0.0005 && Zoom <= 1.0005;
}

/// <summary>
/// The crop a preview actually used, after keeping it inside the photo: where its middle is, the zoom, and how
/// much of the photo's width and height it covers (as fractions). A screen needs the last two to turn a drag
/// across the preview into a move across the photo.
/// </summary>
public readonly record struct CropPlace(double X, double Y, double Zoom, double WidthOfPhoto, double HeightOfPhoto)
{
    public PhotoCrop Crop => new(X, Y, Zoom);
}
