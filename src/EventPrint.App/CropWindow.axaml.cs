using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using EventPrint.Core;

namespace EventPrint.App;

/// <summary>
/// Choosing which part of one photo prints, the way a photo editor does it: the whole photo is shown with a box
/// over the part that prints. Drag inside the box to move it; drag a corner spot to resize it (the opposite corner
/// stays put); the mouse wheel resizes it about its middle. The box always keeps the shape of the print, so a 4x6
/// is always 2:3, and it cannot leave the photo.
///
/// The logo is drawn inside the box where it will be on the print. It belongs to the print, not the photo, so it
/// rides with the box and keeps its place in it.
///
/// Nothing here redraws the photo: the box, grid, spots and dimming are shapes laid over one picture, so they
/// follow the mouse without lag.
/// </summary>
public partial class CropWindow : Window
{
    private enum Hold { None, Move, TopLeft, TopRight, BottomLeft, BottomRight }

    private readonly string _photo;
    private readonly PaperSize _paper;
    private readonly Settings _s;
    private double _mostW = 1, _mostH = 1;        // the biggest the box can be, as fractions of the photo's width and height
    private BrandingPlace? _logo;                  // where the logo sits on the print, when there is one to show
    private bool _ready;
    private Hold _hold;
    private (double X, double Y) _from;            // where the press was, as fractions of the photo
    private PhotoCrop _fromCrop = new();           // the crop when it was pressed
    private (double X, double Y) _anchor;          // resizing: the corner that stays put

    /// <summary>The crop as it stands. The caller keeps it when the window closes.</summary>
    public PhotoCrop Crop { get; private set; }

    /// <summary>Done when the photo is on screen and the box is drawn; the tests wait for it.</summary>
    internal Task Opened { get; }

    public CropWindow() : this("", PaperSize.BuiltIn[0], new Settings(), null) { }

    public CropWindow(string photoPath, PaperSize paper, Settings settings, PhotoCrop? crop)
    {
        InitializeComponent();
        (_photo, _paper, _s) = (photoPath, paper, settings);
        Crop = crop ?? new PhotoCrop();
        Opened = OpenAsync();
    }

    private async Task OpenAsync()
    {
        try
        {
            Branding? brand = _s.Frame is { Length: > 0 } file && File.Exists(file)
                ? new Branding(file, _s.BrandX, _s.BrandY, _s.BrandSize) : null;
            var crop = Crop;
            // The photo, upright, small enough to show; and from the code that makes the print, the shape the box
            // must be and where the logo sits. Asking the same code keeps this window honest about what will print.
            var (picture, used, place) = await Task.Run(() =>
            {
                var shown = PageComposer.ThumbJpeg(_photo, 1600);
                var print = PageComposer.Preview(_photo, brand, _paper, 300, crop);
                return (shown, print.Crop, print.Brand);
            });
            var bitmap = new Bitmap(new MemoryStream(picture));
            Photo.Source = bitmap;
            (Sheet.Width, Sheet.Height) = (bitmap.PixelSize.Width, bitmap.PixelSize.Height);
            (_mostW, _mostH) = (used.WidthOfPhoto * used.Zoom, used.HeightOfPhoto * used.Zoom);
            Crop = used.Crop;
            if (brand is not null && place is { Movable: true })
            {
                try { Logo.Source = new Bitmap(brand.File); _logo = place; }
                catch (Exception) { /* a logo that cannot be shown here still prints; the box is what matters */ }
            }
            _ready = true;
            Draw();
        }
        catch (Exception e)
        {
            HowTo.Text = $"This photo cannot be shown: {e.Message}";
        }
    }

    // ---- the box ----

    /// <summary>The box, as fractions of the photo: left, top, width, height.</summary>
    private (double L, double T, double W, double H) BoxOf(PhotoCrop c)
    {
        var (w, h) = (_mostW / c.Zoom, _mostH / c.Zoom);
        return (c.X - w / 2, c.Y - h / 2, w, h);
    }

