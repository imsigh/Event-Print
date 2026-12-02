using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using EventPrint.Core;

namespace EventPrint.App;

/// <summary>
/// Placing the logo, kept off the main window so that stays simple. Press or drag anywhere on the print and the
/// logo goes there; − and + (or the mouse wheel) change its size. It is for every print, and is remembered.
/// What is shown is made by the same code that makes the print, so it is what will come out.
/// (Cropping a photo is a different window, <see cref="CropWindow"/>.)
/// </summary>
public partial class PlaceWindow : Window
{
    private readonly string _photo;
    private readonly PaperSize _paper;
    private readonly Settings _s;
    private readonly PhotoCrop? _crop;
    private readonly int _long = 1440, _short;       // the full picture; both divide by three, so two thirds of each is exact
    private bool _down;
    private (double X, double Y) _grip;              // how far the press was from the middle of the logo
    private BrandingPlace? _brandPlace;
    private bool _drawing, _drawAgain;

    internal Task LastRender { get; private set; } = Task.CompletedTask;

    /// <summary>How many times the picture on screen has been redrawn. The tests watch it climb during a drag.</summary>
    internal int Shown { get; private set; }

    public PlaceWindow() : this("", PaperSize.BuiltIn[0], new Settings(), null) { }

    /// <param name="settings">Holds the branding file, and takes the new place and size of the logo.</param>
    /// <param name="crop">How the photo shown has been cropped, so the logo is placed on what will really print.</param>
    public PlaceWindow(string photoPath, PaperSize paper, Settings settings, PhotoCrop? crop)
    {
        InitializeComponent();
        (_photo, _paper, _s, _crop) = (photoPath, paper, settings, crop);
        _short = (int)Math.Round(_long * paper.ShortIn / paper.LongIn / 6) * 6;
        // The print on screen is a fixed shape, whatever picture is in it (see the Viewbox in the layout).
        (Sheet.Width, Sheet.Height) = (_long, _short);

        Title = "Event Print · Place the logo";
        Heading.Text = "Place the logo";
        HowTo.Text = "Press or drag anywhere on the print and the logo goes there. − and + change its size. It goes on every print in this place.";
        SizeCap.Text = "LOGO SIZE";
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

    private async Task RenderLoop()
    {
        _drawing = true;
        try
        {
            do
            {
                _drawAgain = false;
                var brand = Brand;
                // A lighter picture while it is being dragged, the full one when let go: exactly two thirds the size each
                // way, so the two are the same shape to the pixel and the print does not twitch when one replaces the other.
                var (longPx, shortPx) = _down ? (_long * 2 / 3, _short * 2 / 3) : (_long, _short);
                var (bytes, place, _) = await Task.Run(() => PageComposer.Preview(_photo, brand, _paper, longPx, _crop, shortPx));
                Preview.Source = new Bitmap(new MemoryStream(bytes));
                Shown++;
                _brandPlace = place;
                SizeText.Text = place is { } p ? $"{p.Size * 100:0}%" : "none";
                ResetButton.IsEnabled = brand?.Placed == true;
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
        // Taken hold of by its body, the logo keeps that hold; pressed anywhere else, its middle comes to the pointer.
        _grip = _brandPlace is { Movable: true } place && place.Contains(at.X, at.Y)
            ? (at.X - place.CentreX, at.Y - place.CentreY) : (0, 0);
        MoveLogoTo(at.X - _grip.X, at.Y - _grip.Y);
    }

    private void Touch_Moved(object? sender, PointerEventArgs e)
    {
        if (_down && OnPrint(e) is { } at) MoveLogoTo(at.X - _grip.X, at.Y - _grip.Y);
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

    /// <summary>Puts the middle of the logo at this point on the print (fractions across and down).</summary>
    internal void MoveLogoTo(double x, double y)
    {
        if (Brand is null) return;
        _s.BrandSize ??= _brandPlace?.Size ?? Branding.DefaultSize;
        (_s.BrandX, _s.BrandY) = (Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
        Render();
    }

    private void Resize(double times)
    {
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
        (_s.BrandX, _s.BrandY, _s.BrandSize) = (null, null, null);
        Render();
    }

    private void Done_Click(object? sender, RoutedEventArgs e) => Close();
}
