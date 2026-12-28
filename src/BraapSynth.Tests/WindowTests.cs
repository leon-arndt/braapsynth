using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using BraapSynth.App;
using BraapSynth.Tools;

namespace BraapSynth.Tests;

/// <summary>Uses the real interface without a screen and without a sound.</summary>
public class WindowTests
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>().UseSkia().WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private static Task Run(int width, int height, Func<Window, MainView, Task> test) =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(WindowTests).Assembly).Dispatch(async () =>
        {
            // An empty folder, so that the tests never touch the engines of the user.
            string folder = Path.Combine(Path.GetTempPath(), "braapsynth-test-" + Guid.NewGuid());
            var view = new MainView(new Speaker(silent: true), new EngineLibrary(folder));
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            await Wait(0.3);
            try { await test(window, view); }
            finally
            {
                view.Close();
                window.Close();
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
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
    public Task Starting_and_opening_the_throttle_raises_the_speed() => Run(1280, 860, async (window, view) =>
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
    public Task Another_engine_changes_the_instrument_and_the_sliders() => Run(1280, 860, async (window, view) =>
    {
        Click(Find<Button>(view, "StartButton"));
        await Wait(1);
        var list = Find<ListBox>(view, "EngineList");
        for (int i = 0; i < list.ItemCount; i++)
        {
            list.SelectedIndex = i;
            await Wait(0.6);
            EnginePreset preset = PresetFile.Load(PresetFile.Names()[i]);
            Assert.Equal(preset.redlineRpm, Find<RevCounter>(view, "Counter").Redline);
            Assert.Equal(preset.name, Find<EngineView>(view, "Inside").Preset!.name);
            Picture(window, "engine-" + PresetFile.Names()[i]);
        }
        Assert.Equal(PresetFile.Names().Length, list.ItemCount);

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

    private static void Choose(Visual view, string item) =>
        ((MainView)view).FindControl<MenuItem>(item)!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    [Fact]
    public Task The_picture_turns_with_the_engine_and_stops_with_it() => Run(1280, 860, async (window, view) =>
    {
        var inside = Find<EngineView>(view, "Inside");
        double before = inside.Angle;
        await Wait(0.3);
        Assert.Equal(before, inside.Angle);
        Assert.False(inside.Firing);

        Click(Find<Button>(view, "StartButton"));
        await Wait(1.5);
        before = inside.Angle;
        await Wait(0.2);
        Assert.NotEqual(before, inside.Angle);
        Assert.True(inside.Firing);
    });

    [Fact]
    public Task An_imported_engine_can_be_chosen_and_removed() => Run(1280, 860, async (window, view) =>
    {
        var list = Find<ListBox>(view, "EngineList");
        int before = list.ItemCount;
        EnginePreset mine = PresetFile.Load("harley-shovelhead");
        mine.name = "My Own V2";
        view.ImportText(PresetFile.ToJson(mine));
        await Wait(0.2);
        Assert.Equal(before + 1, list.ItemCount);
        Assert.Equal("My Own V2", Find<EngineView>(view, "Inside").Preset!.name);
        Assert.True(view.FindControl<MenuItem>("RemoveItem")!.IsEnabled);

        // A broken file changes nothing.
        Assert.Throws<InvalidDataException>(() => view.ImportText("""{ "boreMm": -5 }"""));
        Assert.Equal(before + 1, list.ItemCount);

        Choose(view, "RemoveItem");
        await Wait(0.2);
        Assert.Equal(before, list.ItemCount);
        Assert.False(view.FindControl<MenuItem>("RemoveItem")!.IsEnabled);
    });

    [Fact]
    public Task The_menu_opens_the_cards_and_escape_closes_them() => Run(1280, 860, async (window, view) =>
    {
        var card = Find<Border>(view, "Card");
        Choose(view, "AboutItem");
        await Wait(0.2);
        Picture(window, "about");
        string about = card.GetVisualDescendants().OfType<SelectableTextBlock>().First().Text!;
        Assert.Contains("Leon Arndt", about);
        Assert.Contains("Permission is hereby granted", about);

        // While a card is open, the keys don't move the motorcycle.
        window.KeyPress(Key.W, RawInputModifiers.None, PhysicalKey.W, "w");
        Assert.Equal(0, Find<ThrottlePad>(view, "Throttle").Value);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.False(card.IsVisible);

        Choose(view, "PowerItem");
        await Wait(0.1);
        PowerCurve curve = card.GetVisualDescendants().OfType<PowerCurve>().First();
        for (int i = 0; i < 100 && curve.Points.Length == 0; i++) await Wait(0.1);
        await Wait(0.2);
        Picture(window, "power");
        Assert.Equal(16, curve.Points.Length);
    });

    [Fact]
    public Task The_menu_works_with_the_mouse_and_the_keyboard() => Run(1280, 860, async (window, view) =>
    {
        var menu = Find<Menu>(view, "AppMenu");
        var file = (MenuItem)menu.Items[0]!;
        Point place = file.TranslatePoint(new Point(10, 10), window)!.Value;
        window.MouseDown(place, MouseButton.Left);
        window.MouseUp(place, MouseButton.Left);
        await Wait(0.3);
        Picture(window, "menu");
        Assert.True(menu.IsOpen);

        // The arrows belong to the menu now, and must not brake or open the throttle.
        window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
        Assert.Equal(0, Find<ThrottlePad>(view, "Throttle").Value);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        await Wait(0.2);
        Assert.False(menu.IsOpen);
        Assert.False(Find<EngineView>(view, "Inside").Firing);
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        await Wait(0.2);
        Assert.True(Find<EngineView>(view, "Inside").Firing);
    });

    [Fact]
    public Task The_spectrogram_finds_the_right_tone() => Run(1280, 860, async (window, view) =>
    {
        var live = new LiveEngine(PresetFile.Load("honda-clr125"), Speaker.SampleRate);
        for (int i = 0; i < live.Wave.Length; i++) live.Wave[i] = 0.5f * MathF.Sin(2 * MathF.PI * 1000 * i / Speaker.SampleRate);
        var tones = new SpectrogramView { Engine = live };
        tones.Advance();
        Assert.InRange(tones.LoudestHz, 950, 1050);
        await Wait(0.1);
    });
}
