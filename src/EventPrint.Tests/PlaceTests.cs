using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using EventPrint.App;
using SkiaSharp;

namespace EventPrint.Tests;

/// <summary>
/// Cropping a photo, placing the logo, and the windows they are done in. The mouse here is a press, drag and
/// release sent through the window the way a real one arrives, not a call to the code behind it.
/// </summary>
public class PlaceTests
{
    private static readonly PaperSize FourBySix = PaperSize.BuiltIn[0];

    private static async Task Settle(PlaceWindow window)
    {
        for (var i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); await window.LastRender; await Task.Delay(30); }
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>A point on the print, given as fractions across and down, in the window's own coordinates.</summary>
    private static Point On(PlaceWindow window, double x, double y) =>
        window.Touch.TranslatePoint(new Point(window.Touch.Bounds.Width * x, window.Touch.Bounds.Height * y), window)!.Value;

    private static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [Fact]
    public void CroppingChoosesThePartOfThePhotoThatPrints_AndLeavesTheLogoWhereItWas()
    {
        using var s = new Scratch();
        var photo = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 1800, 1200, SKColors.Tomato);   // dark disc, 300 across, in the middle
        var logo = Logos.Make(Path.Combine(s.Root, "logo.png"));

        // zoomed in twice on the middle: half the photo shows, so the disc is twice the size
        var (jpeg, _, used) = PageComposer.Preview(photo, logo, FourBySix, 1800, new PhotoCrop(Zoom: 2));
        using var zoomed = SKBitmap.Decode(jpeg);
        Assert.Equal((1800, 1200), (zoomed.Width, zoomed.Height));                                    // the print keeps its shape
        Assert.Equal((0.5, 0.5, 0.5), (used.X, used.WidthOfPhoto, used.HeightOfPhoto));
        Assert.True(zoomed.GetPixel(900 + 500, 600).Red < 90, "the disc now reaches 600 from the middle");
        Assert.True(Logos.IsLogo(zoomed.GetPixel(1467, 1047)), "the logo is where it was");

        // slid as far left as it goes: the left half of the photo shows, so the disc is at the right edge
        var (left, _, kept) = PageComposer.Preview(photo, logo, FourBySix, 1800, new PhotoCrop(X: 0, Zoom: 2));
        using var slid = SKBitmap.Decode(left);
        Assert.Equal(0.25, kept.X, 3);                                                                // kept inside the photo
        Assert.True(slid.GetPixel(1790, 600).Red < 90 && slid.GetPixel(900, 600).Red > 90);
        Assert.True(Logos.IsLogo(slid.GetPixel(1467, 1047)), "the logo has not moved");

