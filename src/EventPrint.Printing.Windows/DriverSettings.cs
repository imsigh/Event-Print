using System.Runtime.InteropServices;
using System.Text;

namespace EventPrint.Printing.Windows;

/// <summary>
/// A printer driver's settings, saved as the driver hands them over (Windows calls the block a DEVMODE).
///
/// Why this exists: on the DX400, borderless is not something a program can switch on. It lives in a part of the
/// settings only the driver understands, so the only way to print borderless is to send back a block in which the
/// driver itself set it. One is saved per printer, as "driver/PRINTER.devmode" in the data folder, from either:
///   * the driver's own dialog, opened with:  EventPrint --driver "PRINTER NAME"   (set borderless there, press OK)
///   * Just Print, the lab's printing app, when it is on the same PC and has already captured the printer's
///     settings: its file is copied the first time, and never changed.
/// With no saved block, prints go out with whatever is in Windows' own Printing preferences for the printer.
/// </summary>
public sealed class DriverSettings(string folder)
{
    private string PathFor(string queue) =>
        Path.Combine(folder, string.Concat(queue.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".devmode");

    /// <summary>The saved block for this printer and where it came from, or null when there is none that fits it.</summary>
    public (byte[] Bytes, string From)? Load(string queue)
    {
        if (Read(PathFor(queue), queue) is { } own) return (own, "its saved driver settings");

        // Just Print keeps its captured settings here. Read it, keep a copy, leave the original alone.
        var justPrint = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JustPrint", "devmode",
                                     Path.GetFileName(PathFor(queue)));
        if (Read(justPrint, queue) is not { } borrowed) return null;
        Save(queue, borrowed);
        return (borrowed, "the driver settings Just Print saved");
    }

    public void Save(string queue, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(PathFor(queue), bytes);
        }
        catch (Exception) { }
    }

    /// <summary>A block is only used for the printer it was made for, and only if it is whole.</summary>
    private static byte[]? Read(string path, string queue)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 220) return null;                                   // shorter than the fixed part every block has
            var device = Encoding.Unicode.GetString(bytes, 0, 64).Split('\0')[0];   // the printer's name, 32 characters at most
            var size = BitConverter.ToUInt16(bytes, 68) + BitConverter.ToUInt16(bytes, 70);   // fixed part + the driver's own part
            if (bytes.Length < size) return null;
            // Windows cuts the name to 31 characters in the block.
            var expected = queue.Length > 31 ? queue[..31] : queue;
            return string.Equals(device.Trim(), expected.Trim(), StringComparison.OrdinalIgnoreCase) ? bytes : null;
        }
        catch (Exception) { return null; }
    }

    /// <summary>
    /// Opens the driver's own settings dialog for a person to set up (borderless, paper type), starting from what
    /// is saved, and saves what they leave it as. False if they cancelled or the printer could not be opened.
    /// </summary>
    public bool Capture(string queue, out string message)
    {
        if (!OpenPrinter(queue, out var printer, IntPtr.Zero))
        {
            message = $"Windows could not open {queue}.";
            return false;
        }
        var input = IntPtr.Zero;
        var output = IntPtr.Zero;
        try
        {
            var size = DocumentProperties(IntPtr.Zero, printer, queue, IntPtr.Zero, IntPtr.Zero, 0);
            if (size <= 0) { message = $"{queue}'s driver did not answer."; return false; }
            output = Marshal.AllocHGlobal(size);
            const int outBuffer = 2, prompt = 4, inBuffer = 8;
            var flags = outBuffer | prompt;
            if (Load(queue) is { } saved && saved.Bytes.Length <= size)
            {
                input = Marshal.AllocHGlobal(size);
                Marshal.Copy(saved.Bytes, 0, input, saved.Bytes.Length);
                flags |= inBuffer;
            }
            var answer = DocumentProperties(IntPtr.Zero, printer, queue, output, input, flags);
            if (answer != 1) { message = "Nothing was changed."; return false; }     // 1 is OK; anything else is Cancel or an error
            var bytes = new byte[size];
            Marshal.Copy(output, bytes, 0, size);
            Save(queue, bytes);
            message = $"Saved the driver settings for {queue}. Prints from now on use them.";
            return true;
        }
        finally
        {
            if (input != IntPtr.Zero) Marshal.FreeHGlobal(input);
            if (output != IntPtr.Zero) Marshal.FreeHGlobal(output);
            ClosePrinter(printer);
        }
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string name, out IntPtr printer, IntPtr defaults);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr printer);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int DocumentProperties(IntPtr window, IntPtr printer, string device, IntPtr output, IntPtr input, int mode);
}
