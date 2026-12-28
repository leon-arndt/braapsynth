namespace BraapSynth.Tools;

/// <summary>
/// Describes a sound in numbers, so that somebody who can't listen to it, such as an AI assistant,
/// can still compare two sounds.
/// </summary>
public sealed class SoundReport
{
    /// <summary>Edges between the bands, in hertz. About one octave each.</summary>
    public static readonly int[] Edges = { 30, 60, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };

    /// <summary>How often the pattern of bangs repeats each second. 0 if there is no clear beat.</summary>
    public double BeatHz { get; init; }
    /// <summary>Average loudness, in decibels below the loudest possible sound.</summary>
    public double LoudnessDb { get; init; }
    /// <summary>Distance between the loudest peak and the average. High means separate, hard bangs.</summary>
    public double PunchDb { get; init; }
    /// <summary>The middle of the spectrum. High means bright, low means dull.</summary>
    public double BrightnessHz { get; init; }
    /// <summary>Loudness of each band, compared with the whole sound, in decibels.</summary>
    public double[] BandsDb { get; init; } = [];

    public static SoundReport Measure(float[] samples, int sampleRate)
    {
        double square = 0, peak = 0;
        foreach (float s in samples)
        {
            square += s * s;
            peak = Math.Max(peak, Math.Abs(s));
        }
        double loudness = Math.Sqrt(square / Math.Max(1, samples.Length));

        double[] power = Spectrum(samples, sampleRate, out double step);
        double total = 0, weighted = 0;
        var bands = new double[Edges.Length - 1];
        for (int i = 1; i < power.Length; i++)
        {
            double hertz = i * step;
            if (hertz < Edges[0] || hertz >= Edges[^1]) continue;
            total += power[i];
            weighted += power[i] * hertz;
            for (int b = 0; b < bands.Length; b++)
                if (hertz >= Edges[b] && hertz < Edges[b + 1]) bands[b] += power[i];
        }

        return new SoundReport
        {
            BeatHz = Math.Round(FindBeat(samples, sampleRate), 2),
            LoudnessDb = Decibels(loudness),
            PunchDb = Math.Round(20 * Math.Log10(Math.Max(peak, 1e-9) / Math.Max(loudness, 1e-9)), 1),
            BrightnessHz = Math.Round(weighted / Math.Max(total, 1e-20)),
            BandsDb = bands.Select(b => Math.Round(10 * Math.Log10(Math.Max(b / Math.Max(total, 1e-20), 1e-9)), 1)).ToArray(),
        };
    }

    private static double Decibels(double value) => Math.Round(20 * Math.Log10(Math.Max(value, 1e-9)), 1);

    /// <summary>Average strength of every frequency.</summary>
    private static double[] Spectrum(float[] samples, int sampleRate, out double hertzPerStep)
    {
        const int size = 8192;
        hertzPerStep = (double)sampleRate / size;
        var sum = new double[size / 2];
        var real = new double[size];
        var imaginary = new double[size];
        for (int start = 0; start + size <= samples.Length; start += size / 2)
        {
            for (int i = 0; i < size; i++)
            {
                double window = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / size);
                real[i] = samples[start + i] * window;
                imaginary[i] = 0;
            }
            Fourier(real, imaginary);
            for (int i = 0; i < sum.Length; i++)
                sum[i] += real[i] * real[i] + imaginary[i] * imaginary[i];
        }
        return sum;
    }

    /// <summary>The fast Fourier transform: splits a sound into its frequencies.</summary>
    private static void Fourier(double[] real, double[] imaginary)
    {
        int n = real.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i >= j) continue;
            (real[i], real[j]) = (real[j], real[i]);
            (imaginary[i], imaginary[j]) = (imaginary[j], imaginary[i]);
        }
        for (int length = 2; length <= n; length <<= 1)
        {
            double angle = -2 * Math.PI / length;
            for (int k = 0; k < length / 2; k++)
            {
                double cos = Math.Cos(angle * k), sin = Math.Sin(angle * k);
                for (int i = k; i < n; i += length)
                {
                    int other = i + length / 2;
                    double r = real[other] * cos - imaginary[other] * sin;
                    double m = real[other] * sin + imaginary[other] * cos;
                    real[other] = real[i] - r;
                    imaginary[other] = imaginary[i] - m;
                    real[i] += r;
                    imaginary[i] += m;
                }
            }
        }
    }

    /// <summary>Finds the time after which the loudness pattern repeats itself best.</summary>
    private static double FindBeat(float[] samples, int sampleRate)
    {
        // Follow the loudness with 12,000 values per second.
        int every = Math.Max(1, sampleRate / 12000);
        double rate = (double)sampleRate / every;
        int count = Math.Min(samples.Length / every, (int)(rate * 1.5));
        if (count < rate) return 0;
        var envelope = new double[count];
        double average = 0;
        for (int i = 0; i < count; i++)
        {
            for (int k = 0; k < every; k++) envelope[i] += Math.Abs(samples[i * every + k]);
            average += envelope[i] / count;
        }
        for (int i = 0; i < count; i++) envelope[i] -= average;

        // Beats from 4 to 400 per second.
        int shortest = (int)(rate / 400), longest = (int)(rate / 4);
        var match = new double[longest + 2];
        double self = 0;
        foreach (double e in envelope) self += e * e;
        for (int lag = shortest; lag < match.Length; lag++)
        {
            for (int i = 0; i + lag < count; i++) match[lag] += envelope[i] * envelope[i + lag];
            match[lag] /= self * (count - lag) / count;
        }
        double best = 0;
        for (int lag = shortest + 1; lag <= longest; lag++) best = Math.Max(best, match[lag]);
        if (best < 0.15) return 0;

        // The first peak that is nearly as good as the best one is the real beat.
        for (int lag = shortest + 1; lag <= longest; lag++)
        {
            if (match[lag] < 0.85 * best || match[lag] < match[lag - 1] || match[lag] < match[lag + 1]) continue;
            // Look around for the highest point nearby.
            for (int near = lag; near <= Math.Min(longest, lag * 1.04); near++)
                if (match[near] > match[lag]) lag = near;
            double bend = match[lag - 1] - 2 * match[lag] + match[lag + 1];
            double shift = bend == 0 ? 0 : 0.5 * (match[lag - 1] - match[lag + 1]) / bend;
            return rate / (lag + shift);
        }
        return 0;
    }
}
