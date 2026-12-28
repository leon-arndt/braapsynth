using System;

namespace BraapSynth
{
    /// <summary>
    /// One exhaust: a header pipe for each cylinder, a muffler, and a tail pipe.
    /// What leaves the tail pipe is what we hear.
    /// </summary>
    internal unsafe struct Exhaust
    {
        private readonly int headerCount;
        private readonly Pipe* headers;
        private readonly double* flows;
        private Pipe muffler;
        private Pipe tail;
        private readonly double openEndSmooth;
        private readonly double stepsPerSecond;
        private double reflected;
        private double lastFlow;
        private double popFuel, pop;

        /// <summary>Gas that leaves the tail pipe, in cubic meters per second.</summary>
        public double OutFlow { get; private set; }

        public Exhaust(EnginePreset preset, double[] headerLengths, double gasDensity,
                       double soundSpeed, double sampleRate, ref EngineMemory memory)
            : this()
        {
            stepsPerSecond = sampleRate;
            headerCount = headerLengths.Length;
            headers = memory.Take<Pipe>(headerCount);
            flows = memory.Take<double>(headerCount);
            for (int i = 0; i < headerCount; i++)
                headers[i] = new Pipe(headerLengths[i], preset.headerMm / 1000, gasDensity,
                                      soundSpeed, sampleRate, 0.02, true, ref memory);

            muffler = new Pipe(preset.mufflerLength, preset.mufflerMm / 1000, gasDensity,
                               soundSpeed, sampleRate, preset.mufflerDamping, false, ref memory);
            tail = new Pipe(preset.tailLength, preset.tailMm / 1000, gasDensity,
                            soundSpeed, sampleRate, 0.02, false, ref memory);

            // Low tones bounce back at the open end, high tones escape.
            double cutoff = 0.6 * soundSpeed / (Math.PI * preset.tailMm / 1000);
            openEndSmooth = 1 - Math.Exp(-2 * Math.PI * cutoff / sampleRate);
        }

        public void Arrive()
        {
            for (int i = 0; i < headerCount; i++) headers[i].Arrive();
            muffler.Arrive();
            tail.Arrive();
        }

        /// <summary>Pressure that a cylinder feels behind its closed exhaust valve.</summary>
        public double PressureAtValve(int cylinder)
        {
            return 2 * headers[cylinder].AtStart;
        }

        public double ImpedanceAtValve(int cylinder)
        {
            return headers[cylinder].Impedance;
        }

        /// <summary>Gas that a cylinder pushes into its header, in cubic meters per second.</summary>
        public void Blow(int cylinder, double flow)
        {
            flows[cylinder] = flow;
        }

        /// <summary>Leftover fuel burns inside the pipe.</summary>
        public void Pop(double pressure)
        {
            popFuel = pressure;
        }

        /// <summary>Moves all waves one step and returns the sound at one meter, in pascal.</summary>
        public double Step()
        {
            // Where pipes meet, they share one pressure. Wide pipes count more.
            double sum = muffler.AtStart / muffler.Impedance;
            double total = 1 / muffler.Impedance;
            for (int i = 0; i < headerCount; i++)
            {
                sum += headers[i].AtEnd / headers[i].Impedance;
                total += 1 / headers[i].Impedance;
            }
            double meeting = 2 * sum / total + pop;
            // A pop rises within a fraction of a millisecond and fades a little slower.
            pop += 0.08 * (popFuel - pop);
            popFuel *= 0.985;

            for (int i = 0; i < headerCount; i++)
                headers[i].Send(headers[i].AtStart + headers[i].Impedance * flows[i], meeting - headers[i].AtEnd);

            double outlet = 2 * (muffler.AtEnd / muffler.Impedance + tail.AtStart / tail.Impedance)
                            / (1 / muffler.Impedance + 1 / tail.Impedance);
            muffler.Send(meeting - muffler.AtStart, outlet - muffler.AtEnd);

            reflected += openEndSmooth * (-0.93 * tail.AtEnd - reflected);
            tail.Send(outlet - tail.AtStart, reflected);

            // We don't hear the flow itself, but how fast it changes.
            OutFlow = (tail.AtEnd - reflected) / tail.Impedance;
            double change = (OutFlow - lastFlow) * stepsPerSecond;
            lastFlow = OutFlow;
            return change * 1.2 / (4 * Math.PI);
        }
    }
}
