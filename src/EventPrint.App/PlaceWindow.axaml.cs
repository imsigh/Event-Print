using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using EventPrint.Core;

namespace EventPrint.App;

public enum PlaceWhat
{
    /// <summary>Where the logo goes on every print, and how big it is.</summary>
    Logo,
    /// <summary>Which part of one photo prints.</summary>
    Crop,
}

/// <summary>
/// The window for the two things that are done by hand on the print itself, kept off the main window so that
/// stays simple:
///   * LOGO: press or drag anywhere on the print and the logo goes there; − and + change its size. This is for
///     every print, and is remembered.
///   * CROP: drag the photo to slide it under the print's shape; − and + (or the mouse wheel) zoom. This is for
///     one photo. The print's shape is fixed by the paper (2:3 for a 4x6), and the logo stays where it was put.
/// What is shown is made by the same code that makes the print, so it is what will come out.
/// </summary>
public partial class PlaceWindow : Window
{
    private readonly PlaceWhat _what;
    private readonly string _photo;
    private readonly PaperSize _paper;
    private readonly Settings _s;
    private bool _down;
    private (double X, double Y) _grip;                    // logo: how far the press was from the logo's middle
    private (Point At, PhotoCrop Crop) _dragFrom;           // crop: where the drag started, and the crop then
    private BrandingPlace? _brandPlace;
    private CropPlace _cropPlace;

    /// <summary>The crop as it stands (crop mode). The caller keeps it when the window closes.</summary>
    public PhotoCrop Crop { get; private set; }

    internal Task LastRender { get; private set; } = Task.CompletedTask;

    /// <summary>How many times the picture on screen has been redrawn. The tests watch it climb during a drag.</summary>
    internal int Shown { get; private set; }

    public PlaceWindow() : this(PlaceWhat.Logo, "", PaperSize.BuiltIn[0], new Settings(), null) { }

    /// <param name="settings">Holds the branding file and, in logo mode, takes its new place and size.</param>
    public PlaceWindow(PlaceWhat what, string photoPath, PaperSize paper, Settings settings, PhotoCrop? crop)
    {
        InitializeComponent();
        (_what, _photo, _paper, _s) = (what, photoPath, paper, settings);
        _short = (int)Math.Round(_long * paper.ShortIn / paper.LongIn / 6) * 6;
        // The print on screen is a fixed shape, whatever picture is in it (see the Viewbox in the layout).
        (Sheet.Width, Sheet.Height) = (_long, _short);
        Crop = crop ?? new PhotoCrop();

        if (what == PlaceWhat.Logo)
        {
            Title = "Event Print · Place the logo";
            Heading.Text = "Place the logo";
            HowTo.Text = "Press or drag anywhere on the print and the logo goes there. − and + change its size. It goes on every print in this place.";
            SizeCap.Text = "LOGO SIZE";
        }
        else
        {
            Title = "Event Print · Crop the photo";
            Heading.Text = "Crop this photo";
            HowTo.Text = "Drag the photo to choose the part that prints. − and + zoom out and in. The print keeps its shape, and the logo stays where it is.";
            SizeCap.Text = "ZOOM";
        }
        Render();
    }

    private Branding? Brand => _s.Frame is { Length: > 0 } file && File.Exists(file)
        ? new Branding(file, _s.BrandX, _s.BrandY, _s.BrandSize) : null;

    // ---- showing it ----

    /// <summary>
    /// Asks for the picture to be redrawn. A mouse reports a new position far faster than a picture can be drawn, so
    /// redraws are never queued up and never thrown away: one is drawn at a time, always shown when it is done, and
    /// if things moved on meanwhile another is drawn straight after from wherever they are now. (Until 2026-12-02
    /// every movement cancelled the redraw before it, so nothing was shown until the hand stopped: dragging looked dead.)
    /// </summary>
    private void Render()
    {
        if (_drawing) { _drawAgain = true; return; }
        LastRender = RenderLoop();
    }

    private bool _drawing, _drawAgain;
    private readonly int _long = 1440, _short;       // the full picture; both divide by three, so two thirds of each is exact

    private async Task RenderLoop()
    {
        _drawing = true;
        try
        {
            do
            {
                _drawAgain = false;
                var (brand, crop) = (Brand, Crop);
                // A lighter picture while it is being dragged, the full one when let go: exactly two thirds the size each way,
                // so the two are the same shape to the pixel and the print does not twitch when one replaces the other.
                var (longPx, shortPx) = _down ? (_long * 2 / 3, _short * 2 / 3) : (_long, _short);
                var (bytes, place, used) = await Task.Run(() => PageComposer.Preview(_photo, brand, _paper, longPx, crop, shortPx));
                Preview.Source = new Bitmap(new MemoryStream(bytes));
                Shown++;
                (_brandPlace, _cropPlace) = (place, used);
                SizeText.Text = _what == PlaceWhat.Logo
                    ? place is { } p ? $"{p.Size * 100:0}%" : "none"
                    : $"{used.Zoom * 100:0}%";
                ResetButton.IsEnabled = _what == PlaceWhat.Logo ? brand?.Placed == true : !used.Crop.IsDefault;
            }
            while (_drawAgain);
        }
        catch (Exception e)
        {
            HowTo.Text = $"This cannot be shown: {e.Message}";
        }
        finally
        {
            _drawing = false;
        }
    }

