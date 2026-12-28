using System;

namespace BraapSynth
{
    /// <summary>The clutch, the gears, and the motorcycle that the engine has to push.</summary>
    internal unsafe struct Gearbox
    {
        private readonly int gearCount;
        private readonly float* gears;
        private readonly float wheelRadius, massKg, dragArea, idleRpm;
        private readonly double strongestClutch;
        private double shiftTime;

        /// <summary>0 is neutral.</summary>
        public int Gear { get; private set; }
        /// <summary>Speed of the motorcycle in meters per second.</summary>
        public double Speed { get; private set; }
        /// <summary>Force of the brakes, 0 to 1.</summary>
        public double Brake;
        /// <summary>True while the rider shifts up and closes the throttle for a moment.</summary>
        public bool ShiftingUp { get { return shiftTime > 0; } }
        /// <summary>True while the rider shifts down and opens the throttle for a moment.</summary>
        public bool ShiftingDown { get { return shiftTime < 0; } }

        public Gearbox(EnginePreset preset, ref EngineMemory memory) : this()
        {
            gearCount = preset.gears.Length;
            gears = memory.Take<float>(gearCount);
            for (int i = 0; i < gearCount; i++) gears[i] = preset.gears[i];
            wheelRadius = preset.wheelRadius;
            massKg = preset.massKg;
            dragArea = preset.dragArea;
            idleRpm = preset.idleRpm;
            // Strong enough for about 20 newton meters for each 100 cubic centimeters.
            strongestClutch = 0.2 * preset.DisplacementCc();
        }

        public void ContinueFrom(in Gearbox other)
        {
            Gear = Math.Min(other.Gear, gearCount);
            Speed = other.Speed;
        }

        public void Shift(int gear)
        {
            gear = Math.Max(0, Math.Min(gearCount, gear));
            if (gear == Gear) return;
            if (Gear > 0 && gear > 0) shiftTime = gear > Gear ? 0.16 : -0.16;
            Gear = gear;
        }

        /// <summary>
        /// Finishes a gear change after a moment. This has to run in every step, also when a game
        /// gives the speed, or else the throttle would stay closed after the first change.
        /// </summary>
        public void PassTime(double time)
        {
            if (shiftTime > 0) shiftTime = Math.Max(0, shiftTime - time);
            if (shiftTime < 0) shiftTime = Math.Min(0, shiftTime + time);
        }

        /// <summary>Moves the motorcycle one step on and returns how strongly it holds the engine back.</summary>
        /// <param name="engineTurning">Speed of the crankshaft in radians per second.</param>
        public double Step(double engineTurning, double time)
        {
            double clutch = 0;
            double push = 0;
            if (Gear > 0 && shiftTime == 0)
            {
                double ratio = gears[Gear - 1];
                double slip = engineTurning - Speed / wheelRadius * ratio;

                // The clutch lets go before the engine stalls, like a careful rider.
                double idle = idleRpm * Math.PI / 30;
                double grip = Math.Max(0, Math.Min(1, (engineTurning - 1.05 * idle) / (1.2 * idle)));
                double limit = strongestClutch * grip;
                clutch = Math.Max(-limit, Math.Min(limit, slip * strongestClutch / 12));
                push = clutch * ratio / wheelRadius;
            }

            double drag = 0.6 * dragArea * Speed * Speed + 0.018 * massKg * 9.81;
            drag += Brake * 7 * massKg;
            Speed = Math.Max(0, Speed + (push - drag) / massKg * time);
            return clutch;
        }
    }
}
