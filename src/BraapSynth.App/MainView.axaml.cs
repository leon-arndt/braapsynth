using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using BraapSynth.Tools;

namespace BraapSynth.App;

/// <summary>Everything you see. A wide window shows all panels, a phone shows one page at a time.</summary>
public partial class MainView : UserControl
{
    private readonly Speaker speaker;
    private readonly EngineLibrary library;
    private readonly LiveEngine live;
    private readonly DispatcherTimer timer;
    private EngineLibrary.Entry chosen;
    private EnginePreset preset;
    private bool brakeKey;
    private long lastTick;

    // For the preview in code editors
    public MainView() : this(new Speaker(silent: true)) { }

    /// <param name="library">Tests use a folder of their own. Normally the engines of the user.</param>
    public MainView(Speaker speaker, EngineLibrary? library = null)
    {
        InitializeComponent();
        this.speaker = speaker;
        this.library = library ?? new EngineLibrary();
        List<EngineLibrary.Entry> engines = this.library.All();
        chosen = engines[0];
        preset = Copy(chosen.Preset);
        live = new LiveEngine(preset, Speaker.SampleRate);
        Wave.Engine = live;
        Tones.Engine = live;

        foreach (EngineLibrary.Entry entry in engines) AddToList(entry);
        EngineList.SelectedIndex = 0;
        EngineList.SelectionChanged += (_, _) =>
        {
            if (EngineList.SelectedItem is ListBoxItem { Tag: EngineLibrary.Entry entry }) Choose(entry);
        };

        StartButton.Click += (_, _) => StartOrStop();
        UpButton.Click += (_, _) => Shift(1);
        DownButton.Click += (_, _) => Shift(-1);
        ResetButton.Click += (_, _) => Choose(chosen, keepRunning: true);
        ExportButton.Click += async (_, _) => await Export();
        HoldBox.IsCheckedChanged += (_, _) =>
        {
            Throttle.Hold = HoldBox.IsChecked == true;
            if (!Throttle.Hold) Throttle.Set(0);
        };
        VolumeSlider.ValueChanged += (_, _) => live.Volume = (float)VolumeSlider.Value;

        ImportItem.Click += async (_, _) => await Import();
        ExportItem.Click += async (_, _) => await Export();
        RemoveItem.Click += (_, _) => RemoveImported();
        WavItem.Click += async (_, _) => await SaveWav();
        ExitItem.Click += (_, _) => (TopLevel.GetTopLevel(this) as Window)?.Close();
        StartItem.Click += (_, _) => StartOrStop();
        UpItem.Click += (_, _) => Shift(1);
        DownItem.Click += (_, _) => Shift(-1);
        PowerItem.Click += async (_, _) => await ShowPower();
        ResetItem.Click += (_, _) => Choose(chosen, keepRunning: true);
        SourcesItem.Click += (_, _) => ShowText(preset.name, preset.sources == "" ? "This engine file doesn't say." : preset.sources);
        KeysItem.Click += (_, _) => ShowText("Keys", KeyHelp);
        AboutItem.Click += (_, _) => ShowAbout();
        CardClose.Click += (_, _) => Card.IsVisible = false;

        ChoosePage.Click += (_, _) => ShowPage(ChoosePanel);
        RidePage.Click += (_, _) => ShowPage(RidePanel);
        TunePage.Click += (_, _) => ShowPage(TunePanel);
        SizeChanged += (_, _) => FitToScreen();

        ShowPreset();
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => Tick());
        timer.Stop();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Catch the keys before any button or list can use them.
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
            top.AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
            // A phone has no window to close.
            ExitItem.IsVisible = ExitLine.IsVisible = top is Window;
            // A phone has no window to close and usually no keyboard.
            if (top is not Window)
                foreach (var item in new[] { ImportItem, ExportItem, StartItem, UpItem, DownItem, PowerItem }) item.InputGesture = null;
        }
        StartSound();
    }

    /// <summary>Stops the engine and releases the loudspeakers.</summary>
    public void Close()
    {
        timer.Stop();
        speaker.Dispose();
    }

    /// <summary>Call this when the app goes to the background, so that the engine doesn't keep running.</summary>
    public void Pause()
    {
        brakeKey = false;
        Throttle.Set(0);
        if (live.Running) StartOrStop();
    }

    /// <summary>Lets go of all keys, for example when another window comes to the front.</summary>
    public void ReleaseKeys()
    {
        brakeKey = false;
        if (!Throttle.Hold) Throttle.Set(0);
    }

    /// <summary>One decimal for small numbers, none for big ones, so that they also fit on a phone.</summary>
    private static string Short(double value) => Math.Max(0, value).ToString(value < 9.95 ? "0.0" : "0");

    private bool IsNarrow => Bounds.Width < 900;

    private void FitToScreen()
    {
        Pages.IsVisible = IsNarrow;
        AppMenu.Classes.Set("touch", IsNarrow);
        Throttle.Width = IsNarrow ? 80 : 60;
        Grid.SetColumnSpan(Inside, IsNarrow ? 2 : 1);
        Grid.SetRowSpan(Inside, IsNarrow ? 1 : 2);
        Grid.SetRow(Instruments, IsNarrow ? 1 : 0);
        Grid.SetRowSpan(Instruments, IsNarrow ? 1 : 2);
        Grid.SetColumn(Instruments, IsNarrow ? 0 : 1);
        Grid.SetColumnSpan(Instruments, IsNarrow ? 2 : 1);
        Instruments.ColumnDefinitions = new ColumnDefinitions(IsNarrow ? "*,*" : "*");
        Instruments.RowDefinitions = new RowDefinitions(IsNarrow ? "170" : "*,Auto");
        Grid.SetRow(Numbers, IsNarrow ? 0 : 1);
        Grid.SetColumn(Numbers, IsNarrow ? 1 : 0);
        Layout.ColumnDefinitions = new ColumnDefinitions(IsNarrow ? "0,*,0" : "240,*,260");
        Layout.RowDefinitions = new RowDefinitions(IsNarrow ? "*,120" : "*,170");
        Layout.ColumnSpacing = IsNarrow ? 0 : 16;
        Layout.Margin = new(IsNarrow ? 12 : 16);
        WavePart.IsVisible = !IsNarrow;
        SeeLayout.ColumnDefinitions = new ColumnDefinitions(IsNarrow ? "0,*,130" : "*,*,200");
        SeeLayout.ColumnSpacing = IsNarrow ? 8 : 20;
        Grid.SetColumn(ChoosePanel, IsNarrow ? 1 : 0);
        Grid.SetColumn(TunePanel, IsNarrow ? 1 : 2);
        ShowPage(RidePanel);
    }

    private void ShowPage(Control page)
    {
        foreach (var (panel, button) in new[] { (ChoosePanel, ChoosePage), (RidePanel, RidePage), (TunePanel, TunePage) })
        {
            panel.IsVisible = !IsNarrow || panel == page;
            button.Classes.Set("chosen", panel == page);
        }
    }

    private void StartSound()
    {
        try
        {
            speaker.Start(live);
        }
        catch (Exception problem)
        {
            ShowText("No sound", problem.Message);
        }
        timer.Start();
    }

    private void AddToList(EngineLibrary.Entry entry)
    {
        string cylinders = entry.Preset.cylinders.Length == 1 ? "1 cylinder" : $"{entry.Preset.cylinders.Length} cylinders";
        string imported = entry.Imported ? ", imported" : "";
        var lines = new StackPanel { Margin = new(0, 4) };
        lines.Children.Add(new TextBlock { Text = entry.Preset.name, TextWrapping = TextWrapping.Wrap });
        lines.Children.Add(new TextBlock { Text = $"{entry.Preset.DisplacementCc():0} cc, {cylinders}{imported}", Classes = { "label" } });
        EngineList.Items.Add(new ListBoxItem { Content = lines, Tag = entry, Focusable = false });
    }

    private void Choose(EngineLibrary.Entry entry, bool keepRunning = false)
    {
        chosen = entry;
        preset = Copy(entry.Preset);
        live.Use(preset, keepRunning);
        ShowPreset();
        if (IsNarrow && !keepRunning) ShowPage(RidePanel);
    }

    /// <summary>The sliders change the copy, so that Reset can bring back the original.</summary>
    private static EnginePreset Copy(EnginePreset original) => PresetFile.Parse(PresetFile.ToJson(original), original.name);

    private void ShowPreset()
    {
        Description.Text = preset.description;
        Counter.Redline = preset.redlineRpm;
        Counter.Limiter = preset.limiterRpm;
        Inside.Preset = preset;
        RemoveItem.IsEnabled = chosen.Imported;
        Message.Text = "";

        Sliders.Children.Clear();
        AddSlider("Exhaust", 0, 2, preset.exhaustVolume, v => preset.exhaustVolume = v);
        AddSlider("Intake", 0, 3, preset.intakeVolume, v => preset.intakeVolume = v);
        AddSlider("Metal", 0, 6, preset.mechanicalVolume, v => preset.mechanicalVolume = v);
        AddSlider("Hiss", 0, 4, preset.gasNoise, v => preset.gasNoise = v);
        AddSlider("Uneven bangs", 0, 1, preset.unevenness, v => preset.unevenness = v);
        AddSlider("Pops", 0, 1, preset.pops, v => preset.pops = v);
        // These change the pipes themselves, so the engine must be built again.
        AddSlider("Muffler size", 25, 200, preset.mufflerMm, v => preset.mufflerMm = v, rebuild: true);
        AddSlider("Muffler damping", 0, 1, preset.mufflerDamping, v => preset.mufflerDamping = v, rebuild: true);
        AddSlider("Tail pipe width", 12, 80, preset.tailMm, v => preset.tailMm = v, rebuild: true);
        AddSlider("Metal pitch", 600, 4000, preset.mechanicalPitch, v => preset.mechanicalPitch = v, rebuild: true);
    }

    private void AddSlider(string title, double lowest, double highest, double value, Action<float> set, bool rebuild = false)
    {
        var slider = new Slider { Minimum = lowest, Maximum = highest, Value = value, Focusable = false, Margin = new(0, -8, 0, -4) };
        Avalonia.Automation.AutomationProperties.SetName(slider, title);
        slider.ValueChanged += (_, change) =>
        {
            set((float)change.NewValue);
            if (rebuild) live.Use(preset, keepRunning: true);
        };
        Sliders.Children.Add(new TextBlock { Text = title, Classes = { "label" } });
        Sliders.Children.Add(slider);
    }

    private static readonly FilePickerFileType EngineFile = new("BraapSynth engine")
    {
        Patterns = ["*.json"], MimeTypes = ["application/json", "text/plain"], AppleUniformTypeIdentifiers = ["public.json"],
    };

    /// <summary>Adds engine files from other people. Every file is checked first.</summary>
    private async Task Import()
    {
        var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import engine", AllowMultiple = true, FileTypeFilter = [EngineFile],
        });
        foreach (IStorageFile file in files)
        {
            try
            {
                await using Stream stream = await file.OpenReadAsync();
                ImportText(await ReadText(stream));
            }
            catch (Exception problem) when (PresetFile.IsFileProblem(problem))
            {
                ShowText($"Could not import {file.Name}", problem.Message);
            }
        }
    }

    private static async Task<string> ReadText(Stream stream)
    {
        // Read a little more than allowed at most, so that a huge file can't fill the memory.
        var letters = new char[EngineLibrary.LargestFile + 1];
        using var reader = new StreamReader(stream);
        return new string(letters, 0, await reader.ReadBlockAsync(letters));
    }

    /// <summary>Adds one engine from the text of its file, and selects it.</summary>
    public void ImportText(string json)
    {
        EngineLibrary.Entry entry = library.Import(json);
        AddToList(entry);
        EngineList.SelectedIndex = EngineList.ItemCount - 1;
        Message.Text = $"Imported {entry.Preset.name}";
    }

    private void RemoveImported()
    {
        if (!chosen.Imported || EngineList.SelectedItem is not { } item) return;
        string name = chosen.Preset.name;
        library.Remove(chosen);
        EngineList.SelectedIndex = 0;
        EngineList.Items.Remove(item);
        Message.Text = $"Removed {name}";
    }

    private Task Export() => SaveFile("Export engine", EngineLibrary.SafeName(preset.name), "json", EngineFile,
        async stream => await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(PresetFile.ToJson(preset))));

    /// <summary>Records half a minute: start, idle, some revs, and a ride through the gears.</summary>
    private Task SaveWav() => SaveFile("Save sound", EngineLibrary.SafeName(preset.name), "wav",
        new("WAV sound") { Patterns = ["*.wav"], MimeTypes = ["audio/wav", "audio/x-wav"] },
        async stream =>
        {
            Message.Text = "Recording...";
            EnginePreset copy = Copy(preset);
            var sound = new MemoryStream();
            await Task.Run(() => WavFile.Write(sound, Rides.Record(copy, "tour"), Rides.SampleRate));
            sound.Position = 0;
            await sound.CopyToAsync(stream);
        });

    private async Task SaveFile(string title, string name, string ending, FilePickerFileType type, Func<Stream, Task> write)
    {
        IStorageFile? file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title, SuggestedFileName = name, DefaultExtension = ending, FileTypeChoices = [type],
        });
        if (file == null) return;
        try
        {
            await using Stream stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await write(stream);
            Message.Text = $"Saved {file.Name}";
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Message.Text = "";
            ShowText("Could not save", problem.Message);
        }
    }

    private void ShowCard(string title, Control content)
    {
        ReleaseKeys();
        CardTitle.Text = title;
        CardContent.Content = content;
        Card.IsVisible = true;
    }

    private void ShowText(string title, string text) => ShowCard(title,
        new ScrollViewer { Content = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 21, Margin = new(0, 0, 16, 0) } });

    private async Task ShowPower()
    {
        var curve = new PowerCurve { Height = 320 };
        var best = new TextBlock { Text = "Measuring...", Classes = { "label" }, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 8) };
        ShowCard(preset.name, new StackPanel { Children = { best, curve } });
        EnginePreset copy = Copy(preset);
        curve.Points = await Task.Run(() => Dyno.Run(copy, 16));
        Dyno.Point power = curve.Points.MaxBy(p => p.PowerPs), torque = curve.Points.MaxBy(p => p.TorqueNm);
        best.Text = $"Calculated: {power.PowerPs:0.0} PS at {power.Rpm:0} rpm, {torque.TorqueNm:0.0} Nm at {torque.Rpm:0} rpm";
        curve.InvalidateVisual();
    }

    private void ShowAbout()
    {
        Version version = typeof(MainView).Assembly.GetName().Version!;
        using var license = new StreamReader(typeof(MainView).Assembly.GetManifestResourceStream("LICENSE")!);
        ShowText($"BraapSynth {version.ToString(3)}", $"""
            Engine sounds, calculated live and without recordings.

            Made by Leon Arndt.
            Free to use, change, and share under the MIT license.

            Inspired by Engine Simulator by Ange Yaghi (AngeTheGreat). Built with Avalonia (MIT), SoundFlow (MIT, Copyright 2025 LSXPrime), and the Inter font (SIL Open Font License). The vehicle names belong to their makers, who have nothing to do with this project.

            {license.ReadToEnd().Trim()}
            """);
    }

    private const string KeyHelp = """
        W or Up: throttle
        S or Down: brake
        E: shift up
        Q: shift down
        Enter: start or stop the engine
        Ctrl+O: import an engine
        Ctrl+S: export this engine
        Ctrl+P: power curve
        Escape: close this card
        """;

    private void StartOrStop()
    {
        live.Running = !live.Running;
        if (!live.Running) live.Gear = 0;
        StartButton.Content = live.Running ? "Stop engine" : "Start engine";
    }

    private void Shift(int step) => live.Gear = Math.Clamp(live.Gear + step, 0, preset.gears.Length);

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (Card.IsVisible && e.Key == Key.Escape)
        {
            Card.IsVisible = false;
            e.Handled = true;
        }
        // An open menu or card needs the keys for itself, and so do shortcuts such as Ctrl+S.
        if (Card.IsVisible || AppMenu.IsOpen || (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0) return;
        switch (e.Key)
        {
            case Key.W or Key.Up: Throttle.Set(1); break;
            case Key.S or Key.Down: brakeKey = true; break;
            case Key.E: Shift(1); break;
            case Key.Q: Shift(-1); break;
            case Key.Enter: StartOrStop(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.W or Key.Up && !Throttle.Hold) Throttle.Set(0);
        if (e.Key is Key.S or Key.Down) brakeKey = false;
    }

    /// <summary>Runs 60 times per second: reads the controls and updates the instruments.</summary>
    private void Tick()
    {
        live.Throttle = Throttle.Value;
        live.Brake = brakeKey ? 0.6f : 0;

        // The picture of the engine turns by the time that has really passed.
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double seconds = lastTick == 0 ? 0 : Math.Min(0.1, System.Diagnostics.Stopwatch.GetElapsedTime(lastTick, now).TotalSeconds);
        lastTick = now;
        Inside.Firing = live.Running;
        Inside.Advance(live.Rpm, seconds);

        Counter.Rpm = live.Rpm;
        Counter.InvalidateVisual();
        Wave.InvalidateVisual();
        Tones.Advance();
        SpeedText.Text = $"{live.SpeedKmh:0}";
        GearText.Text = live.Gear == 0 ? "N" : live.Gear.ToString();
        PowerText.Text = Short(live.PowerPs);
        TorqueText.Text = Short(live.TorqueNm);
        LoadText.Text = IsNarrow ? $"Load: {live.Load * 100:0}%" : $"Computer time used: {live.Load * 100:0}%";
    }
}
