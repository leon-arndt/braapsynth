using BraapSynth.Tools;

namespace BraapSynth.Tests;

public class ToolTests
{
    [Fact]
    public void The_Honda_CLR_125_comes_first() => Assert.Equal("honda-clr125", PresetFile.Names()[0]);

    [Fact]
    public void A_saved_preset_loads_again_unchanged()
    {
        string path = Path.GetTempFileName();
        try
        {
            string json = PresetFile.ToJson(PresetFile.Load("harley-shovelhead"));
            File.WriteAllText(path, json);
            Assert.Equal(json, PresetFile.ToJson(PresetFile.Load(path)));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("""{ "boreMn": 50 }""")]
    [InlineData("""{ "boreMm": 5000 }""")]
    [InlineData("""{ "cylinders": [] }""")]
    [InlineData("""{ "idleRpm": 9000, "redlineRpm": 4000 }""")]
    [InlineData("""{ "cylinders": null }""")]
    [InlineData("""{ "cylinders": [ null ] }""")]
    [InlineData("""{ "gears": null }""")]
    [InlineData("""{ "name": null }""")]
    [InlineData("""{ "inertia": 1e39 }""")]
    [InlineData("""{ "exhaustVolume": 1e30 }""")]
    [InlineData("""{ "massKg": 0 }""")]
    [InlineData("""[ 1, 2, 3 ]""")]
    [InlineData("""not an engine""")]
    [InlineData("")]
    public void A_wrong_preset_gives_an_error(string json)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            Assert.Throws<InvalidDataException>(() => PresetFile.Load(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Wav_files_keep_the_sound()
    {
        string path = Path.GetTempFileName();
        try
        {
            float[] wave = Enumerable.Range(0, 5000).Select(i => 0.8f * MathF.Sin(i * 0.05f)).ToArray();
            WavFile.Write(path, wave, 44100);
            var (samples, rate) = WavFile.Read(path);
            Assert.Equal(44100, rate);
            Assert.Equal(wave.Length, samples.Length);
            for (int i = 0; i < wave.Length; i++) Assert.Equal(wave[i], samples[i], 0.0001f);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_report_finds_the_beat_and_the_band_of_a_known_sound()
    {
        // Short bursts of 1,500 Hz, 20 times per second.
        var wave = new float[48000 * 3];
        for (int i = 0; i < wave.Length; i++)
            wave[i] = MathF.Sin(2 * MathF.PI * 1500 * i / 48000) * MathF.Exp(-(i % 2400) / 200f);
        SoundReport report = SoundReport.Measure(wave, 48000);
        Assert.Equal(20, report.BeatHz, 0.1);
        Assert.Equal(5, Array.IndexOf(report.BandsDb, report.BandsDb.Max()));
        Assert.InRange(report.BrightnessHz, 1300, 1700);
    }

    [Fact]
    public void Imported_engines_stay_in_the_library_until_somebody_removes_them()
    {
        string folder = Path.Combine(Path.GetTempPath(), "braapsynth-test-" + Guid.NewGuid());
        try
        {
            int included = new EngineLibrary(folder).All().Count;
            string json = PresetFile.ToJson(PresetFile.Load("toyota-aygo"));
            var first = new EngineLibrary(folder).Import(json);
            var second = new EngineLibrary(folder).Import(json);
            Assert.NotEqual(first.Path, second.Path);

            // A broken file in the folder must not stop the app.
            File.WriteAllText(Path.Combine(folder, "broken.json"), "{ oops");
            var all = new EngineLibrary(folder).All();
            Assert.Equal(included + 2, all.Count);
            Assert.Equal(json, PresetFile.ToJson(all[^1].Preset));

            new EngineLibrary(folder).Remove(first);
            new EngineLibrary(folder).Remove(all[0]);
            Assert.Equal(included + 1, new EngineLibrary(folder).All().Count);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData("Toyota Aygo 1.0", "toyota-aygo-1-0")]
    [InlineData("../../etc/passwd", "etc-passwd")]
    [InlineData("???", "engine")]
    public void File_names_are_safe(string name, string safe) => Assert.Equal(safe, EngineLibrary.SafeName(name));

    [Fact]
    public void A_valve_opens_and_closes_at_the_right_angles()
    {
        Assert.Equal(0, App.EngineView.Lift(100, 140, 368));
        Assert.Equal(1, App.EngineView.Lift(254, 140, 368), 0.001);
        Assert.Equal(0, App.EngineView.Lift(400, 140, 368));
    }

    [Fact]
    public void Both_rods_of_the_Harley_share_one_pin()
    {
        // The pin of each cylinder points to: lean + crank angle - firing angle.
        CylinderPreset[] c = PresetFile.Load("harley-shovelhead").cylinders;
        Assert.Equal(0, (c[0].tilt - c[0].fireAngle - c[1].tilt + c[1].fireAngle + 720) % 360, 0.01);
    }
}