    // ---- pressing and dragging on the print ----

    /// <summary>Where the pointer is on the print, as fractions across and down.</summary>
    private (double X, double Y)? OnPrint(PointerEventArgs e)
    {
        if (Touch.Bounds.Width < 1 || Touch.Bounds.Height < 1) return null;
        var at = e.GetPosition(Touch);
        return (at.X / Touch.Bounds.Width, at.Y / Touch.Bounds.Height);
    }

    private void Touch_Pressed(object? sender, PointerPressedEventArgs e)
    {
        if (OnPrint(e) is not { } at) return;
        _down = true;
        e.Pointer.Capture(Touch);
        e.Handled = true;
        if (_what == PlaceWhat.Logo)
        {
            // Taken hold of by its body, the logo keeps that hold; pressed anywhere else, its middle comes to the pointer.
            _grip = _brandPlace is { Movable: true } place && place.Contains(at.X, at.Y)
                ? (at.X - place.CentreX, at.Y - place.CentreY) : (0, 0);
            MoveLogoTo(at.X - _grip.X, at.Y - _grip.Y);
        }
        else
        {
            _dragFrom = (e.GetPosition(Touch), _cropPlace.Crop);
        }
    }

    private void Touch_Moved(object? sender, PointerEventArgs e)
    {
        if (!_down || OnPrint(e) is not { } at) return;
        if (_what == PlaceWhat.Logo) { MoveLogoTo(at.X - _grip.X, at.Y - _grip.Y); return; }

        // Sliding the photo right shows more of its left, so the middle of what prints moves the other way. A drag
        // right across the print moves it by the width of photo that is showing.
        var now = e.GetPosition(Touch);
        var dx = (now.X - _dragFrom.At.X) / Touch.Bounds.Width * _cropPlace.WidthOfPhoto;
        var dy = (now.Y - _dragFrom.At.Y) / Touch.Bounds.Height * _cropPlace.HeightOfPhoto;
        SetCrop(_dragFrom.Crop with { X = _dragFrom.Crop.X - dx, Y = _dragFrom.Crop.Y - dy });
    }

    private void Touch_Released(object? sender, PointerReleasedEventArgs e)
    {
        _down = false;
        e.Pointer.Capture(null);
        Render();          // the full picture, now it has been let go
    }

    private void Touch_Lost(object? sender, PointerCaptureLostEventArgs e) => _down = false;

    private void Touch_Wheel(object? sender, PointerWheelEventArgs e)
    {
        Resize(e.Delta.Y > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
    }

    // ---- what the presses and keys do ----

    /// <summary>Puts the logo's middle at this point on the print (fractions across and down).</summary>
    internal void MoveLogoTo(double x, double y)
    {
        if (Brand is null) return;
        _s.BrandSize ??= _brandPlace?.Size ?? Branding.DefaultSize;
        (_s.BrandX, _s.BrandY) = (Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
        Render();
    }

    internal void SetCrop(PhotoCrop crop)
    {
        Crop = crop with { X = Math.Clamp(crop.X, 0, 1), Y = Math.Clamp(crop.Y, 0, 1), Zoom = Math.Clamp(crop.Zoom, 1, PhotoCrop.MostZoom) };
        Render();
    }

    private void Resize(double times)
    {
        if (_what == PlaceWhat.Crop) { SetCrop(_cropPlace.Crop with { Zoom = _cropPlace.Zoom * times }); return; }
        if (Brand is null) return;
        var now = _s.BrandSize ?? _brandPlace?.Size ?? Branding.DefaultSize;
        _s.BrandSize = Math.Clamp(now * times, Branding.SmallestSize, Branding.BiggestSize);
        if (_brandPlace is { Movable: true } place) { _s.BrandX ??= place.CentreX; _s.BrandY ??= place.CentreY; }   // it stays where it is
        Render();
    }

    private void Smaller_Click(object? sender, RoutedEventArgs e) => Resize(1 / 1.1);
    private void Bigger_Click(object? sender, RoutedEventArgs e) => Resize(1.1);

    private void Reset_Click(object? sender, RoutedEventArgs e)
    {
        if (_what == PlaceWhat.Logo) (_s.BrandX, _s.BrandY, _s.BrandSize) = (null, null, null);
        else Crop = new PhotoCrop();
        Render();
    }

    private void Done_Click(object? sender, RoutedEventArgs e) => Close();
}
