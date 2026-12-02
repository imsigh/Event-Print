using System.Text;
using SkiaSharp;

namespace EventPrint.Tests;

public class CoreTests
{
    // Written in the shape Epson-built drivers (the DX400's among them) describe their paper. Made up for the
    // test: the real DX400 file on the Mac has not been read yet.
    private const string SamplePpd = """
        *PPD-Adobe: "4.3"
        *DefaultPageSize: 4x6
        *PageSize 4x6/4 x 6 in: "<</PageSize[288 432]>>setpagedevice"
        *PageSize 4x6.NMgn/4 x 6 in (Borderless): "<</PageSize[288 432]>>setpagedevice"
        *PageSize 5x7.NMgn/5 x 7 in (Borderless): "<</PageSize[360 504]>>setpagedevice"
        *PageSize Odd/No dimensions given: "<</PageSize[1 1]>>setpagedevice"
        *PaperDimension 4x6/4 x 6 in: "288 432"
        *PaperDimension 4x6.NMgn/4 x 6 in (Borderless): "288 432"
        *PaperDimension 5x7.NMgn/5 x 7 in (Borderless): "360 504"
        *ImageableArea 4x6/4 x 6 in: "8.5 8.5 279.5 423.5"
        *ImageableArea 4x6.NMgn/4 x 6 in (Borderless): "0 0 288 432"
        *ImageableArea 5x7.NMgn/5 x 7 in (Borderless): "0 0 360 504"
        """;

    [Fact]
    public void ThePrintersPaperListIsReadFromItsDescription()
    {
        var papers = Ppd.Papers(SamplePpd);
        Assert.Equal(["4x6", "4x6.NMgn", "5x7.NMgn"], papers.Select(p => p.Name));   // the one with no size is left out
        Assert.False(papers[0].Borderless);
        Assert.True(papers[1].Borderless);
        Assert.Equal((5.0, 7.0), (papers[2].ShortIn, papers[2].LongIn));
        Assert.Equal((1200, 1800), papers[1].Pixels(300));
        Assert.Equal("4 x 6 in (Borderless)", papers[1].ToString());
    }

    [Fact]
    public void APhotoIsCroppedToFillThePaperAndTurnedToTheWayThePrinterWantsIt()
    {
        using var s = new Scratch();
        var paper = PaperSize.BuiltIn[0];                                   // 4x6, which the driver holds upright: 1200 x 1800
        var landscape = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 1600, 900, SKColors.Tomato);      // 16:9, wider than 6:4
        var portrait = Scratch.Photo(Path.Combine(s.Root, "tall.jpg"), 900, 1600, SKColors.SteelBlue);

        using var a = PageComposer.Page(landscape, null, paper, 300);
        using var b = PageComposer.Page(portrait, null, paper, 300);
        Assert.Equal((1200, 1800), (a.Width, a.Height));
        Assert.Equal((1200, 1800), (b.Width, b.Height));

        // filled to every edge: no white corners, and the disc in the middle of the photo is in the middle of the page
        foreach (var page in new[] { a, b })
        {
            Assert.NotEqual(SKColors.White, page.GetPixel(2, 2));
            Assert.True(page.GetPixel(600, 900).Red < 90, "the middle of the photo should be the middle of the print");
        }