    /// <summary>Keeps a crop legal: no bigger than fits, no smaller than the most zoom allows, and inside the photo.</summary>
    private PhotoCrop Kept(PhotoCrop c)
    {
        var zoom = Math.Clamp(c.Zoom, 1, PhotoCrop.MostZoom);
        var (w, h) = (_mostW / zoom, _mostH / zoom);
        return new PhotoCrop(Math.Clamp(c.X, w / 2, 1 - w / 2), Math.Clamp(c.Y, h / 2, 1 - h / 2), zoom);
    }

    private void SetCrop(PhotoCrop crop)
    {
        Crop = Kept(crop);
        Draw();
    }

    /// <summary>Lays the box, its grid, its spots, the dimming and the logo over the photo. All in the photo's own pixels.</summary>
    private void Draw()
    {
        if (!_ready) return;
        var (W, H) = (Sheet.Width, Sheet.Height);
        var b = BoxOf(Crop);
        // whole pixels, so the four dimmed pieces meet without a seam showing between them
        var (l, t) = (Math.Round(b.L * W), Math.Round(b.T * H));
        var (w, h) = (Math.Round((b.L + b.W) * W) - l, Math.Round((b.T + b.H) * H) - t);
        var line = Math.Max(2, Math.Max(W, H) / 500);              // about three pixels on a 1600 photo
        var spot = Math.Max(W, H) * 0.026;

        static void Put(Control c, double x, double y, double width, double height)
        {
            Canvas.SetLeft(c, x);
            Canvas.SetTop(c, y);
            (c.Width, c.Height) = (Math.Max(0, width), Math.Max(0, height));
        }

        Put(DimTop, 0, 0, W, t);
        Put(DimBottom, 0, t + h, W, H - t - h);
        Put(DimLeft, 0, t, l, h);
        Put(DimRight, l + w, t, W - l - w, h);

        Put(Box, l, t, w, h);
        Box.BorderThickness = new Thickness(line);
        Put(ThirdV1, l + w / 3 - line / 4, t, line / 2, h);
        Put(ThirdV2, l + 2 * w / 3 - line / 4, t, line / 2, h);
        Put(ThirdH1, l, t + h / 3 - line / 4, w, line / 2);
        Put(ThirdH2, l, t + 2 * h / 3 - line / 4, w, line / 2);

        foreach (var (control, x, y) in new[] { (SpotTopLeft, l, t), (SpotTopRight, l + w, t), (SpotBottomLeft, l, t + h), (SpotBottomRight, l + w, t + h) })
        {
            Put(control, x - spot / 2, y - spot / 2, spot, spot);
            control.StrokeThickness = line / 2;
        }

        Logo.IsVisible = _logo is not null;
        if (_logo is { } logo) Put(Logo, l + logo.Left * w, t + logo.Top * h, logo.Width * w, logo.Height * h);
        ResetButton.IsEnabled = !Crop.IsDefault;
    }

    // ---- the mouse ----

    /// <summary>Where the pointer is on the photo, as fractions across and down.</summary>
    private (double X, double Y)? OnPhoto(PointerEventArgs e)
    {
        if (!_ready || Touch.Bounds.Width < 1 || Touch.Bounds.Height < 1) return null;
        var at = e.GetPosition(Touch);
        return (at.X / Touch.Bounds.Width, at.Y / Touch.Bounds.Height);
    }

    /// <summary>What a press here would take hold of: a corner spot if it is near one, the box if it is inside it.</summary>
    private Hold Under((double X, double Y) at)
    {
        var (W, H) = (Sheet.Width, Sheet.Height);
        var b = BoxOf(Crop);
        var reach = Math.Max(W, H) * 0.035;                        // a bit more than the spot itself, so it is easy to catch
        bool Near(double cx, double cy) => Math.Abs((at.X - cx) * W) <= reach && Math.Abs((at.Y - cy) * H) <= reach;
        if (Near(b.L, b.T)) return Hold.TopLeft;
        if (Near(b.L + b.W, b.T)) return Hold.TopRight;
        if (Near(b.L, b.T + b.H)) return Hold.BottomLeft;
        if (Near(b.L + b.W, b.T + b.H)) return Hold.BottomRight;
        return at.X >= b.L && at.X <= b.L + b.W && at.Y >= b.T && at.Y <= b.T + b.H ? Hold.Move : Hold.None;
    }

