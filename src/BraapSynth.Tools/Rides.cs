namespace BraapSynth.Tools;

/// <summary>Short rides that always go the same way, for recordings and tests.</summary>
public static class Rides
{
    public const int SampleRate = 48000;

    public static readonly string[] Names = ["tour", "idle", "revs", "ride", "sweep"];

    /// <summary>Records one of the rides by its name.</summary>
    public static float[] Record(EnginePreset preset, string ride) => ride switch
    {
        "idle" => Record(preset, 8, (engine, t) => { }),
        "revs" => Record(preset, 9, (engine, t) => engine.Throttle = Revs(t - 2)),
        "ride" => Record(preset, 24, (engine, t) => Ride(engine, t - 1.5)),
        "sweep" => Sweep(preset, 12),
        "tour" => Record(preset, 32, (engine, t) =>
        {
            if (t < 10) engine.Throttle = Revs(t - 3);
            else if (t < 31) Ride(engine, t - 10);
            engine.Running = t < 31;
        }),
        _ => throw new ArgumentException($"No ride called '{ride}'. There are: {string.Join(", ", Names)}"),
    };

    /// <summary>Holds one speed with one throttle position. The first second is left out.</summary>
    public static float[] Hold(EnginePreset preset, float rpm, float throttle, double seconds)
    {
        var engine = new EngineSound(preset, SampleRate);
        engine.Follow(rpm, throttle);
        engine.Render(new float[SampleRate], 0, SampleRate);
        var samples = new float[(int)(seconds * SampleRate)];
        engine.Render(samples, 0, samples.Length);
        return samples;
    }

    private static float[] Record(EnginePreset preset, double seconds, Action<EngineSound, double> rider)
    {
        var engine = new EngineSound(preset, SampleRate);
        var samples = new float[(int)(seconds * SampleRate)];
        const int block = 240;
        for (int i = 0; i + block <= samples.Length; i += block)
        {
            rider(engine, (double)i / SampleRate);
            engine.Render(samples, i, block);
        }
        return samples;
    }

    /// <summary>Three twists of the throttle while standing still.</summary>
    private static float Revs(double t)
    {
        if (t is > 0 and < 0.35) return 0.5f;
        if (t is > 1.5 and < 1.9) return 0.8f;
        if (t is > 3.3 and < 4.1) return 1f;
        return 0;
    }

    /// <summary>Accelerates through the gears, cruises, rolls off, and brakes down to a stop.</summary>
    private static void Ride(EngineSound engine, double t)
    {
        EnginePreset preset = engine.Preset;
        if (t < 0) return;
        if (t < 12)
        {
            engine.Throttle = 1;
            if (engine.Gear == 0) engine.ShiftTo(1);
            else if (engine.Rpm > preset.redlineRpm * 0.93 && engine.Gear < preset.gears.Length)
                engine.ShiftTo(engine.Gear + 1);
        }
        else if (t < 14) engine.Throttle = 0.3f;
        else
        {
            engine.Throttle = 0;
            engine.Brake = 0.35f;
            if (engine.Gear > 1 && engine.Rpm < preset.redlineRpm * 0.42) engine.ShiftTo(engine.Gear - 1);
            else if (engine.Gear == 1 && engine.Rpm < preset.idleRpm * 1.4) engine.ShiftTo(0);
        }
    }

    /// <summary>From idle to the redline at full throttle, then back with closed throttle.</summary>
    private static float[] Sweep(EnginePreset preset, double seconds) => Record(preset, seconds, (engine, t) =>
    {
        double part = t / seconds;
        bool up = part < 0.65;
        double height = up ? part / 0.65 : 1 - (part - 0.65) / 0.35;
        engine.Follow((float)(preset.idleRpm + (preset.redlineRpm - preset.idleRpm) * height), up ? 1 : 0);
    });
}
