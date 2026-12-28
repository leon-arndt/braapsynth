namespace BraapSynth.App;

/// <summary>
/// The engine that plays right now. The window writes its wishes into the fields,
/// and the sound thread picks them up at the start of each short block.
/// </summary>
public sealed class LiveEngine
{
    private const int FadeSamples = 1440;

    private readonly int sampleRate;
    private EngineSound engine;
    private EngineSound? oldEngine;
    private EngineSound? nextEngine;
    private int fade;
    private float[] block = new float[4096];
    private float[] oldBlock = new float[4096];

    // Wishes from the window
    public volatile float Throttle;
    public volatile float Brake;
    public volatile float Volume = 0.8f;
    public volatile int Gear;
    public volatile bool Running;

    // Answers for the window
    public volatile float Rpm;
    public volatile float SpeedKmh;
    public volatile float PowerPs;
    public volatile float TorqueNm;
    /// <summary>How much of the available time the sound needs, 0 to 1.</summary>
    public volatile float Load;

    /// <summary>The last samples, for the pictures of the sound. Older ones are overwritten.</summary>
    public readonly float[] Wave = new float[8192];
    public volatile int WaveEnd;

    public LiveEngine(EnginePreset preset, int sampleRate)
    {
        this.sampleRate = sampleRate;
        engine = new EngineSound(preset, sampleRate) { Running = false };
    }

    /// <summary>Changes to another engine. The old one fades out.</summary>
    /// <param name="keepRunning">True if only a part changed, so speed and gear stay the same.</param>
    public void Use(EnginePreset preset, bool keepRunning)
    {
        var next = new EngineSound(preset, sampleRate) { Running = Running };
        if (keepRunning) next.ContinueFrom(engine);
        else Gear = 0;
        Volatile.Write(ref nextEngine, next);
    }

    /// <summary>Called by the sound thread. Fills the buffer with one channel.</summary>
    public void Fill(Span<float> output)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        if (block.Length < output.Length)
        {
            block = new float[output.Length];
            oldBlock = new float[output.Length];
        }

        if (oldEngine == null && Interlocked.Exchange(ref nextEngine, null) is { } next)
        {
            oldEngine = engine;
            engine = next;
            fade = 0;
        }

        engine.Throttle = Throttle;
        engine.Brake = Brake;
        engine.Running = Running;
        engine.Volume = Volume;
        engine.ShiftTo(Gear);
        engine.Render(block, 0, output.Length);
        block.AsSpan(0, output.Length).CopyTo(output);

        if (oldEngine != null)
        {
            oldEngine.Render(oldBlock, 0, output.Length);
            for (int i = 0; i < output.Length; i++)
            {
                float part = Math.Min(1f, (float)fade++ / FadeSamples);
                output[i] = block[i] * part + oldBlock[i] * (1 - part);
            }
            if (fade >= FadeSamples) oldEngine = null;
        }

        int end = WaveEnd;
        foreach (float sample in output)
        {
            Wave[end] = sample;
            end = (end + 1) % Wave.Length;
        }
        WaveEnd = end;

        Rpm = engine.Rpm;
        SpeedKmh = engine.SpeedKmh;
        PowerPs = engine.PowerKw * 1.36f;
        TorqueNm = engine.Torque;
        double seconds = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds;
        float load = (float)(seconds * sampleRate / output.Length);
        Load += (load - Load) * 0.05f;
    }
}
