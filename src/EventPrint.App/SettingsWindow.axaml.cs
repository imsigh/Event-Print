using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using EventPrint.Core;

namespace EventPrint.App;

/// <summary>
/// The Settings page: the things set once and rarely touched. Its first section is the printer's setup, which is
/// different on a Mac and on Windows, so it is filled in from the printing part (<see cref="IPrinterSetup"/>):
/// a paragraph, and a key for each thing that can be done. This window knows nothing about either system.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly AppData _data;
    private readonly Settings _s;
    private readonly bool _ready;

    public SettingsWindow() : this(new AppData(), new Settings(), null, null) { }

    public SettingsWindow(AppData data, Settings settings, IPrintSystem? printers, string? queue)
    {
        InitializeComponent();
        _data = data;
        _s = settings;

        var setup = printers as IPrinterSetup;
        PrinterName.Text = queue ?? "No printer chosen";
        SetupText.Text = queue is null ? "Choose the printer on the main window first. Its setup then appears here."
                       : setup is null ? "This printer needs no setting up here."
                       : setup.Describe(queue);
        if (queue is not null && setup is not null)
        {
            foreach (var action in setup.Actions(queue))
            {
                var key = new Button { Content = action.Label, Margin = new Thickness(0, 0, 14, 8) };
                key.Classes.Add("key");
                ToolTip.SetTip(key, action.Help);
                key.Click += (_, _) =>
                {
                    string said;
                    try { said = action.Run(); }
                    catch (Exception e) { said = $"That did not work: {e.Message}"; }
                    ResultText.Text = said;
                    ResultWell.IsVisible = said.Length > 0;
                    SetupText.Text = setup.Describe(queue);       // what it did may have changed how the printer is set up
                };
                SetupActions.Children.Add(key);
            }
        }

        ExtraSection.IsVisible = setup?.UsesExtraOptions == true;
        ExtraBox.Text = string.Join(Environment.NewLine, _s.ExtraOptions);
        PracticeBox.IsChecked = _s.Practice;
        FolderText.Text = data.Root;
        _ready = true;
    }

    private void Practice_Changed(object? sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _s.Practice = PracticeBox.IsChecked == true;
        _data.Save(_s);
    }

    private void Extra_Changed(object? sender, RoutedEventArgs e) => SaveExtra();

    private void SaveExtra()
    {
        if (!_ready) return;
        _s.ExtraOptions = (ExtraBox.Text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        _data.Save(_s);
    }

    private void Folder_Click(object? sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(_data.Root) { UseShellExecute = true }); }
        catch (Exception) { }
    }

    private void Close_Click(object? sender, RoutedEventArgs e)
    {
        SaveExtra();
        Close();
    }
}
