using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using EventPrint.Core;

namespace EventPrint.App;

/// <summary>
/// The whole app is this one window. Along the top: where photos come from, the printer, the paper, the frame.
/// Down the right: every photo, newest first. In the middle: the picked photo as it will print, the number of
/// copies, and Print.
/// </summary>
public partial class MainWindow : Window
{
    private readonly AppData _data;
    private readonly IPrintSystem? _printers;
    private readonly Settings _s;
    private readonly Dictionary<string, int> _printed;
    private readonly FolderWatch _watch = new();
    private readonly ObservableCollection<PhotoRow> _photos = [];
    private readonly SemaphoreSlim _onePrintAtATime = new(1, 1);
    private readonly DispatcherTimer _timer;
    private IReadOnlyList<PaperSize> _papers = PaperSize.BuiltIn;
    private static readonly IBrush GreenLamp = new SolidColorBrush(Color.Parse("#2E8B57"));
    private static readonly IBrush RedLamp = new SolidColorBrush(Color.Parse("#C0392B"));
    private bool _filling;
    private int _previewTicket;

    /// <summary>The preview being drawn and the print being made; the tests wait on these.</summary>
    internal Task LastPreview { get; private set; } = Task.CompletedTask;
    internal Task LastPrint { get; private set; } = Task.CompletedTask;
    internal Task LastPapers { get; private set; } = Task.CompletedTask;

    public MainWindow() : this(new AppData(), Platform.PrintSystem(new AppData())) { }

    public MainWindow(AppData data, IPrintSystem? printers)
    {
        InitializeComponent();
        _data = data;
        _printers = printers;
        _s = data.LoadSettings();
        _printed = data.LoadPrinted();
        data.ClearOldOutbox();
        PhotoList.ItemsSource = _photos;

        Fill();
        OpenFolder(_s.Folder);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => LookForNewPhotos();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
    }

    // ---- what is picked ----

    private string? Queue => PrinterBox.SelectedItem as string;
    private PaperSize? Paper => PaperBox.SelectedItem as PaperSize;
    private PhotoRow? Photo => PhotoList.SelectedItem as PhotoRow;
    /// <summary>A rehearsal without paper: "practice": true in settings.json. Not on screen; nobody needs it mid-event.</summary>
    private bool Practising => _s.Practice;

    // ---- setting up ----

    private void Fill()
    {
        _filling = true;
        var queues = _printers?.Queues() ?? [];
        PrinterBox.ItemsSource = queues;
        PrinterBox.IsEnabled = queues.Count > 0;
        // The printer used last time; the first time, the DX400 if there is exactly one (Windows can list the same
        // machine twice, once over USB and once over the network, and only a person knows which is plugged in).
        // No other printer is picked without being asked for, because picking one means asking its driver questions.
        var dx400 = queues.Where(q => q.Contains("DX400", StringComparison.OrdinalIgnoreCase)).ToList();
        PrinterBox.SelectedItem = queues.FirstOrDefault(q => q == _s.Printer) ?? (dx400.Count == 1 ? dx400[0] : null);
        PrinterBox.PlaceholderText = queues.Count > 0 ? "Choose the printer…" : "No printer found";

        _s.Copies = Math.Clamp(_s.Copies, 1, 20);
        CopiesText.Text = _s.Copies.ToString();
        ShowFrameName();
        _filling = false;

        if (_printers is null) Say("This kind of computer has no printing part, so nothing can be printed from it.", bad: true);
        else if (queues.Count == 0) Say("No printer is set up on this computer yet. Add the printer in the computer's own printer settings, then reopen.", bad: true);
        else if (Queue is null) Say("Choose the printer to begin.");
        LastPapers = LoadPapersAsync();
    }

