using Avalonia.Controls;
using Avalonia.Interactivity;

namespace EventPrint.App;

/// <summary>A question with two answers, each written out on its own key. Closing the window is the second answer.</summary>
public partial class AskWindow : Window
{
    public bool Answer { get; private set; }

    public AskWindow() : this("", "", "Yes", "No") { }

    public AskWindow(string question, string detail, string yes, string no)
    {
        InitializeComponent();
        Question.Text = question;
        Detail.Text = detail;
        YesButton.Content = yes;
        NoButton.Content = no;
    }

    private void Yes_Click(object? sender, RoutedEventArgs e) { Answer = true; Close(); }
    private void No_Click(object? sender, RoutedEventArgs e) { Answer = false; Close(); }

    /// <summary>Asks, and gives back true for the first answer.</summary>
    public static async Task<bool> Ask(Window owner, string question, string detail, string yes, string no)
    {
        var window = new AskWindow(question, detail, yes, no);
        await window.ShowDialog(owner);
        return window.Answer;
    }
}