        // and that is what prints
        using var page = PageComposer.Page(photo, logo, FourBySix, 300, new PhotoCrop(X: 0, Zoom: 2));
        Assert.Equal((1200, 1800), (page.Width, page.Height));
    }

    [AvaloniaFact]
    public async Task TheLogoGoesWhereThePrintIsPressedOrDraggedTo()
    {
        using var s = new Scratch();
        var photo = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 1800, 1200, SKColors.SeaGreen);
        var settings = new Settings { Frame = Logos.Make(Path.Combine(s.Root, "studio-logo.png")) };
        var window = new PlaceWindow(photo, FourBySix, settings, null);
        window.Show();
        await Settle(window);
        Assert.Equal("30%", window.SizeText.Text);
        Assert.False(window.ResetButton.IsEnabled);

        // press on an empty part of the print: the middle of the logo comes to the pointer
        window.MouseDown(On(window, 0.30, 0.25), MouseButton.Left);
        await Settle(window);
        Assert.Equal((0.30, 0.25), (Math.Round(settings.BrandX!.Value, 2), Math.Round(settings.BrandY!.Value, 2)));
        // drag: it follows
        window.MouseMove(On(window, 0.45, 0.40));
        window.MouseMove(On(window, 0.60, 0.70));
        window.MouseUp(On(window, 0.60, 0.70), MouseButton.Left);
        await Settle(window);
        Assert.Equal((0.60, 0.70), (Math.Round(settings.BrandX!.Value, 2), Math.Round(settings.BrandY!.Value, 2)));
        // moving the pointer with the button up does nothing
        window.MouseMove(On(window, 0.10, 0.10));
        await Settle(window);
        Assert.Equal(0.60, Math.Round(settings.BrandX!.Value, 2));

        // taken hold of by its body, off-centre, it does not jump: it moves by as much as the pointer does
        window.MouseDown(On(window, 0.65, 0.72), MouseButton.Left);
        window.MouseMove(On(window, 0.45, 0.52));
        window.MouseUp(On(window, 0.45, 0.52), MouseButton.Left);
        await Settle(window);
        Assert.Equal((0.40, 0.50), (Math.Round(settings.BrandX!.Value, 2), Math.Round(settings.BrandY!.Value, 2)));

        Click(window.BiggerButton);
        await Settle(window);
        Assert.Equal("33%", window.SizeText.Text);
        Assert.Equal(0.40, Math.Round(settings.BrandX!.Value, 2));                    // bigger, in the same place
        window.CaptureRenderedFrame()?.Save(Pictures.File("7-place-logo.png"));

        Click(window.ResetButton);
        await Settle(window);
        Assert.Equal((null, null, null), (settings.BrandX, settings.BrandY, settings.BrandSize));
        window.Close();
    }

    /// <summary>
    /// A hand does not pause between movements: the mouse reports a new position every few thousandths of a second,
    /// faster than the picture can be redrawn. The logo must still be seen to follow, not only jump at the end.
    /// (Until 2026-12-02 each movement threw away the redraw before it, so nothing was shown until the hand stopped,
    /// and on a real photo, with a real mouse, dragging looked dead.)
    /// </summary>
    [AvaloniaFact]
    public async Task TheLogoIsSeenToFollowWhileTheMouseKeepsMoving()
    {
        using var s = new Scratch();
        var photo = Scratch.Photo(Path.Combine(s.Root, "camera.jpg"), 6000, 4000, SKColors.SeaGreen);     // the size a camera makes
        var settings = new Settings { Frame = Logos.Make(Path.Combine(s.Root, "studio-logo.png"), 3000, 1000) };
        var window = new PlaceWindow(photo, FourBySix, settings, null);
        window.Show();
        await Settle(window);

        window.MouseDown(On(window, 0.2, 0.2), MouseButton.Left);
        var before = window.Shown;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 1; i <= 150; i++)                                       // about a second and a half of steady movement
        {
            window.MouseMove(On(window, 0.2 + 0.004 * i, 0.2 + 0.003 * i));
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(8);
        }
        var during = window.Shown - before;
        var seconds = clock.Elapsed.TotalSeconds;
        window.MouseUp(On(window, 0.8, 0.65), MouseButton.Left);
        await Settle(window);

        File.WriteAllText(Pictures.File("drag-rate.txt"), $"{during} redraws in {seconds:0.0} s of dragging a logo over a 6000 x 4000 photo");
        Assert.True(during >= 6, $"the picture was redrawn only {during} times in {seconds:0.0} s of dragging");
        Assert.Equal((0.80, 0.65), (Math.Round(settings.BrandX!.Value, 2), Math.Round(settings.BrandY!.Value, 2)));
    }

    /// <summary>
    /// While the logo is held, a lighter picture is shown; when it is let go, the full one. The photo underneath must
    /// be in exactly the same place in both. (2026-12-02: the two pictures were slightly different shapes, 900 x 600
    /// against 1400 x 933, so the print re-fitted itself and the photo twitched a couple of pixels sideways.)
    /// </summary>
    [AvaloniaFact]
    public async Task ThePhotoDoesNotShiftWhileTheLogoIsBeingMoved()
    {
        using var s = new Scratch();
        var photo = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 3000, 2000, SKColors.Tomato);     // a dark disc in the middle
        var settings = new Settings { Frame = Logos.Make(Path.Combine(s.Root, "studio-logo.png")) };
        var window = new PlaceWindow(photo, FourBySix, settings, null);
        window.Show();
        await Settle(window);

        // where the disc's left and right edges fall on the screen, along the row through the middle of the print
        (int Left, int Right) Disc()
        {
            using var stream = new MemoryStream();
            window.CaptureRenderedFrame()!.Save(stream);
            using var shot = SKBitmap.Decode(stream.ToArray());
            var (from, to) = (On(window, 0, 0.5), On(window, 1, 0.5));
            var dark = Enumerable.Range((int)from.X, (int)(to.X - from.X)).Where(x => shot.GetPixel(x, (int)from.Y).Red < 90).ToList();
            return (dark.First(), dark.Last());
        }

        var atRest = (Corner: On(window, 0, 0), Far: On(window, 1, 1), Disc: Disc());

        window.MouseDown(On(window, 0.85, 0.12), MouseButton.Left);          // hold the logo in a corner, clear of the disc
        await Settle(window);
        var held = (Corner: On(window, 0, 0), Far: On(window, 1, 1), Disc: Disc());
        window.MouseUp(On(window, 0.85, 0.12), MouseButton.Left);
        await Settle(window);
        var letGo = (Corner: On(window, 0, 0), Far: On(window, 1, 1), Disc: Disc());

        Assert.Equal((atRest.Corner, atRest.Far), (held.Corner, held.Far));          // the print itself has not moved or changed size
        Assert.Equal((atRest.Corner, atRest.Far), (letGo.Corner, letGo.Far));
        Assert.InRange(held.Disc.Left - atRest.Disc.Left, -1, 1);                    // nor has the photo in it (a pixel of softness allowed)
        Assert.InRange(held.Disc.Right - atRest.Disc.Right, -1, 1);
        Assert.Equal(atRest.Disc, letGo.Disc);
    }

    [AvaloniaFact]
    public async Task AFrameTheShapeOfThePrintCanBePlacedTooOnceItIsMadeSmaller()
    {
        using var s = new Scratch();
        var photo = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 1800, 1200, SKColors.SeaGreen);
        var settings = new Settings { Frame = Scratch.BottomBand(Path.Combine(s.Root, "band.png"), 1800, 1200, SKColors.Navy) };
        var window = new PlaceWindow(photo, FourBySix, settings, null);
        window.Show();
        await Settle(window);
        Assert.Equal("100%", window.SizeText.Text);                                   // filling the sheet

        Click(window.SmallerButton);
        await Settle(window);
        // it nearly fills the sheet, so any press takes hold of it; dragging down by 0.3 moves it down by 0.3
        window.MouseDown(On(window, 0.5, 0.5), MouseButton.Left);
        window.MouseMove(On(window, 0.5, 0.65));
        window.MouseMove(On(window, 0.5, 0.8));
        window.MouseUp(On(window, 0.5, 0.8), MouseButton.Left);
        await Settle(window);
        Assert.Equal("91%", window.SizeText.Text);
        Assert.Equal((0.5, 0.8), (Math.Round(settings.BrandX!.Value, 2), Math.Round(settings.BrandY!.Value, 2)));
        window.Close();
    }

    /// <summary>
    /// The crop box: the whole photo is shown, with a box over the part that prints. The photo here is 6:5, squarer
    /// than a 4x6 print, so the box starts as wide as the photo and four fifths of its height, in the middle.
    /// </summary>
    [AvaloniaFact]
    public async Task TheCropBoxIsMovedByDraggingItAndResizedByItsCornerSpots()
    {
        using var s = new Scratch();
        var photo = Scratch.Photo(Path.Combine(s.Root, "squarer.jpg"), 1800, 1500, SKColors.Tomato);
        var settings = new Settings { Frame = Logos.Make(Path.Combine(s.Root, "studio-logo.png")) };
        var window = new CropWindow(photo, FourBySix, settings, null);
        window.Show();
        await window.Opened;
        Dispatcher.UIThread.RunJobs();

        Point At(double x, double y) =>
            window.Touch.TranslatePoint(new Point(window.Touch.Bounds.Width * x, window.Touch.Bounds.Height * y), window)!.Value;
        void Drag((double X, double Y) from, (double X, double Y) to)
        {
            window.MouseDown(At(from.X, from.Y), MouseButton.Left);
            window.MouseMove(At((from.X + to.X) / 2, (from.Y + to.Y) / 2));
            window.MouseMove(At(to.X, to.Y));
            window.MouseUp(At(to.X, to.Y), MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }
        // what the print code makes of the crop the window is holding: the middle of what prints, and its shape
        (double X, double Y, double Shape) Prints()
        {
            var used = PageComposer.Preview(photo, null, FourBySix, 600, window.Crop).Crop;
            return (Math.Round(used.X, 2), Math.Round(used.Y, 2), Math.Round(used.WidthOfPhoto * 1800 / (used.HeightOfPhoto * 1500), 2));
        }

        Assert.True(window.Crop.IsDefault);
        Assert.False(window.ResetButton.IsEnabled);
        Assert.Equal((0.5, 0.5, 1.5), Prints());

        // the bottom right spot, pulled in toward the top left: the top left corner stays put, the shape is kept
        Drag((0.99, 0.89), (0.60, 0.58));
        Assert.Equal(1 / 0.6, window.Crop.Zoom, 1);
        Assert.Equal((0.30, 0.34, 1.5), Prints());
        Assert.True(window.ResetButton.IsEnabled);

        // dragged by its inside, it moves without changing size
        Drag((0.30, 0.34), (0.50, 0.54));
        Assert.Equal((0.50, 0.54, 1.5), Prints());
        Assert.Equal(1 / 0.6, window.Crop.Zoom, 1);

        // it cannot be dragged off the photo: pulled far right, it stops at the edge
        Drag((0.50, 0.54), (0.97, 0.54));
        Assert.Equal((0.70, 0.54, 1.5), Prints());

        // a spot pulled past the edge of the photo stops there too (the top right spot, pulled up and out)
        Drag((0.995, 0.305), (0.999, 0.01));
        Assert.Equal(1.5, Prints().Shape);
        Assert.True(window.Crop.X + 0.5 / window.Crop.Zoom <= 1.0005);

        // pressing outside the box does nothing
        var before = window.Crop;
        Drag((0.05, 0.95), (0.3, 0.6));
        Assert.Equal(before, window.Crop);

        Assert.Equal((null, null, null), (settings.BrandX, settings.BrandY, settings.BrandSize));   // the logo was not touched
        window.CaptureRenderedFrame()?.Save(Pictures.File("8-crop.png"));

        Click(window.ResetButton);
        Assert.True(window.Crop.IsDefault);
        window.Close();
    }

    [AvaloniaFact]
    public async Task RefreshAddPhotoAndWatching()
    {
        using var s = new Scratch();
        var camera = s.Folder("camera");
        var first = Scratch.Photo(Path.Combine(camera, "IMG_0001.jpg"), 1800, 1200, SKColors.Tomato);
        var data = new AppData(s.Folder("data"));
        data.Save(new Settings { Folder = camera, Printer = "FUJIFILM_DX400", Frame = Logos.Make(Path.Combine(s.Root, "logo.png")) });
        data.Save(new Dictionary<string, PhotoCrop> { [first] = new(X: 0.3, Zoom: 2) });      // cropped by hand last time
        var printers = new FakePrinters();
        var window = new MainWindow(data, printers);
        window.Show();
        async Task Wait()
        {
            for (var i = 0; i < 12; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(40); }
            await window.LastPapers; await window.LastPreview; await window.LastPrint;
            Dispatcher.UIThread.RunJobs();
        }
        string Picked() => ((PhotoRow)window.PhotoList.SelectedItem!).Name;
        await Wait();

        Assert.True(window.WatchBox.IsChecked);                                       // watching is the usual state
        Assert.True(window.AdjustButton.IsVisible);                                   // there is branding to adjust
        Assert.Equal("Crop", window.CropButton.Content);                              // the key always says Crop, cropped or not

        // a photo from somewhere else, for a reprint: it goes to the top and is picked; twice is still once
        var elsewhere = Scratch.Photo(Path.Combine(s.Folder("usb stick"), "reprint.jpg"), 1800, 1200, SKColors.SteelBlue);
        Assert.Equal(1, window.ImportPhotos([elsewhere, Path.Combine(s.Root, "not there.jpg")]));
        window.ImportPhotos([elsewhere]);
        await Wait();
        Assert.Equal(["reprint.jpg", "IMG_0001.jpg"], window.PhotoList.Items.Cast<PhotoRow>().Select(r => r.Name));
        Assert.Equal("reprint.jpg", Picked());
        Assert.Equal("Crop", window.CropButton.Content);
        Assert.True(File.Exists(elsewhere) && Directory.GetFiles(camera).Length == 1, "nothing was copied or moved");

        // told to stay on this photo: a new shot does not take its place until Refresh is pressed
        window.SetWatching(false);
        Assert.False(window.WatchBox.IsChecked);
        Assert.False(data.LoadSettings().Watching);
        Scratch.Photo(Path.Combine(camera, "IMG_0002.jpg"), 1800, 1200, SKColors.SeaGreen);
        window.Tick();
        await Task.Delay(1200);
        window.Tick();
        await Wait();
        Assert.Equal("reprint.jpg", Picked());
        Assert.Equal(2, window.PhotoList.ItemCount);

        window.RefreshNow();
        await Wait();
        Assert.Equal("IMG_0002.jpg", Picked());
        Assert.Equal("1 new photo from the folder.", window.StatusText.Text);
        window.RefreshNow();
        Assert.Equal("Nothing new in the folder.", window.StatusText.Text);

        // watching again: the next shot appears by itself
        window.WatchBox.IsChecked = true;
        Assert.True(data.LoadSettings().Watching);
        Scratch.Photo(Path.Combine(camera, "IMG_0003.jpg"), 1800, 1200, SKColors.Gold);
        window.Tick();
        await Task.Delay(1200);
        window.Tick();
        await Wait();
        Assert.Equal("IMG_0003.jpg", Picked());
        window.CaptureRenderedFrame()?.Save(Pictures.File("9-main.png"));

        // the hand crop is used when its photo prints
        window.PhotoList.SelectedItem = window.PhotoList.Items.Cast<PhotoRow>().First(r => r.Name == "IMG_0001.jpg");
        await Wait();
        window.PrintButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Wait();
        Assert.True(File.Exists(Assert.Single(printers.Sent).File));
        window.Close();
    }

    [AvaloniaFact]
    public void TheQuestionWindowGivesBackTheAnswerPressed()
    {
        var ask = new AskWindow("Keep watching for new photos?", "Detail.", "Keep watching", "Stay on this photo");
        ask.Show();
        ask.CaptureRenderedFrame()?.Save(Pictures.File("10-ask.png"));
        ask.YesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(ask.Answer);
        Assert.False(new AskWindow("?", "", "a", "b").Answer);                       // closed without answering is the second answer
    }
}
