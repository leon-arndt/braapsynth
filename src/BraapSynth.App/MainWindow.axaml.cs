using Avalonia.Controls;

namespace BraapSynth.App;

/// <summary>The window on a computer. On a phone, MainView fills the screen without it.</summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var view = new MainView(new Speaker());
        Content = view;
        Deactivated += (_, _) => view.ReleaseKeys();
        Closed += (_, _) => view.Close();
    }
}