        // cropped, not squashed: the disc stays round (a quarter of the photo's short side, scaled with the crop)
        using var view = SKBitmap.Decode(PageComposer.PreviewJpeg(landscape, null, paper, 1800));
        Assert.Equal((1800, 1200), (view.Width, view.Height));
        Assert.True(view.GetPixel(900 + 280, 600).Red < 90 && view.GetPixel(900, 600 + 280).Red < 90);
        Assert.True(view.GetPixel(900 + 330, 600).Red > 90 && view.GetPixel(900, 600 + 330).Red > 90);
    }

    [Fact]
    public void AFrameGoesOverThePhotoAndDecidesWhichWayRoundThePrintIs()
    {
        using var s = new Scratch();
        var paper = PaperSize.BuiltIn[0];
        var portrait = Scratch.Photo(Path.Combine(s.Root, "tall.jpg"), 900, 1600, SKColors.SteelBlue);
        var frame = Scratch.Frame(Path.Combine(s.Root, "frame.png"), 1800, 1200, SKColors.DarkGreen);   // a landscape frame

        using var view = SKBitmap.Decode(PageComposer.PreviewJpeg(portrait, frame, paper, 1800));
        Assert.Equal((1800, 1200), (view.Width, view.Height));
        var edge = view.GetPixel(900, 30);
        Assert.True(edge.Green > edge.Red && edge.Green > edge.Blue && edge.Green < 140, "the frame's green band runs along the edge");
        Assert.True(view.GetPixel(900, 600).Red < 90, "the photo shows through the middle");

        using var page = PageComposer.Page(portrait, frame, paper, 300);
        Assert.Equal((1200, 1800), (page.Width, page.Height));
    }

    [Fact]
    public void ABrandingBandAlongTheBottomDoesNotCoverThePhoto_ThePhotoIsCentredAboveIt()
    {
        using var s = new Scratch();
        var paper = PaperSize.BuiltIn[0];
        var photo = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 1800, 1200, SKColors.Tomato);
        var band = Scratch.BottomBand(Path.Combine(s.Root, "band.png"), 1800, 1200, SKColors.Navy);

        using var view = SKBitmap.Decode(PageComposer.PreviewJpeg(photo, band, paper, 1800));
        Assert.Equal((1800, 1200), (view.Width, view.Height));
        var strip = view.GetPixel(900, 1100);
        Assert.True(strip.Blue > 90 && strip.Red < 40, "the band is along the bottom");
        // the photo's middle (its dark disc, 300 across each way from centre) sits in the middle of the 960 above the band
        Assert.True(view.GetPixel(900, 480).Red < 90);
        Assert.True(view.GetPixel(900, 480 - 280).Red < 90 && view.GetPixel(900, 480 + 280).Red < 90);
        Assert.True(view.GetPixel(900, 480 - 330).Red > 90 && view.GetPixel(900 + 330, 480).Red > 90);
        Assert.NotEqual(SKColors.White, view.GetPixel(2, 2));                    // still filled to the edges above the band
    }

    [Fact]
    public void ThePrintFileIsOnePageTheSizeOfThePaper()
    {
        using var s = new Scratch();
        var photo = Scratch.Photo(Path.Combine(s.Root, "a.jpg"), 1600, 1067, SKColors.Tomato);
        var paper = new PaperSize("5x7.NMgn", "5 x 7 in (Borderless)", 360, 504, true);

        var pdf = PrintFile.Make(photo, null, paper, 300, "pdf", s.Folder("out"));
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(pdf));
        Assert.StartsWith("%PDF-1.4", text);
        Assert.Contains("/MediaBox [0 0 360 504]", text);
        Assert.Contains("/Width 1500 /Height 2100", text);
        Assert.Contains("q 360 0 0 504 0 0 cm /Im0 Do Q", text);
        Assert.EndsWith("%%EOF\n", text);
        // every entry in the table at the end points at the object it says it does
        var xref = int.Parse(text[(text.LastIndexOf("startxref\n", StringComparison.Ordinal) + 10)..].Split('\n')[0]);
        var rows = text[xref..].Split('\n').Skip(3).Take(5).ToList();
        for (var i = 0; i < rows.Count; i++)
            Assert.StartsWith($"{i + 1} 0 obj", text[int.Parse(rows[i][..10])..]);

        var jpeg = PrintFile.Make(photo, null, paper, 300, "jpeg", s.Folder("out"));
        using var back = SKBitmap.Decode(jpeg);
        Assert.Equal((1500, 2100), (back.Width, back.Height));
    }

    [Fact]
    public void ANewPhotoIsTakenOnlyOnceItHasStoppedGrowing_AndWhatWasThereBeforeIsNotNew()
    {
        using var s = new Scratch();
        var folder = s.Folder("camera");
        Scratch.Photo(Path.Combine(folder, "old.jpg"), 300, 200, SKColors.Gray);
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "not a photo");
        var watch = new FolderWatch();
        var start = DateTime.UtcNow;

        Assert.Single(watch.Open(folder));
        Assert.Empty(watch.Poll(start));

        var arriving = Path.Combine(folder, "new.jpg");
        File.WriteAllBytes(arriving, new byte[1000]);                          // the camera software has started writing
        Assert.Empty(watch.Poll(start.AddSeconds(1)));
        Scratch.Photo(arriving, 300, 200, SKColors.Tomato);                    // and has now finished: the size changed
        Assert.Empty(watch.Poll(start.AddSeconds(2)));
        Assert.Empty(watch.Poll(start.AddSeconds(2.5)));                       // the same size, but not for long enough
        Assert.Equal([arriving], watch.Poll(start.AddSeconds(3.5)));
        Assert.Empty(watch.Poll(start.AddSeconds(5)));                         // handed over once only

        Assert.True(File.Exists(Path.Combine(folder, "old.jpg")) && File.Exists(arriving), "the folder is only read");
    }

    [Fact]
    public void SettingsComeBackAsTheyWereSaved()
    {
        using var s = new Scratch();
        var data = new AppData(s.Folder("data"));
        Assert.Equal((1, 300, null), (data.LoadSettings().Copies, data.LoadSettings().Dpi, data.LoadSettings().SendAs));
        data.Save(new Settings { Folder = "/photos", Printer = "DX400", Paper = "4x6.NMgn", Copies = 2 });
        var back = data.LoadSettings();
        Assert.Equal(("/photos", "DX400", "4x6.NMgn", 2), (back.Folder, back.Printer, back.Paper, back.Copies));
    }
}

