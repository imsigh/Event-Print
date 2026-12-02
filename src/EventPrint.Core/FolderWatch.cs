namespace EventPrint.Core;

/// <summary>
/// Watches the folder the camera software saves into. The folder is only ever read: nothing in it is moved,
/// renamed or deleted. A new photo is handed over once it has stopped growing (the camera software writes a file
/// over a moment or two, and a half-written photo must not be printed).
/// </summary>
public sealed class FolderWatch
{
    private static readonly string[] Kinds = [".jpg", ".jpeg", ".png"];
    private readonly HashSet<string> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (long Size, DateTime Since)> _settling = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How long a file must stay the same size before it is taken.</summary>
    public TimeSpan Quiet { get; init; } = TimeSpan.FromSeconds(1);

    public string? Folder { get; private set; }

    /// <summary>Starts on a folder and returns what is already in it, newest first. None of it counts as new.</summary>
    public IReadOnlyList<string> Open(string? folder, int most = 300)
    {
        Folder = folder;
        _known.Clear();
        _settling.Clear();
        var all = Photos().OrderByDescending(f => f.LastWriteTimeUtc).ToList();
        foreach (var f in all) _known.Add(f.FullName);
        return all.Take(most).Select(f => f.FullName).ToList();
    }

    /// <summary>
    /// Everything new, taken now without waiting for it to settle: for a person pressing Refresh, who can see the
    /// camera has finished. A file that is empty or still held open by the camera software is left for next time.
    /// </summary>
    public IReadOnlyList<string> TakeNow()
    {
        var ready = Photos().Where(f => !_known.Contains(f.FullName) && f.Length > 0 && CanOpen(f.FullName))
                            .OrderBy(f => f.LastWriteTimeUtc).ToList();
        foreach (var f in ready) { _known.Add(f.FullName); _settling.Remove(f.FullName); }
        return ready.Select(f => f.FullName).ToList();
    }

    /// <summary>Photos that have arrived since the last look and have finished being written, oldest first.</summary>
    public IReadOnlyList<string> Poll(DateTime nowUtc)
    {
        var ready = new List<FileInfo>();
        foreach (var f in Photos())
        {
            if (_known.Contains(f.FullName)) continue;
            if (!_settling.TryGetValue(f.FullName, out var seen) || seen.Size != f.Length)
            {
                _settling[f.FullName] = (f.Length, nowUtc);
                continue;
            }
            if (f.Length == 0 || nowUtc - seen.Since < Quiet || !CanOpen(f.FullName)) continue;
            _settling.Remove(f.FullName);
            _known.Add(f.FullName);
            ready.Add(f);
        }
        return ready.OrderBy(f => f.LastWriteTimeUtc).Select(f => f.FullName).ToList();
    }

    private IEnumerable<FileInfo> Photos()
    {
        if (Folder is not { Length: > 0 } || !Directory.Exists(Folder)) return [];
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
            return new DirectoryInfo(Folder).EnumerateFiles("*", options)
                .Where(f => !f.Name.StartsWith('.') && Kinds.Contains(f.Extension, StringComparer.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception) { return []; }
    }

    private static bool CanOpen(string path)
    {
        try { using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return true; }
        catch (Exception) { return false; }
    }
}
