using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using BraapSynth.Tools;

namespace BraapSynth.App;

/// <summary>Everything you see. A wide window shows all panels, a phone shows one page at a time.</summary>
public partial class MainView : UserControl
{
    private readonly Speaker speaker;
    private readonly LiveEngine live;
    private readonly DispatcherTimer timer;
    private string presetName = PresetFile.Default;
    private EnginePreset preset;
    private bool brakeKey;

    // For the preview in code editors
    public MainView() : this(new Speaker(silent: true)) { }

    public MainView(Speaker speaker)
    {
        InitializeComponent();
        this.speaker = speaker;
        preset = PresetFile.Load(presetName);
        live = new LiveEngine(preset, Speaker.SampleRate);
        Wave.Engine = live;

        foreach (string name in PresetFile.Names())
        {
            EnginePreset each = PresetFile.Load(name);
            string cylinders = each.cylinders.Length == 1 ? "1 cylinder" : $"{each.cylinders.Length} cylinders";
            var lines = new StackPanel { Margin = new(0, 4) };
            lines.Children.Add(new TextBlock { Text = each.name, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
            lines.Children.Add(new TextBlock { Text = $"{each.DisplacementCc():0} cc, {cylinders}", Classes = { "label" } });
            Motorcycles.Items.Add(new ListBoxItem { Content = lines, Tag = name, Focusable = false });
        }
        Motorcycles.SelectedIndex = 0;
        Motorcycles.SelectionChanged += (_, _) =>
        {
            if (Motorcycles.SelectedItem is ListBoxItem { Tag: string name }) Choose(name);
        };

        StartButton.Click += (_, _) => StartOrStop();
        UpButton.Click += (_, _) => Shift(1);
        DownButton.Click += (_, _) => Shift(-1);
        ResetButton.Click += (_, _) => Choose(presetName, keepRunning: true);
        SaveButton.Click += async (_, _) => await Save();
        HoldBox.IsCheckedChanged += (_, _) =>
        {
            Throttle.Hold = HoldBox.IsChecked == true;
            if (!Throttle.Hold) Throttle.Set(0);
        };
        VolumeSlider.ValueChanged += (_, _) => live.Volume = (float)VolumeSlider.Value;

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

    private bool IsNarrow => Bounds.Width < 900;

    private void FitToScreen()
    {
        Pages.IsVisible = IsNarrow;
        KeyHelp.IsVisible = !IsNarrow;
        Throttle.Width = IsNarrow ? 88 : 60;
        Layout.ColumnDefinitions = new ColumnDefinitions(IsNarrow ? "0,*,0" : "260,*,280");
        Layout.RowDefinitions = new RowDefinitions(IsNarrow ? "*,110" : "*,130");
        Layout.ColumnSpacing = IsNarrow ? 0 : 16;
        Layout.Margin = new(IsNarrow ? 12 : 16);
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
            Message.Text = $"No sound: {problem.Message}";
        }
        timer.Start();
    }

    private void Choose(string name, bool keepRunning = false)
    {
        presetName = name;
        preset = PresetFile.Load(name);
        live.Use(preset, keepRunning);
        ShowPreset();
        if (IsNarrow && !keepRunning) ShowPage(RidePanel);
    }

    private void ShowPreset()
    {
        Description.Text = preset.description;
        Counter.Redline = preset.redlineRpm;
        Counter.Limiter = preset.limiterRpm;
        Message.Text = "";

        Sliders.Children.Clear();
        AddSlider("Exhaust", 0, 2, preset.exhaustVolume, v => preset.exhaustVolume = v);
        AddSlider("Intake", 0, 3, preset.intakeVolume, v => preset.intakeVolume = v);
        AddSlider("Metal", 0, 3, preset.mechanicalVolume, v => preset.mechanicalVolume = v);
        AddSlider("Hiss", 0, 1.5, preset.gasNoise, v => preset.gasNoise = v);
        AddSlider("Uneven bangs", 0, 1, preset.unevenness, v => preset.unevenness = v);
        AddSlider("Pops", 0, 1, preset.pops, v => preset.pops = v);
        // These change the pipes themselves, so the engine must be built again.
        AddSlider("Muffler size", 25, 150, preset.mufflerMm, v => preset.mufflerMm = v, rebuild: true);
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

    private async Task Save()
    {
        IStorageFile? file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save preset",
            SuggestedFileName = presetName + "-tuned",
            DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("BraapSynth preset") { Patterns = ["*.json"] }],
        });
        if (file == null) return;
        try
        {
            await using Stream stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(PresetFile.ToJson(preset));
            Message.Text = $"Saved {file.Name}.";
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Message.Text = $"Could not save: {problem.Message}";
        }
    }

    private void StartOrStop()
    {
        live.Running = !live.Running;
        if (!live.Running) live.Gear = 0;
        StartButton.Content = live.Running ? "Stop engine" : "Start engine";
    }

    private void Shift(int step) => live.Gear = Math.Clamp(live.Gear + step, 0, preset.gears.Length);

    private void OnKey(object? sender, KeyEventArgs e)
    {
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

        Counter.Rpm = live.Rpm;
        Counter.InvalidateVisual();
        Wave.InvalidateVisual();
        SpeedText.Text = $"{live.SpeedKmh:0}";
        GearText.Text = live.Gear == 0 ? "N" : live.Gear.ToString();
        PowerText.Text = $"{Math.Max(0, live.PowerPs):0.0}";
        LoadText.Text = $"Computer time used: {live.Load * 100:0}%";
    }
}