    /// <summary>
    /// Asks the picked printer what paper it offers. A driver that is not answering must not freeze the window, so
    /// the question is asked off to one side and given 20 seconds.
    /// </summary>
    private async Task LoadPapersAsync()
    {
        var queue = Queue;
        IReadOnlyList<PaperSize> fromPrinter = [];
        var answered = true;
        if (queue is not null && _printers is { } printers)
        {
            Say($"Asking {queue} what paper it offers…");
            var asking = Task.Run(() => printers.Papers(queue));
            answered = await Task.WhenAny(asking, Task.Delay(TimeSpan.FromSeconds(20))) == asking;
            if (answered) fromPrinter = await asking;
        }
        if (queue != Queue) return;      // another printer was picked meanwhile; its own answer is on the way

        _papers = fromPrinter.Count > 0 ? fromPrinter : PaperSize.BuiltIn;
        _filling = true;
        PaperBox.ItemsSource = _papers;
        PaperBox.SelectedItem = _papers.FirstOrDefault(p => p.Name == _s.Paper)
            ?? _papers.FirstOrDefault(p => p.Borderless && Math.Abs(p.ShortIn - 4) < 0.05 && Math.Abs(p.LongIn - 6) < 0.05)
            ?? _papers.FirstOrDefault(p => Math.Abs(p.ShortIn - 4) < 0.05 && Math.Abs(p.LongIn - 6) < 0.05)
            ?? _papers.FirstOrDefault();
        _filling = false;

        if (queue is not null && !answered)
            Say($"{queue} did not answer. Check it is switched on and plugged in, then pick it again.", bad: true);
        else if (queue is not null && fromPrinter.Count == 0)
            Say($"{queue} did not list its paper sizes, so the usual ones are offered. They may not match what the printer calls them.", bad: true);
        else if (queue is not null)
            Say($"Ready. Printer: {queue}.");
        ShowPreview();
    }

    /// <summary>A long name with its middle taken out, so a key stays a readable size. The whole name is in the tooltip.</summary>
    private static string Short(string name, int most = 20) =>
        name.Length <= most ? name : string.Concat(name.AsSpan(0, most / 2), "…", name.AsSpan(name.Length - (most / 2 - 1)));

    private void ShowFrameName()
    {
        var has = _s.Frame is { Length: > 0 } && File.Exists(_s.Frame);
        FrameButton.Content = has ? Short(Path.GetFileName(_s.Frame)!) : "None · choose…";
        ToolTip.SetTip(FrameButton, has ? _s.Frame : null);
        FrameClear.IsVisible = has;
    }

    private void Save()
    {
        if (_filling) return;
        _s.Printer = Queue;
        _s.Paper = Paper?.Name;
        _data.Save(_s);
    }

    private void Say(string text, bool bad = false)
    {
        StatusText.Text = text;
        StatusText.FontWeight = bad ? FontWeight.SemiBold : FontWeight.Normal;
        StatusLamp.Fill = bad ? RedLamp : GreenLamp;
    }

    // ---- photos ----

    internal void OpenFolder(string? folder)
    {
        _photos.Clear();
        var has = folder is { Length: > 0 } && Directory.Exists(folder);
        FolderButton.Content = has ? Short(Path.GetFileName(folder!.TrimEnd('/', '\\'))) : "Choose folder…";
        ToolTip.SetTip(FolderButton, has ? folder : null);
        var existing = _watch.Open(has ? folder : null);
        foreach (var path in existing) _photos.Add(Row(path));
        _ = LoadThumbs(_photos.ToList());
        PhotoList.SelectedItem = _photos.FirstOrDefault();
        if (_photos.Count == 0) ShowPreview();
    }

    private PhotoRow Row(string path) => new(path) { Printed = _printed.GetValueOrDefault(path) };

    private async Task LoadThumbs(IReadOnlyList<PhotoRow> rows)
    {
        foreach (var row in rows)
        {
            try
            {
                var bytes = await Task.Run(() => PageComposer.ThumbJpeg(row.Path));
                row.Thumb = new Bitmap(new MemoryStream(bytes));
            }
            catch (Exception) { /* a file that is not a picture after all simply has no thumbnail */ }
        }
    }

    /// <summary>Once a second: anything new in the folder goes to the top of the list and is picked. Nothing prints until Print is pressed.</summary>
    internal void LookForNewPhotos()
    {
        foreach (var path in _watch.Poll(DateTime.UtcNow))
        {
            var row = Row(path);
            _photos.Insert(0, row);
            _ = LoadThumbs([row]);
            PhotoList.SelectedItem = row;
            PhotoList.ScrollIntoView(row);
        }
    }

    private void ShowPreview() => LastPreview = ShowPreviewAsync();

