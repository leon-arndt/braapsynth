using System;

namespace BraapSynth
{
    /// <summary>Remembers the last samples, so that a wave can arrive later.</summary>
    internal unsafe struct DelayLine
    {
        private readonly double* samples;
        private readonly int mask;
        private int next;

        public DelayLine(int longestDelay, ref EngineMemory memory)
        {
            // A size of 2, 4, 8, 16... lets us wrap around with a fast "and".
            int size = 4;
            while (size < longestDelay + 4) size *= 2;
            samples = memory.Take<double>(size);
            mask = size - 1;
            next = 0;
        }

        public void Write(double value)
        {
            samples[next] = value;
            next = (next + 1) & mask;
        }

        /// <summary>Reads the value from this many samples ago. Fractions are allowed.</summary>
        public double Read(double delay)
        {
            int whole = (int)delay;
            double part = delay - whole;
            double a = samples[(next - whole) & mask];
            double b = samples[(next - whole - 1) & mask];
            return a + (b - a) * part;
        }
    }
}
