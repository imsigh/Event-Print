using System.Globalization;
using System.Text;

namespace EventPrint.Core;

/// <summary>
/// Writes the file that is handed to the printer. By default a one-page PDF whose page is exactly the paper and
/// whose only content is the picture, edge to edge: macOS prints a PDF at its own size, with no scaling of its
/// own. (A plain JPEG can be sent instead, "sendAs": "jpeg" in settings.json, if a driver prefers it.)
/// </summary>
public static class PrintFile
{
    public static string Make(string photoPath, Branding? branding, PaperSize paper, int dpi, string sendAs, string folder, PhotoCrop? crop = null)
    {
        Directory.CreateDirectory(folder);
        using var page = PageComposer.Page(photoPath, branding, paper, dpi, crop);
        var jpeg = PageComposer.Jpeg(page, 96);
        var asJpeg = string.Equals(sendAs, "jpeg", StringComparison.OrdinalIgnoreCase);
        var name = $"{Path.GetFileNameWithoutExtension(photoPath)}-{DateTime.Now:HHmmss-fff}{(asJpeg ? ".jpg" : ".pdf")}";
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, asJpeg ? jpeg : Pdf(jpeg, page.Width, page.Height, paper.WidthPt, paper.HeightPt));
        return path;
    }

    /// <summary>A PDF of one page, <paramref name="widthPt"/> by <paramref name="heightPt"/>, filled by one JPEG.</summary>
    public static byte[] Pdf(byte[] jpeg, int pixelWidth, int pixelHeight, double widthPt, double heightPt)
    {
        static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var content = Encoding.ASCII.GetBytes($"q {N(widthPt)} 0 0 {N(heightPt)} 0 0 cm /Im0 Do Q\n");

        using var file = new MemoryStream();
        var offsets = new List<long>();
        void Text(string s) { var b = Encoding.ASCII.GetBytes(s); file.Write(b, 0, b.Length); }
        void Object(string head, byte[]? stream = null)
        {
            offsets.Add(file.Position);
            Text($"{offsets.Count} 0 obj\n{head}\n");
            if (stream is not null) { Text("stream\n"); file.Write(stream, 0, stream.Length); Text("\nendstream\n"); }
            Text("endobj\n");
        }

        Text("%PDF-1.4\n");
        Object("<< /Type /Catalog /Pages 2 0 R >>");
        Object("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        Object($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(widthPt)} {N(heightPt)}] /Resources << /XObject << /Im0 4 0 R >> >> /Contents 5 0 R >>");
        Object($"<< /Type /XObject /Subtype /Image /Width {pixelWidth} /Height {pixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>", jpeg);
        Object($"<< /Length {content.Length} >>", content);

        var xref = file.Position;
        Text($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Text($"{offset:0000000000} 00000 n \n");
        Text($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return file.ToArray();
    }
}
