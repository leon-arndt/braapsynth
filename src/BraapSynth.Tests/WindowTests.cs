using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using BraapSynth.App;

namespace BraapSynth.Tests;

/// <summary>Uses the real interface without a screen and without a sound.</summary>
public class WindowTests
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>().UseSkia().WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private static Task Run(int width, int height, Func<Window, MainView, Task> test) =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(WindowTests).Assembly).Dispatch(async () =>
        {
            var view = new MainView(new Speaker(silent: true));
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            await Wait(0.3);
            try { await test(window, view); }
            finally
            {
                view.Close();
                window.Close();
            }
            return true;
        }, CancellationToken.None);

    private static async Task Wait(double seconds)
    {
        for (int i = 0; i < seconds * 50; i++)
        {
            await Task.Delay(20);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private static T Find<T>(Visual view, string name) where T : Control =>
        view.GetVisualDescendants().OfType<T>().First(c => c.Name == name);

    private static void Click(Control button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static void Picture(Window window, string name)
    {
        // Set BRAAPSYNTH_PICTURES to a folder to look at the windows yourself.
        if (Environment.GetEnvironmentVariable("BRAAPSYNTH_PICTURES") is { Length: > 0 } folder)
            window.CaptureRenderedFrame()?.Save(Path.Combine(folder, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }

    [Fact]
    public Task Starting_and_opening_the_throttle_raises_the_speed() => Run(1120, 740, async (window, view) =>
    {
        var counter = Find<RevCounter>(view, "Counter");
        Click(Find<Button>(view, "StartButton"));
        await Wait(2);
        Assert.InRange(counter.Rpm, 1000, 1900);

        window.KeyPress(Key.W, RawInputModifiers.None, PhysicalKey.W, "w");
        await Wait(1);
        Picture(window, "desktop");
        Assert.True(counter.Rpm > 5000, $"{counter.Rpm} rpm");
        window.KeyRelease(Key.W, RawInputModifiers.None, PhysicalKey.W, "w");

        window.KeyPress(Key.E, RawInputModifiers.None, PhysicalKey.E, "e");
        await Wait(0.2);
        Assert.Equal("1", Find<TextBlock>(view, "GearText").Text);
    });

    [Fact]
    public Task Another_motorcycle_changes_the_instrument_and_the_sliders() => Run(1120, 740, async (window, view) =>
    {
        Click(Find<Button>(view, "StartButton"));
        await Wait(1);
        var list = Find<ListBox>(view, "Motorcycles");
        for (int i = 0; i < list.ItemCount; i++)
        {
            list.SelectedIndex = i;
            await Wait(0.3);
        }
        Assert.Equal(4, list.ItemCount);
        Assert.Equal(11000, Find<RevCounter>(view, "Counter").Redline);

        // Move every slider while the engine runs.
        foreach (Slider slider in Find<StackPanel>(view, "Sliders").Children.OfType<Slider>())
        {
            slider.Value = slider.Maximum;
            await Wait(0.04);
            slider.Value = slider.Minimum;
            await Wait(0.04);
        }
        Click(Find<Button>(view, "ResetButton"));
        await Wait(1);
        Assert.True(Find<RevCounter>(view, "Counter").Rpm > 500);
    });

    [Fact]
    public Task A_phone_shows_one_page_and_the_throttle_springs_back() => Run(412, 860, async (window, view) =>
    {
        Assert.True(Find<UniformGrid>(view, "Pages").IsVisible);
        Assert.False(Find<Border>(view, "TunePanel").IsVisible);
        Click(Find<Button>(view, "StartButton"));
        await Wait(1.5);

        var throttle = Find<ThrottlePad>(view, "Throttle");
        Point middle = throttle.TranslatePoint(new Point(throttle.Bounds.Width / 2, throttle.Bounds.Height * 0.3), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        await Wait(0.8);
        Picture(window, "phone-ride");
        Assert.InRange(throttle.Value, 0.6f, 0.9f);
        window.MouseUp(middle, MouseButton.Left);
        await Wait(0.1);
        Assert.Equal(0, throttle.Value);

        Click(Find<Button>(view, "TunePage"));
        await Wait(0.1);
        Picture(window, "phone-tune");
        Assert.True(Find<Border>(view, "TunePanel").IsVisible);
        Assert.False(Find<Border>(view, "RidePanel").IsVisible);
        Click(Find<Button>(view, "ChoosePage"));
        await Wait(0.1);
        Picture(window, "phone-choose");

        view.Pause();
        await Wait(3);
        Assert.InRange(Find<RevCounter>(view, "Counter").Rpm, 0, 100);
    });
}
