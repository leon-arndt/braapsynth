using SoundFlow.Abstracts;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Backends.MiniAudio.Devices;
using SoundFlow.Enums;
using SoundFlow.Structs;

namespace BraapSynth.App;

/// <summary>Sends the engine to the loudspeakers. This is the only file that knows the sound library.</summary>
public sealed class Speaker : IDisposable
{
    public const int SampleRate = 48000;

    /// <summary>
    /// Samples in one block. 240 samples are 5 milliseconds.
    /// Smaller means a faster reaction to the throttle, but more risk of stutter.
    /// </summary>
    public const int BlockSize = 240;

    private readonly bool silent;
    private MiniAudioEngine? audio;
    private AudioPlaybackDevice? device;
    private Timer? silentTimer;

    /// <param name="silent">For tests: everything runs, but nothing can be heard.</param>
    public Speaker(bool silent = false) => this.silent = silent;

    public void Start(LiveEngine engine)
    {
        if (silent)
        {
            // Ask for 20 milliseconds of sound every 20 milliseconds, and throw it away.
            var nowhere = new float[SampleRate / 50];
            silentTimer = new Timer(_ => { lock (nowhere) engine.Fill(nowhere); }, null, 0, 20);
            return;
        }
        audio = new MiniAudioEngine();
        var format = new AudioFormat { Format = SampleFormat.F32, Channels = 2, SampleRate = SampleRate };
        var settings = new MiniAudioDeviceConfig { PeriodSizeInFrames = BlockSize, Periods = 3 };
        device = audio.InitializePlaybackDevice(null, format, settings);
        device.MasterMixer.AddComponent(new Source(audio, format, engine));
        device.Start();
    }

    public void Dispose()
    {
        silentTimer?.Dispose();
        device?.Stop();
        device?.Dispose();
        audio?.Dispose();
        device = null;
        audio = null;
    }

    private sealed class Source(AudioEngine audio, AudioFormat format, LiveEngine engine)
        : SoundComponent(audio, format)
    {
        private float[] mono = new float[4096];

        protected override void GenerateAudio(Span<float> buffer, int channels)
        {
            int count = buffer.Length / channels;
            if (mono.Length < count) mono = new float[count];
            engine.Fill(mono.AsSpan(0, count));
            for (int i = 0; i < count; i++)
                for (int c = 0; c < channels; c++)
                    buffer[i * channels + c] = mono[i];
        }
    }
}
