using SkiaSharp;

namespace EventPrint.Tests;

/// <summary>A throwaway folder, and made-up photos to put in it. No real photo is ever used in a test.</summary>
public sealed class Scratch : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "eventprint-tests", Guid.NewGuid().ToString("N"));

    public Scratch() => Directory.CreateDirectory(Root);

    public string Folder(string name)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>A photo of the given size: a colour wash with a darker disc in the middle, so a crop can be told from a squash.</summary>
    public static string Photo(string path, int width, int height, SKColor colour)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(bitmap))
        {
            using var wash = new SKPaint
            {
                Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(width, height),
                    [colour, SKColors.White], SKShaderTileMode.Clamp),
            };
            canvas.DrawRect(0, 0, width, height, wash);
            using var disc = new SKPaint { Color = new SKColor(40, 40, 60), IsAntialias = true };
            canvas.DrawCircle(width / 2f, height / 2f, Math.Min(width, height) / 4f, disc);
        }
        File.WriteAllBytes(path, PageComposer.Jpeg(bitmap, 90));
        return path;
    }

    /// <summary>A frame: see-through, with a solid band round the edge.</summary>
    public static string Frame(string path, int width, int height, SKColor colour)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            var band = Math.Min(width, height) / 10f;
            using var paint = new SKPaint { Color = colour, Style = SKPaintStyle.Stroke, StrokeWidth = band };
            canvas.DrawRect(band / 2, band / 2, width - band, height - band, paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    /// <summary>A branding band: see-through, with a solid strip along the bottom fifth.</summary>
    public static string BottomBand(string path, int width, int height, SKColor colour)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = colour };
            canvas.DrawRect(0, height * 0.8f, width, height * 0.2f, paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, recursive: true); } catch (Exception) { }
    }
}

/// <summary>Where the pictures of the windows are saved for a person to look at: the temp folder's "eventprint-shots".</summary>
public static class Pictures
{
    /// <summary>The full path for a picture called <paramref name="name"/>. The folder is made if it is not there yet.</summary>
    public static string File(string name) =>
        Path.Combine(Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "eventprint-shots")).FullName, name);
}

public static class Logos
{
    /// <summary>A logo: a solid magenta lozenge, three times as wide as it is tall, on a see-through background.</summary>
    public static string Make(string path, int width = 600, int height = 200)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = new SKColor(220, 0, 200), IsAntialias = true };
            canvas.DrawRoundRect(0, 0, width, height, height / 4f, height / 4f, paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    public static bool IsLogo(SKColor c) => c.Red > 170 && c.Blue > 150 && c.Green < 90;
}