    private async Task ShowPreviewAsync()
    {
        var ticket = ++_previewTicket;
        var (row, paper, brand) = (Photo, Paper, Brand);
        // a name too long for its box can still be read in full by resting the pointer on it
        ToolTip.SetTip(PrinterBox, Queue);
        ToolTip.SetTip(PaperBox, paper?.ToString());
        EmptyText.IsVisible = row is null;
        if (row is null || paper is null) { Preview.Source = null; _brandPlace = null; ShowLogoTools(); return; }
        try
        {
            var (bytes, place) = await Task.Run(() => PageComposer.Preview(row.Path, brand, paper));
            if (ticket != _previewTicket) return;
            Preview.Source = new Bitmap(new MemoryStream(bytes));
            _brandPlace = place;
            ShowLogoTools();
        }
        catch (Exception e)
        {
            if (ticket != _previewTicket) return;
            Preview.Source = null;
            _brandPlace = null;
            Say($"{row.Name} cannot be shown: {e.Message}", bad: true);
        }
    }

    // ---- the logo: moved by dragging it on the photo, sized with its two keys ----

    /// <summary>The branding picture and where it has been put, or null when none is chosen.</summary>
    private Branding? Brand => _s.Frame is { Length: > 0 } file && File.Exists(file)
        ? new Branding(file, _s.BrandX, _s.BrandY, _s.BrandSize) : null;

    /// <summary>Where the branding is on the preview just shown; null when there is none.</summary>
    private BrandingPlace? _brandPlace;
    private (double X, double Y)? _grip;       // while dragging: how far the pointer is from the logo's middle

    private void ShowLogoTools()
    {
        LogoTools.IsVisible = Brand is not null && Photo is not null;
        LogoReset.IsEnabled = Brand?.Placed == true;
    }

    /// <summary>Puts the middle of the logo at this point on the print (fractions across and down), keeping it on the sheet.</summary>
    internal void MoveLogoTo(double x, double y)
    {
        if (Brand is null) return;
        _s.BrandSize ??= _brandPlace?.Size ?? Branding.DefaultSize;
        _s.BrandX = Math.Clamp(x, 0, 1);
        _s.BrandY = Math.Clamp(y, 0, 1);
        ShowPreview();
    }

    /// <summary>Makes the logo bigger or smaller by a tenth. A frame filling the sheet becomes a logo in the middle of it.</summary>
    internal void ResizeLogo(double times)
    {
        if (Brand is null) return;
        var now = _s.BrandSize ?? _brandPlace?.Size ?? Branding.DefaultSize;
        _s.BrandSize = Math.Clamp(now * times, Branding.SmallestSize, Branding.BiggestSize);
        // keep it where it is while it changes size
        if (_brandPlace is { Movable: true } place) { _s.BrandX ??= place.CentreX; _s.BrandY ??= place.CentreY; }
        _data.Save(_s);
        ShowPreview();
    }

    private void LogoSmaller_Click(object? sender, RoutedEventArgs e) => ResizeLogo(1 / 1.1);
    private void LogoBigger_Click(object? sender, RoutedEventArgs e) => ResizeLogo(1.1);

    private void LogoReset_Click(object? sender, RoutedEventArgs e)
    {
        (_s.BrandX, _s.BrandY, _s.BrandSize) = (null, null, null);
        _data.Save(_s);
        ShowPreview();
        Say("The branding is back where it goes by itself.");
    }

    /// <summary>Where the pointer is on the print, as fractions across and down; null when the preview is not showing.</summary>
    private (double X, double Y)? OnPrint(Avalonia.Input.PointerEventArgs e)
    {
        if (Preview.Bounds.Width < 1 || Preview.Bounds.Height < 1) return null;
        var at = e.GetPosition(Preview);
        return (at.X / Preview.Bounds.Width, at.Y / Preview.Bounds.Height);
    }

