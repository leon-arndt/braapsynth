using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace BraapSynth.App;

public partial class App : Application
{
    /// <summary>The screen on a phone. Not used on a computer.</summary>
    public MainView? View { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        else if (ApplicationLifetime is IActivityApplicationLifetime android)
            android.MainViewFactory = () => View = new MainView(new Speaker());
        base.OnFrameworkInitializationCompleted();
    }
}
