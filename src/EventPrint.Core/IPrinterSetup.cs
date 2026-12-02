namespace EventPrint.Core;

/// <summary>
/// One thing a person can do to set a printer up, shown as a key on the Settings page. <see cref="Run"/> does it
/// and gives back a sentence (or a listing) saying what happened, which the page shows underneath.
/// </summary>
public sealed record SetupAction(string Label, string Help, Func<string> Run);

/// <summary>
/// THE SETTINGS PAGE'S OWN-SYSTEM PART. Setting a printer up is different on a Mac and on Windows, so the Settings
/// window does not know how: it asks the printing part, and shows whatever it is given.
///
/// A printing part that also implements this gets a "Printer setup" section on the Settings page:
///   * <see cref="Describe"/> is shown as a paragraph: how this printer is set up right now, and what to do if a
///     print is coming out wrong (a white border, the wrong paper type). Plain words, for the person at the event.
///   * each of <see cref="Actions"/> becomes a key. Pressing it calls Run on the main thread, so Run may open one
///     of the system's own windows (Windows' driver settings does) and what it returns is shown underneath.
///   * <see cref="UsesExtraOptions"/> says whether the "Extra printer options" box means anything on this system.
///
/// To give a system more settings, add actions here; the window needs no changes. A printing part that does not
/// implement this simply has no such section. Must never throw: say what went wrong in the returned text.
/// </summary>
public interface IPrinterSetup
{
    string Describe(string queue);
    IReadOnlyList<SetupAction> Actions(string queue);
    bool UsesExtraOptions { get; }
}
