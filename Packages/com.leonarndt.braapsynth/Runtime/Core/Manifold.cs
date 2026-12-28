using System;

namespace BraapSynth
{
    /// <summary>The space between the throttle and the intake valves.</summary>
    internal struct Manifold
    {
        private const double Temperature = 305;
        private readonly double volume;
        private double mass, burnedMass;

        public Manifold(double volume)
        {
            this.volume = volume;
            mass = Cylinder.AirPressure * volume / (Cylinder.GasConstant * Temperature);
            burnedMass = 0;
        }

        public double Pressure
        {
            get { return mass * Cylinder.GasConstant * Temperature / volume; }
        }

        public double BurnedPart
        {
            get { return burnedMass / mass; }
        }

        public double Softness(double time)
        {
            return Cylinder.GasConstant * Temperature * time / volume;
        }

        public void Take(double moved)
        {
            moved = Math.Min(moved, mass * 0.5);
            burnedMass -= moved * BurnedPart;
            mass -= moved;
        }

        public void Give(double moved, double burnedPart)
        {
            burnedMass += moved * burnedPart;
            mass += moved;
        }

        /// <summary>Lets air in through the throttle. Returns the flow in cubic meters per second.</summary>
        public double Breathe(double throttleArea, double time)
        {
            const double airDensity = 1.2;
            double difference = Cylinder.AirPressure - Pressure;
            double density = difference >= 0 ? airDensity : Pressure / (Cylinder.GasConstant * Temperature);
            double before = Math.Max(Pressure, Cylinder.AirPressure);
            double flow = Orifice.Flow(Math.Abs(difference), before, density, throttleArea, Softness(time));
            if (difference >= 0) Give(flow * time, 0);
            else
            {
                Take(flow * time);
                flow = -flow;
            }
            return flow / airDensity;
        }
    }
}
