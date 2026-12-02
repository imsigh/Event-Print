using System.Text.Json;

namespace EventPrint.Core;

/// <summary>What the app remembers between runs. Kept as settings.json in the data folder; safe to edit by hand.</summary>
public sealed class Settings
{
    public string? Folder { get; set; }
    public string? Printer { get; set; }
    public string? Paper { get; set; }
    public string? Frame { get; set; }

    /// <summary>Where the logo was put and how big it was made (see Branding); all empty means where it goes by itself.</summary>
    public double? BrandX { get; set; }
    public double? BrandY { get; set; }
    public double? BrandSize { get; set; }
    public bool Practice { get; set; }
    public int Copies { get; set; } = 1;

    /// <summary>True (the usual): new photos in the folder appear by themselves. False: they wait for Refresh.</summary>
    public bool Watching { get; set; } = true;

    /// <summary>Dots per inch the page is made at.</summary>
    public int Dpi { get; set; } = 300;

    /// <summary>Leave empty to hand the printer the kind of file its printing part asks for; "pdf" or "jpeg" overrides that.</summary>
    public string? SendAs { get; set; }

    /// <summary>Extra driver options added to every print, each as "Name=Value" (the "-o" options of the lp command).</summary>
    public List<string> ExtraOptions { get; set; } = [];
}

/// <summary>The app's own folder: settings, the count of what has been printed, and the files made for the printer.</summary>
public sealed class AppData
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public string Root { get; }
    public string Outbox => Path.Combine(Root, "outbox");
    public string PracticeFolder => Path.Combine(Root, "practice");

    public AppData(string? root = null)
    {
        Root = root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EventPrint");
        Directory.CreateDirectory(Root);
    }

    public Settings LoadSettings() => Read<Settings>("settings.json") ?? new Settings();
    public void Save(Settings settings) => Write("settings.json", settings);

    /// <summary>How many copies of each photo have gone to the printer, by the photo's path.</summary>
    public Dictionary<string, int> LoadPrinted() => Read<Dictionary<string, int>>("printed.json") ?? [];
    public void Save(Dictionary<string, int> printed) => Write("printed.json", printed);

    /// <summary>How each photo was cropped by hand, by the photo's path. A photo not in here prints from its middle.</summary>
    public Dictionary<string, PhotoCrop> LoadCrops() => Read<Dictionary<string, PhotoCrop>>("crops.json") ?? [];
    public void Save(Dictionary<string, PhotoCrop> crops) => Write("crops.json", crops);

    /// <summary>A plain stand-in photo for placing the logo before any photo has been taken.</summary>
    public string StandInPhoto => PageComposer.StandIn(Path.Combine(Root, "stand-in.jpg"));

    /// <summary>Files made for the printer are only needed until they have printed; yesterday's are cleared out.</summary>
    public void ClearOldOutbox()
    {
        try
        {
            if (!Directory.Exists(Outbox)) return;
            foreach (var f in new DirectoryInfo(Outbox).EnumerateFiles())
                if (f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)) f.Delete();
        }
        catch (Exception) { }
    }

    private T? Read<T>(string name) where T : class
    {
        try
        {
            var path = Path.Combine(Root, name);
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) : null;
        }
        catch (Exception) { return null; }
    }

    private void Write<T>(string name, T value)
    {
        try { File.WriteAllText(Path.Combine(Root, name), JsonSerializer.Serialize(value, Json)); }
        catch (Exception) { }
    }
}