    private void Preview_Pressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (_brandPlace is not { Movable: true } place || OnPrint(e) is not { } at || !place.Contains(at.X, at.Y)) return;
        _grip = (at.X - place.CentreX, at.Y - place.CentreY);
        e.Pointer.Capture(Preview);
        e.Handled = true;
    }

    private void Preview_Moved(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (OnPrint(e) is not { } at) return;
        if (_grip is { } grip) { MoveLogoTo(at.X - grip.X, at.Y - grip.Y); return; }
        // the hand shows what can be picked up
        var over = _brandPlace is { Movable: true } place && place.Contains(at.X, at.Y);
        Preview.Cursor = over ? MoveCursor : null;
    }

    private void Preview_Released(object? sender, Avalonia.Input.PointerReleasedEventArgs e)
    {
        if (_grip is null) return;
        _grip = null;
        e.Pointer.Capture(null);
        _data.Save(_s);
    }

    private static readonly Avalonia.Input.Cursor MoveCursor = new(Avalonia.Input.StandardCursorType.SizeAll);

    // ---- printing ----

    private async Task PrintAsync(PhotoRow row, int copies)
    {
        if (Paper is not { } paper) { Say("Pick a paper size first.", bad: true); return; }
        var (queue, practising, frame) = (Queue, Practising, Brand);
        if (!practising && (queue is null || _printers is null))
        {
            Say(_printers is null ? "This kind of computer has no printing part, so nothing can be printed from it."
                                  : "Choose the printer first.", bad: true);
            return;
        }
        var what = $"{copies} × {paper.Label} of {row.Name}";

        await _onePrintAtATime.WaitAsync();   // prints go in the order they were asked for
        try
        {
            Say($"Making {what}…");
            var folder = practising ? _data.PracticeFolder : _data.Outbox;
            var kind = _s.SendAs is { Length: > 0 } asked ? asked : _printers?.FileKind ?? "pdf";
            var file = await Task.Run(() => PrintFile.Make(row.Path, frame, paper, _s.Dpi, kind, folder));

            if (practising)
            {
                Say($"Practice: {what} would have printed. Saved as {file}");
                return;
            }

            var result = await Task.Run(() => _printers!.Send(queue!, paper, file, copies, _s.ExtraOptions));
            if (!result.Ok)
            {
                Say($"NOT PRINTED: {what}. The printer said: {result.Message}", bad: true);
                return;
            }
            row.Printed += copies;
            _printed[row.Path] = row.Printed;
            _data.Save(_printed);
            Say($"Sent {what} to {queue}. {result.Message}".TrimEnd());
        }
        catch (Exception e)
        {
            Say($"NOT PRINTED: {what}. {e.Message}", bad: true);
        }
        finally
        {
            _onePrintAtATime.Release();
        }
    }

    // ---- the controls ----

    private void Print_Click(object? sender, RoutedEventArgs e)
    {
        if (Photo is not { } row) { Say("Pick a photo first."); return; }
        LastPrint = PrintAsync(row, _s.Copies);
    }

    private void Fewer_Click(object? sender, RoutedEventArgs e) => SetCopies(_s.Copies - 1);
    private void More_Click(object? sender, RoutedEventArgs e) => SetCopies(_s.Copies + 1);

    private void SetCopies(int copies)
    {
        _s.Copies = Math.Clamp(copies, 1, 20);
        CopiesText.Text = _s.Copies.ToString();
        Save();
    }

    private void Photo_Changed(object? sender, SelectionChangedEventArgs e) => ShowPreview();

    private void Printer_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_filling) return;
        Save();
        LastPapers = LoadPapersAsync();
    }

    private void Paper_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_filling) return;
        Save();
        ShowPreview();
    }


    private async void Folder_Click(object? sender, RoutedEventArgs e)
    {
        var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "The folder your camera software saves photos into",
        });
        if (picked.Count == 0 || picked[0].TryGetLocalPath() is not { } folder) return;
        _s.Folder = folder;
        _data.Save(_s);
        OpenFolder(folder);
        Say(_photos.Count == 0 ? "Watching that folder. New photos will appear as they are taken."
                               : $"Watching that folder. {_photos.Count} photo{(_photos.Count == 1 ? " is" : "s are")} already in it.");
    }

    private async void Frame_Click(object? sender, RoutedEventArgs e)
    {
        var picked = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "The branding for every print: a logo, or a frame the shape of the print (PNG)",
            FileTypeFilter = [new FilePickerFileType("PNG picture") { Patterns = ["*.png"] }],
        });
        if (picked.Count == 0 || picked[0].TryGetLocalPath() is not { } file) return;
        SetFrame(file);
    }

    private void FrameClear_Click(object? sender, RoutedEventArgs e) => SetFrame(null);

    /// <summary>The things that are rarely changed, and the printer's own setup, in their own window.</summary>
    private async void Settings_Click(object? sender, RoutedEventArgs e)
    {
        await new SettingsWindow(_data, _s, _printers, Queue).ShowDialog(this);
        Say(Practising ? "Practice is on (Settings): Print makes the file and sends nothing." : "Ready.");
    }

    internal void SetFrame(string? file)
    {
        _s.Frame = file;
        (_s.BrandX, _s.BrandY, _s.BrandSize) = (null, null, null);      // a new picture starts where it goes by itself
        _data.Save(_s);
        ShowFrameName();
        ShowPreview();
        if (file is not null) Say("Branding chosen. A logo can be dragged on the photo to move it; − and + beside LOGO change its size.");
    }
}