public class LogoTests
{
    [Fact]
    public void ALogoSitsOnThePhotoInTheBottomRightCorner_AndCanBeMovedAndResized()
    {
        using var s = new Scratch();
        var paper = PaperSize.BuiltIn[0];                                                 // 4x6
        var wide = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 1800, 1200, SKColors.Tomato);
        var tall = Scratch.Photo(Path.Combine(s.Root, "tall.jpg"), 1200, 1800, SKColors.SteelBlue);
        var logo = Logos.Make(Path.Combine(s.Root, "logo.png"));

        // by itself: 30% of the long side wide, in the bottom right corner, the photo still filling the sheet
        var (jpeg, place) = PageComposer.Preview(wide, logo, paper, 1800);
        using var view = SKBitmap.Decode(jpeg);
        Assert.Equal((1800, 1200), (view.Width, view.Height));
        Assert.True(place!.Value.Movable);
        Assert.Equal(0.30, place.Value.Size, 3);
        Assert.True(Logos.IsLogo(view.GetPixel(1467, 1047)), "the logo is in the bottom right corner");
        Assert.False(Logos.IsLogo(view.GetPixel(1467, 900)));
        Assert.True(view.GetPixel(900, 600).Red < 90, "the photo still fills the sheet, centred");
        Assert.NotEqual(SKColors.White, view.GetPixel(2, 2));
        Assert.True(place.Value.Contains(1467 / 1800.0, 1047 / 1200.0) && !place.Value.Contains(0.5, 0.5));

        // a logo does not decide which way round the print is: a portrait photo stays portrait
        using var portrait = SKBitmap.Decode(PageComposer.PreviewJpeg(tall, logo, paper, 1800));
        Assert.Equal((1200, 1800), (portrait.Width, portrait.Height));
        Assert.True(Logos.IsLogo(portrait.GetPixel(1200 - 63 - 270, 1800 - 63 - 90)), "the same size, in the same corner");

        // moved to the top left and made bigger
        var moved = new Branding(logo, X: 0.25, Y: 0.25, Size: 0.5);
        using var after = SKBitmap.Decode(PageComposer.Preview(wide, moved, paper, 1800).Jpeg);
        Assert.True(Logos.IsLogo(after.GetPixel(450, 300)) && Logos.IsLogo(after.GetPixel(450 + 400, 300)));   // 900 wide now
        Assert.False(Logos.IsLogo(after.GetPixel(1467, 1047)));

        // what prints is the same picture, turned the way the printer holds the paper
        using var page = PageComposer.Page(wide, moved, paper, 300);
        Assert.Equal((1200, 1800), (page.Width, page.Height));
        Assert.Contains(true, new[] { page.GetPixel(300, 1350), page.GetPixel(900, 450) }.Select(Logos.IsLogo));
    }

    [Fact]
    public void AFrameTheShapeOfThePrintFillsTheSheetUntilItIsResized()
    {
        using var s = new Scratch();
        var paper = PaperSize.BuiltIn[0];
        var photo = Scratch.Photo(Path.Combine(s.Root, "wide.jpg"), 1800, 1200, SKColors.Tomato);
        var band = Scratch.BottomBand(Path.Combine(s.Root, "band.png"), 1800, 1200, SKColors.Navy);

        var filling = PageComposer.Preview(photo, band, paper, 1800).Brand!.Value;
        Assert.False(filling.Movable);
        Assert.Equal((0.0, 0.0, 1.0, 1.0), (filling.Left, filling.Top, filling.Width, filling.Height));

        // made smaller, it becomes a logo in the middle of the sheet, and the photo fills the sheet again
        var smaller = PageComposer.Preview(photo, new Branding(band, Size: 0.5), paper, 1800);
        Assert.True(smaller.Brand!.Value.Movable);
        Assert.Equal((0.5, 0.5), (smaller.Brand.Value.CentreX, smaller.Brand.Value.CentreY));
        using var view = SKBitmap.Decode(smaller.Jpeg);
        Assert.True(view.GetPixel(900, 600 + 280).Red < 90 || view.GetPixel(900, 600 + 280).Blue > 90);     // disc or band, not blank
        Assert.NotEqual(SKColors.White, view.GetPixel(900, 1195));                                            // photo reaches the bottom edge
    }
}
