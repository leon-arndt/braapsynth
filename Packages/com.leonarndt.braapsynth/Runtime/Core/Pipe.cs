using System;

namespace BraapSynth
{
    /// <summary>
    /// A piece of pipe. Pressure waves travel through it in both directions at the speed of sound.
    /// This is called a digital waveguide.
    /// </summary>
    internal struct Pipe
    {
        private const double AirPressure = 101325;

        private DelayLine forward;
        private DelayLine backward;
        private readonly double delay;
        private readonly double keep;
        private readonly double smooth;
        private readonly double steepen;
        private double smoothForward, smoothBackward;

        /// <summary>Pressure that one cubic meter per second makes in this pipe.</summary>
        public readonly double Impedance;

        /// <summary>The wave that reaches the far end in this step.</summary>
        public double AtEnd { get; private set; }

        /// <summary>The wave that comes back to the start in this step.</summary>
        public double AtStart { get; private set; }

        /// <param name="damping">0 keeps all high tones, 1 loses nearly all of them.</param>
        public Pipe(double length, double diameter, double gasDensity, double soundSpeed,
                    double sampleRate, double damping, bool loudWavesSteepen, ref EngineMemory memory)
            : this()
        {
            double area = Math.PI / 4 * diameter * diameter;
            Impedance = gasDensity * soundSpeed / area;
            delay = Math.Max(2.0, length / soundSpeed * sampleRate);
            // Weak waves arrive up to a third later, so the memory needs some spare room.
            forward = new DelayLine((int)(delay * 1.4) + 4, ref memory);
            backward = new DelayLine((int)delay + 4, ref memory);

            // Every trip through the pipe costs some strength, most of all the high tones.
            keep = 0.985 - 0.35 * damping;
            double cutoff = 14000 * Math.Pow(0.03, damping);
            smooth = 1 - Math.Exp(-2 * Math.PI * cutoff / sampleRate);
            steepen = loudWavesSteepen ? 0.86 / AirPressure : 0;
        }

        /// <summary>Looks up which waves arrive now. Call this first in every step.</summary>
        public void Arrive()
        {
            double wave = forward.Read(delay);
            if (steepen > 0)
            {
                // A strong wave travels faster than a weak one, so its front gets steeper.
                // That gives the hard edge of an engine under load.
                double faster = Math.Max(-0.25, Math.Min(0.45, wave * steepen));
                wave = forward.Read(Math.Max(1.0, delay / (1 + faster)));
            }
            smoothForward += smooth * (wave - smoothForward);
            smoothBackward += smooth * (backward.Read(delay) - smoothBackward);
            AtEnd = smoothForward * keep;
            AtStart = smoothBackward * keep;
        }

        /// <summary>Sends new waves into both ends. Call this last in every step.</summary>
        public void Send(double intoStart, double intoEnd)
        {
            forward.Write(intoStart);
            backward.Write(intoEnd);
        }
    }
}
