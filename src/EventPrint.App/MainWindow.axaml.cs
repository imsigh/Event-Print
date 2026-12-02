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
    private readonly Dictionary<string, PhotoCrop> _crops;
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
        _crops = data.LoadCrops();
        data.ClearOldOutbox();
        PhotoList.ItemsSource = _photos;

        Fill();
        OpenFolder(_s.Folder);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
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
        WatchBox.IsChecked = _s.Watching;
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
    internal void LookForNewPhotos() => Bring(_watch.Poll(DateTime.UtcNow));

    /// <summary>What the once-a-second timer does: looks for new photos, unless watching has been switched off.</summary>
    internal void Tick() { if (_s.Watching) LookForNewPhotos(); }

    /// <summary>Puts photos at the top of the list, oldest of them first so the newest ends up on top and picked. A photo already listed is just picked.</summary>
    private int Bring(IEnumerable<string> paths)
    {
        var count = 0;
        foreach (var path in paths)
        {
            var row = _photos.FirstOrDefault(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                row = Row(path);
                _photos.Insert(0, row);
                _ = LoadThumbs([row]);
                count++;
            }
            PhotoList.SelectedItem = row;
            PhotoList.ScrollIntoView(row);
        }
        return count;
    }

    // ---- watching, Refresh, and bringing a photo in by hand ----

    /// <summary>Refresh: looks in the folder once, now, whether or not it is being watched.</summary>
    internal void RefreshNow()
    {
        if (_watch.Folder is null) { Say("Choose the folder photos come from first."); return; }
        var found = Bring(_watch.TakeNow());
        Say(found == 0 ? "Nothing new in the folder." : $"{found} new photo{(found == 1 ? "" : "s")} from the folder.");
    }

    /// <summary>Brings photos in from anywhere, for printing or reprinting. They are only read, never moved or copied.</summary>
    internal int ImportPhotos(IEnumerable<string> paths)
    {
        var good = paths.Where(File.Exists).ToList();
        Bring(good);
        if (good.Count > 0) Say(good.Count == 1 ? $"Added {Path.GetFileName(good[0])}." : $"Added {good.Count} photos.");
        return good.Count;
    }

    /// <summary>Watching on: new photos appear by themselves. Off: they wait until Refresh is pressed.</summary>
    internal void SetWatching(bool on)
    {
        _s.Watching = on;
        _data.Save(_s);
        var was = _filling;
        _filling = true;
        WatchBox.IsChecked = on;
        _filling = was;
        Say(on ? "Watching the folder: new photos appear by themselves."
               : "Not watching: this photo stays on screen. Press Refresh to bring in new photos, or Watching to go back to automatic.");
    }

    private void Watch_Changed(object? sender, RoutedEventArgs e)
    {
        if (!_filling) SetWatching(WatchBox.IsChecked == true);
    }

    private void Refresh_Click(object? sender, RoutedEventArgs e) => RefreshNow();

    private async void Add_Click(object? sender, RoutedEventArgs e)
    {
        var picked = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "A photo to print or reprint",
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("Photos") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.JPG", "*.JPEG", "*.PNG"] }],
        });
        var files = picked.Select(p => p.TryGetLocalPath()).OfType<string>().ToList();
        if (ImportPhotos(files) == 0) return;

        // A new shot arriving would take this photo off the screen, so ask what should happen next.
        var keep = await AskWindow.Ask(this, "Keep watching for new photos?",
            "While the folder is watched, the next photo taken appears by itself and replaces this one on screen. If you are reprinting, you may want this one to stay put until you are done.",
            "Keep watching: new photos appear by themselves",
            "Stay on this photo: I will press Refresh for new ones");
        SetWatching(keep);
    }

    private void ShowPreview() => LastPreview = ShowPreviewAsync();

    private async Task ShowPreviewAsync()
    {
        var ticket = ++_previewTicket;
        var (row, paper, brand, crop) = (Photo, Paper, Brand, CropOf(Photo));
        // a name too long for its box can still be read in full by resting the pointer on it
        ToolTip.SetTip(PrinterBox, Queue);
        ToolTip.SetTip(PaperBox, paper?.ToString());
        EmptyText.IsVisible = row is null;
        ShowAdjustKeys();
        if (row is null || paper is null) { Preview.Source = null; return; }
        try
        {
            var bytes = await Task.Run(() => PageComposer.PreviewJpeg(row.Path, brand, paper, 1400, crop));
            if (ticket != _previewTicket) return;
            Preview.Source = new Bitmap(new MemoryStream(bytes));
        }
        catch (Exception e)
        {
            if (ticket != _previewTicket) return;
            Preview.Source = null;
            Say($"{row.Name} cannot be shown: {e.Message}", bad: true);
        }
    }

    // ---- branding and cropping: both are done in their own window, so this one stays simple ----

    /// <summary>The branding picture and where it has been put, or null when none is chosen.</summary>
    private Branding? Brand => _s.Frame is { Length: > 0 } file && File.Exists(file)
        ? new Branding(file, _s.BrandX, _s.BrandY, _s.BrandSize) : null;

    /// <summary>How the picked photo has been cropped by hand, or null for "from its middle".</summary>
    private PhotoCrop? CropOf(PhotoRow? row) => row is not null && _crops.TryGetValue(row.Path, out var crop) ? crop : null;

    private void ShowAdjustKeys()
    {
        AdjustButton.IsVisible = Brand is not null;
        CropButton.IsEnabled = Photo is not null && Paper is not null;
        CropButton.Content = CropOf(Photo) is null ? "Crop" : "Crop ✓";
    }

    /// <summary>Opens the window for placing the logo, on the picked photo (or a stand-in when none has been taken yet).</summary>
    internal async Task AdjustLogoAsync()
    {
        if (Brand is null || Paper is not { } paper) return;
        var window = new PlaceWindow(PlaceWhat.Logo, Photo?.Path ?? _data.StandInPhoto, paper, _s, CropOf(Photo));
        await window.ShowDialog(this);
        _data.Save(_s);
        ShowPreview();
    }

    /// <summary>Opens the window for choosing which part of the picked photo prints.</summary>
    internal async Task CropPhotoAsync()
    {
        if (Photo is not { } row || Paper is not { } paper) return;
        var window = new PlaceWindow(PlaceWhat.Crop, row.Path, paper, _s, CropOf(row));
        await window.ShowDialog(this);
        if (window.Crop.IsDefault) _crops.Remove(row.Path); else _crops[row.Path] = window.Crop;
        _data.Save(_crops);
        ShowPreview();
    }

    private async void Adjust_Click(object? sender, RoutedEventArgs e) => await AdjustLogoAsync();
    private async void Crop_Click(object? sender, RoutedEventArgs e) => await CropPhotoAsync();

    // ---- printing ----

    private async Task PrintAsync(PhotoRow row, int copies)
    {
        if (Paper is not { } paper) { Say("Pick a paper size first.", bad: true); return; }
        var (queue, practising, frame, crop) = (Queue, Practising, Brand, CropOf(row));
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
            var file = await Task.Run(() => PrintFile.Make(row.Path, frame, paper, _s.Dpi, kind, folder, crop));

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
        await AdjustLogoAsync();          // a newly chosen logo opens straight into the window for placing it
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
        if (file is not null) Say("Branding chosen. Press Adjust beside it to move it or change its size.");
    }
}