    private void Touch_Pressed(object? sender, PointerPressedEventArgs e)
    {
        if (OnPhoto(e) is not { } at) return;
        _hold = Under(at);
        if (_hold == Hold.None) return;
        (_from, _fromCrop) = (at, Crop);
        var b = BoxOf(Crop);
        // resizing keeps the opposite corner where it is
        _anchor = _hold switch
        {
            Hold.TopLeft => (b.L + b.W, b.T + b.H),
            Hold.TopRight => (b.L, b.T + b.H),
            Hold.BottomLeft => (b.L + b.W, b.T),
            _ => (b.L, b.T),
        };
        e.Pointer.Capture(Touch);
        e.Handled = true;
    }

    private void Touch_Moved(object? sender, PointerEventArgs e)
    {
        if (OnPhoto(e) is not { } at) return;
        if (_hold == Hold.None)
        {
            // the pointer shows what a press would do
            Touch.Cursor = Under(at) switch
            {
                Hold.TopLeft or Hold.BottomRight => TopLeftCursor,
                Hold.TopRight or Hold.BottomLeft => TopRightCursor,
                Hold.Move => MoveCursor,
                _ => null,
            };
            return;
        }
        if (_hold == Hold.Move)
        {
            SetCrop(_fromCrop with { X = _fromCrop.X + at.X - _from.X, Y = _fromCrop.Y + at.Y - _from.Y });
            return;
        }

        // A corner: the box runs from the corner that stays put toward the pointer, as far as the farther of the two
        // directions asks, keeping its shape, and no further than the edge of the photo.
        var right = _hold is Hold.TopRight or Hold.BottomRight;
        var down = _hold is Hold.BottomLeft or Hold.BottomRight;
        var shape = _mostW / _mostH;                                  // width for a given height, in these fractions
        var across = Math.Max(0, right ? at.X - _anchor.X : _anchor.X - at.X);
        var along = Math.Max(0, down ? at.Y - _anchor.Y : _anchor.Y - at.Y);
        var w = Math.Max(across, along * shape);
        var roomAcross = right ? 1 - _anchor.X : _anchor.X;
        var roomAlong = down ? 1 - _anchor.Y : _anchor.Y;
        w = Math.Min(w, Math.Min(_mostW, Math.Min(roomAcross, roomAlong * shape)));
        w = Math.Max(w, _mostW / PhotoCrop.MostZoom);
        var h = w / shape;
        Crop = new PhotoCrop(_anchor.X + (right ? w : -w) / 2, _anchor.Y + (down ? h : -h) / 2, _mostW / w);
        Draw();
    }

    private void Touch_Released(object? sender, PointerReleasedEventArgs e)
    {
        _hold = Hold.None;
        e.Pointer.Capture(null);
        Crop = Kept(Crop);
        Draw();
    }

    private void Touch_Lost(object? sender, PointerCaptureLostEventArgs e) => _hold = Hold.None;

    private void Touch_Wheel(object? sender, PointerWheelEventArgs e)
    {
        if (!_ready) return;
        SetCrop(Crop with { Zoom = Crop.Zoom * (e.Delta.Y > 0 ? 1.08 : 1 / 1.08) });
        e.Handled = true;
    }

    private void Reset_Click(object? sender, RoutedEventArgs e) => SetCrop(new PhotoCrop());
    private void Done_Click(object? sender, RoutedEventArgs e) => Close();

    private static readonly Cursor MoveCursor = new(StandardCursorType.SizeAll);
    private static readonly Cursor TopLeftCursor = new(StandardCursorType.TopLeftCorner);
    private static readonly Cursor TopRightCursor = new(StandardCursorType.TopRightCorner);
}
