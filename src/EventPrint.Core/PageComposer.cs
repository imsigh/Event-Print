using SkiaSharp;

namespace EventPrint.Core;

/// <summary>
/// Makes the picture that goes on the paper: the photo cropped from its centre to fill the sheet, with the frame
/// (a PNG with a see-through middle: a Santa border, a logo) laid over the top. The preview on screen and the
/// print are made by the same code, so what is shown is what prints.
/// </summary>
public static class PageComposer
{
    /// <summary>The page exactly as the driver wants it: its width and height, at <paramref name="dpi"/>.</summary>
    public static SKBitmap Page(string photoPath, string? framePath, PaperSize paper, int dpi)
    {
        var (w, h) = paper.Pixels(dpi);
        var view = View(photoPath, framePath, Math.Min(w, h), Math.Max(w, h));
        if ((view.Width > view.Height) == (w > h) || w == h) return view;
        using (view) return Turned(view, 90);
    }

    /// <summary>The same picture the right way up for a person to look at, as JPEG bytes.</summary>
    public static byte[] PreviewJpeg(string photoPath, string? framePath, PaperSize paper, int longPx = 1400)
    {
        var shortPx = (int)Math.Round(longPx * paper.ShortIn / paper.LongIn);
        using var view = View(photoPath, framePath, shortPx, longPx);
        return Jpeg(view, 88);
    }

    /// <summary>A small picture of the photo alone, for the list.</summary>
    public static byte[] ThumbJpeg(string photoPath, int longPx = 260)
    {
        using var photo = LoadUpright(photoPath, longPx);
        var scale = (double)longPx / Math.Max(photo.Width, photo.Height);
        if (scale >= 1) return Jpeg(photo, 85);
        using var small = new SKBitmap((int)Math.Round(photo.Width * scale), (int)Math.Round(photo.Height * scale));
        using (var canvas = new SKCanvas(small)) Draw(canvas, photo, new SKRect(0, 0, photo.Width, photo.Height), new SKRect(0, 0, small.Width, small.Height));
        return Jpeg(small, 85);
    }

    public static byte[] Jpeg(SKBitmap bitmap, int quality)
    {
        using var pixels = bitmap.PeekPixels();
        // 4:4:4: no colour smearing on the red of a Santa suit against white.
        using var data = pixels.Encode(new SKJpegEncoderOptions(quality, SKJpegEncoderDownsample.Downsample444, SKJpegEncoderAlphaOption.Ignore));
        return data.ToArray();
    }

    /// <summary>
    /// The picture upright. With a frame, the frame decides which way round the print is (a landscape frame makes
    /// a landscape print, and a portrait photo is cropped to it); without one, the photo decides.
    /// </summary>
    private static SKBitmap View(string photoPath, string? framePath, int shortPx, int longPx)
    {
        using var photo = LoadUpright(photoPath, longPx);
        using var frame = framePath is { Length: > 0 } && File.Exists(framePath) ? SKBitmap.Decode(framePath) : null;
        var landscape = frame is not null ? frame.Width >= frame.Height : photo.Width >= photo.Height;
        var (w, h) = landscape ? (longPx, shortPx) : (shortPx, longPx);

        var page = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(page);
        canvas.Clear(SKColors.White);

        // The photo fills the part of the sheet the frame leaves clear (the whole sheet when there is no frame),
        // cropped from its centre to that shape. So a branding band along the bottom does not cover the bottom of
        // the photo: the photo is centred in the space above it.
        var open = frame is null ? new SKRect(0, 0, w, h) : ClearPart(frame, w, h);
        var shape = (double)open.Width / open.Height;
        double cropW = photo.Width, cropH = photo.Height;
        if (cropW / cropH > shape) cropW = cropH * shape; else cropH = cropW / shape;
        var left = (float)((photo.Width - cropW) / 2);
        var top = (float)((photo.Height - cropH) / 2);
        Draw(canvas, photo, new SKRect(left, top, left + (float)cropW, top + (float)cropH), open);

        if (frame is not null) Draw(canvas, frame, new SKRect(0, 0, frame.Width, frame.Height), new SKRect(0, 0, w, h));
        return page;
    }

    /// <summary>
    /// The box round everything in the frame that can be seen through, scaled to a sheet of w x h. A frame that is
    /// see-through nowhere, or cannot be read that way, gives the whole sheet.
    /// </summary>
    private static SKRect ClearPart(SKBitmap frame, int w, int h)
    {
        var whole = new SKRect(0, 0, w, h);
        if (frame.BytesPerPixel != 4) return whole;
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        var pixels = frame.GetPixelSpan();
        var row = frame.RowBytes;
        for (var y = 0; y < frame.Height; y++)
        {
            var line = pixels.Slice(y * row, frame.Width * 4);
            for (var x = 0; x < frame.Width; x++)
            {
                if (line[x * 4 + 3] >= 250) continue;       // alpha: solid enough to hide the photo
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX < 0) return whole;
        var (sx, sy) = ((float)w / frame.Width, (float)h / frame.Height);
        var box = new SKRect(MathF.Floor(minX * sx), MathF.Floor(minY * sy), MathF.Ceiling((maxX + 1) * sx), MathF.Ceiling((maxY + 1) * sy));
        return box.Width >= 8 && box.Height >= 8 ? box : whole;
    }

    private static void Draw(SKCanvas canvas, SKBitmap source, SKRect from, SKRect to)
    {
#pragma warning disable CS0618 // FilterQuality is the one spelling that works on every SkiaSharp version in use
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
#pragma warning restore CS0618
        canvas.DrawBitmap(source, from, to, paint);
    }

    /// <summary>
    /// Opens a photo the right way up (cameras record a turned shot as sideways pixels plus a note saying which way
    /// is up). A JPEG is opened smaller when a small picture is all that is needed, which is much faster.
    /// </summary>
    public static SKBitmap LoadUpright(string path, int neededLongPx)
    {
        using var codec = SKCodec.Create(path) ?? throw new InvalidDataException($"Cannot read {Path.GetFileName(path)} as a picture.");
        var full = codec.Info;
        var size = new SKSizeI(full.Width, full.Height);
        foreach (var scale in new[] { 0.125f, 0.25f, 0.5f })
        {
            var scaled = codec.GetScaledDimensions(scale);
            if (Math.Max(scaled.Width, scaled.Height) >= neededLongPx) { size = scaled; break; }
        }

        var bitmap = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw new InvalidDataException($"Cannot read {Path.GetFileName(path)}: {result}.");
        }

        var degrees = codec.EncodedOrigin switch
        {
            SKEncodedOrigin.BottomRight or SKEncodedOrigin.BottomLeft => 180,
            SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftTop => 90,
            SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightBottom => 270,
            _ => 0,
        };
        if (degrees == 0) return bitmap;
        using (bitmap) return Turned(bitmap, degrees);
    }

    /// <summary>The bitmap turned clockwise by 90, 180 or 270 degrees.</summary>
    private static SKBitmap Turned(SKBitmap source, int degrees)
    {
        var swap = degrees is 90 or 270;
        var turned = new SKBitmap(new SKImageInfo(swap ? source.Height : source.Width, swap ? source.Width : source.Height, source.ColorType, source.AlphaType));
        using var canvas = new SKCanvas(turned);
        canvas.Translate(turned.Width / 2f, turned.Height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0);
        return turned;
    }
}
