using BraapSynth.Tools;

namespace BraapSynth.Tests;

public class EngineTests
{
    private const int Rate = Rides.SampleRate;

    public static TheoryData<string> Engines()
    {
        var data = new TheoryData<string>();
        foreach (string name in PresetFile.Names()) data.Add(name);
        return data;
    }

    private static float[] Render(EngineSound engine, double seconds)
    {
        var samples = new float[(int)(seconds * Rate)];
        engine.Render(samples, 0, samples.Length);
        return samples;
    }

    [Theory, MemberData(nameof(Engines))]
    public void Starts_by_itself_and_idles_at_the_right_speed(string name)
    {
        EnginePreset preset = PresetFile.Load(name);
        var engine = new EngineSound(preset, Rate);
        Render(engine, 6);
        double sum = 0;
        for (int i = 0; i < 40; i++)
        {
            Render(engine, 0.1);
            sum += engine.Rpm / 40;
        }
        Assert.InRange(sum, preset.idleRpm * 0.93, preset.idleRpm * 1.07);
    }

    [Theory, MemberData(nameof(Engines))]
    public void Starts_from_any_resting_position(string name)
    {
        // Let it run for a different time each round, so that the piston stops somewhere else.
        Parallel.For(0, 6, i =>
        {
            EnginePreset preset = PresetFile.Load(name);
            var engine = new EngineSound(preset, Rate, seed: i);
            Render(engine, 1 + i * 0.013);
            engine.Running = false;
            Render(engine, 4);
            engine.Running = true;
            engine.Throttle = i % 2;
            Render(engine, 2);
            Assert.True(engine.Rpm > preset.idleRpm * 0.7, $"round {i}: {engine.Rpm} rpm");
        });
    }

    [Theory, MemberData(nameof(Engines))]
    public void Returns_to_idle_after_full_throttle_and_does_not_stall(string name)
    {
        EnginePreset preset = PresetFile.Load(name);
        var engine = new EngineSound(preset, Rate);
        Render(engine, 2);
        engine.Throttle = 1;
        Render(engine, 2);
        Assert.InRange(engine.Rpm, preset.redlineRpm, preset.limiterRpm * 1.06);
        engine.Throttle = 0;
        Render(engine, 8);
        Assert.InRange(engine.Rpm, preset.idleRpm * 0.75, preset.idleRpm * 1.3);
    }

    [Theory, MemberData(nameof(Engines))]
    public void Stops_and_falls_silent_when_switched_off(string name)
    {
        var engine = new EngineSound(PresetFile.Load(name), Rate);
        Render(engine, 2);
        engine.Running = false;
        Render(engine, 6);
        Assert.InRange(engine.Rpm, 0, 5);
        Assert.True(Render(engine, 1).Max(Math.Abs) < 0.02);
    }

    [Theory, MemberData(nameof(Engines))]
    public void Never_too_loud_or_broken_in_any_ride(string name)
    {
        EnginePreset preset = PresetFile.Load(name);
        Parallel.ForEach(new[] { "tour", "sweep" }, ride =>
        {
            float[] samples = Rides.Record(preset, ride);
            Assert.DoesNotContain(samples, float.IsNaN);
            Assert.InRange(samples.Max(Math.Abs), 0.3f, 1f);
        });
    }

    [Theory, MemberData(nameof(Engines))]
    public void Follows_the_speed_that_a_game_gives(string name)
    {
        EnginePreset preset = PresetFile.Load(name);
        Parallel.ForEach(new[] { 0f, 0.5f, 1f }, throttle =>
        {
            var engine = new EngineSound(preset, Rate);
            engine.Follow(preset.redlineRpm * 0.6f, throttle);
            Render(engine, 2);
            Assert.InRange(engine.Rpm, preset.redlineRpm * 0.594, preset.redlineRpm * 0.606);
        });
    }

    [Theory, MemberData(nameof(Engines))]
    public void A_game_can_change_gears_while_it_gives_the_speed(string name)
    {
        EnginePreset preset = PresetFile.Load(name);
        var engine = new EngineSound(preset, Rate);
        engine.ShiftTo(1);
        engine.Follow(preset.redlineRpm * 0.6f, 1);
        Render(engine, 2);
        float before = engine.Torque;
        engine.ShiftTo(2);
        Render(engine, 0.15);
        float during = engine.Torque;
        Render(engine, 2);
        Assert.True(during < before * 0.8, $"The engine should cut out for a moment: {before} Nm, then {during} Nm");
        Assert.InRange(engine.Torque, before * 0.9, before * 1.1);
    }

    [Fact]
    public void A_single_makes_one_bang_every_two_turns()
    {
        float[] samples = Rides.Hold(PresetFile.Load("honda-clr125"), 6000, 1, 3);
        Assert.Equal(6000 / 120.0, SoundReport.Measure(samples, Rate).BeatHz, 0.3);
    }

    [Fact]
    public void The_Honda_CLR_125_is_about_as_strong_as_the_real_one()
    {
        Dyno.Point[] points = Dyno.Run(PresetFile.Load("honda-clr125"));
        Assert.InRange(points.Max(p => p.PowerPs), 9, 13);
        Assert.InRange(points.Max(p => p.TorqueNm), 8.5, 11.5);
    }

    [Fact]
    public void Full_throttle_is_louder_than_idle()
    {
        EnginePreset preset = PresetFile.Load("honda-clr125");
        double idle = SoundReport.Measure(Rides.Hold(preset, 1400, 0, 2), Rate).LoudnessDb;
        double full = SoundReport.Measure(Rides.Hold(preset, 7000, 1, 2), Rate).LoudnessDb;
        Assert.True(full > idle + 6, $"idle {idle} dB, full throttle {full} dB");
    }

    [Fact]
    public void Shifts_through_all_gears_on_a_ride()
    {
        EnginePreset preset = PresetFile.Load("honda-clr125");
        var engine = new EngineSound(preset, Rate) { Throttle = 1 };
        Render(engine, 1);
        float fastest = 0;
        for (int gear = 1; gear <= preset.gears.Length; gear++)
        {
            engine.ShiftTo(gear);
            for (int i = 0; i < 80 && engine.Rpm < preset.redlineRpm * 0.9f || i < 5; i++) Render(engine, 0.1);
            fastest = Math.Max(fastest, engine.SpeedKmh);
        }
        Assert.InRange(fastest, 80, 130);
    }

    [Fact]
    public void Same_seed_gives_the_same_sound_and_another_seed_does_not()
    {
        EnginePreset preset = PresetFile.Load("honda-clr125");
        float[] a = Render(new EngineSound(preset, Rate, 5), 1);
        float[] b = Render(new EngineSound(preset, Rate, 5), 1);
        float[] c = Render(new EngineSound(preset, Rate, 6), 1);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void Block_size_does_not_change_the_sound()
    {
        EnginePreset preset = PresetFile.Load("harley-shovelhead");
        float[] whole = Render(new EngineSound(preset, Rate), 1);
        var parts = new float[whole.Length];
        var engine = new EngineSound(preset, Rate);
        for (int i = 0; i < parts.Length; i += 100) engine.Render(parts, i, Math.Min(100, parts.Length - i));
        Assert.Equal(whole, parts);
    }

    [Fact]
    public void Making_sound_uses_no_new_memory()
    {
        var engine = new EngineSound(PresetFile.Load("suzuki-hayabusa"), Rate);
        var buffer = new float[480];
        engine.Render(buffer, 0, buffer.Length);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) engine.Render(buffer, 0, buffer.Length);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
