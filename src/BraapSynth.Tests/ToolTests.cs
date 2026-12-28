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
    public void A_wrong_preset_gives_an_error(string json)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            Assert.ThrowsAny<Exception>(() => PresetFile.Load(path));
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
}
