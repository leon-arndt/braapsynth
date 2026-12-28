using System;

namespace BraapSynth
{
    /// <summary>
    /// The metal of the engine. Valves, piston, and flame knock on it, and it rings like a small bell.
    /// </summary>
    internal unsafe struct MetalSound
    {
        // Real metal parts don't ring in neat multiples, so these numbers are uneven on purpose.
        private static readonly double[] Tones = { 0.53, 1.0, 1.37, 1.73, 2.18, 2.71, 3.37, 4.3 };
        private static readonly double[] Loudness = { 0.7, 0.9, 0.75, 0.7, 0.6, 0.5, 0.4, 0.3 };
        private static readonly double[] RingSeconds = { 0.0035, 0.003, 0.0026, 0.0024, 0.002, 0.0017, 0.0014, 0.001 };

        private const int ToneCount = 8;
        private readonly double* a1, a2, gain, last, beforeLast;

        public MetalSound(double mainTone, double sampleRate, ref EngineMemory memory)
        {
            a1 = memory.Take<double>(ToneCount);
            a2 = memory.Take<double>(ToneCount);
            gain = memory.Take<double>(ToneCount);
            last = memory.Take<double>(ToneCount);
            beforeLast = memory.Take<double>(ToneCount);
            for (int i = 0; i < ToneCount; i++)
            {
                double frequency = Math.Min(mainTone * Tones[i], sampleRate * 0.4);
                double angle = 2 * Math.PI * frequency / sampleRate;
                double fade = Math.Exp(-1 / (RingSeconds[i] * sampleRate));
                a1[i] = 2 * fade * Math.Cos(angle);
                a2[i] = -fade * fade;
                gain[i] = Loudness[i] * Math.Sin(angle);
            }
        }

        /// <summary>Knocks on the metal with this strength and returns the ringing.</summary>
        public double Step(double knock)
        {
            double sum = 0;
            for (int i = 0; i < ToneCount; i++)
            {
                double now = gain[i] * knock + a1[i] * last[i] + a2[i] * beforeLast[i];
                beforeLast[i] = last[i];
                last[i] = now;
                sum += now;
            }
            return sum;
        }
    }
}
