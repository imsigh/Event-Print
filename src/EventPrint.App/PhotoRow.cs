using System.ComponentModel;
using Avalonia.Media.Imaging;

namespace EventPrint.App;

/// <summary>One photo in the list down the side: its small picture, its name, and how many have been printed.</summary>
public sealed class PhotoRow(string path) : INotifyPropertyChanged
{
    private Bitmap? _thumb;
    private int _printed;

    public string Path { get; } = path;
    public string Name { get; } = System.IO.Path.GetFileName(path);

    public Bitmap? Thumb
    {
        get => _thumb;
        set { _thumb = value; Changed(nameof(Thumb)); }
    }

    public int Printed
    {
        get => _printed;
        set { _printed = value; Changed(nameof(Printed)); Changed(nameof(PrintedText)); Changed(nameof(WasPrinted)); }
    }

    public bool WasPrinted => _printed > 0;
    public string PrintedText => _printed == 0 ? "" : $"printed {_printed}";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
