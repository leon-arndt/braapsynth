using System;

namespace BraapSynth
{
    /// <summary>
    /// A running motorcycle engine that you can listen to.
    ///
    /// Tool or toy: set Throttle, call ShiftTo, and the engine finds its own speed.
    /// Game: call Follow with the speed that your game already knows.
    /// Either way, call Render to get the sound.
    /// </summary>
    public sealed class EngineSound
    {
        // The gas moves fast, so we calculate twice for each sample that we hear.
        private const int StepsPerSample = 2;

        private readonly EnginePreset preset;
        private readonly Dice dice;
        private readonly Cylinder[] cylinders;
        private readonly int[] exhaustOf;
        private readonly int[] headerOf;
        private readonly Exhaust[] exhausts;
        private readonly Manifold[] manifolds;
        private readonly MetalSound metal;
        private readonly Gearbox gearbox;
        private readonly double time;
        private readonly double throttleArea;

        // The crankshaft
        private double angle;
        private double turning;
        private double smoothThrottle;
        private double idleAir;
        private readonly double usualIdleAir;
        private double smoothRpm;
        private bool limiterCutsSpark;
        private double followTurning = -1;

        // The sound
        private double lastIntakeFlow, intakeLow, intakeLower;
        private double noise, chain;
        private double unburnedFuel;
        private double steadyPart;
        private double loudness = 0.02;
        private double gain;
        private int untilNextGain;
        private double peak;
        private double fadeIn;
        private double halfA, halfB;
        private double averageTorque;
        private readonly double[] lastPressure;

        /// <summary>How far the throttle is open, 0 to 1.</summary>
        public float Throttle;
        /// <summary>False stops the spark, so the engine dies.</summary>
        public bool Running = true;
        /// <summary>Loudness of everything, 0 to 1.</summary>
        public float Volume = 1f;
        /// <summary>
        /// How much quiet and loud moments are brought together. 0 is like real life,
        /// where full throttle is far louder than idling. 1 makes everything equally loud.
        /// </summary>
        public float Leveling = 0.6f;
        /// <summary>Force of the brakes, 0 to 1.</summary>
        public float Brake;

        /// <summary>Engine speed in turns per minute, without the small wobble of each stroke.</summary>
        public float Rpm { get { return (float)smoothRpm; } }
        /// <summary>Force that the gas and the friction leave over, in newton meters, averaged.</summary>
        public float Torque { get { return (float)averageTorque; } }
        /// <summary>Power at the crankshaft in kilowatts, averaged.</summary>
        public float PowerKw { get { return (float)(averageTorque * smoothRpm * Math.PI / 30 / 1000); } }
        /// <summary>0 is neutral.</summary>
        public int Gear { get { return gearbox.Gear; } }
        /// <summary>Speed of the motorcycle in kilometers per hour.</summary>
        public float SpeedKmh { get { return (float)(gearbox.Speed * 3.6); } }
        public EnginePreset Preset { get { return preset; } }

        /// <param name="seed">The same number always gives exactly the same sound.</param>
        public EngineSound(EnginePreset preset, int sampleRate, int seed = 1)
        {
            this.preset = preset;
            dice = new Dice(seed);
            double rate = sampleRate * StepsPerSample;
            time = 1 / rate;

            int count = preset.cylinders.Length;
            cylinders = new Cylinder[count];
            exhaustOf = new int[count];
            headerOf = new int[count];
            manifolds = new Manifold[count];
            lastPressure = new double[count];
            for (int i = 0; i < count; i++)
            {
                cylinders[i] = new Cylinder(preset, preset.cylinders[i].fireAngle, dice);
                manifolds[i] = new Manifold(preset.manifoldCc / 1e6);
                lastPressure[i] = cylinders[i].Pressure;
            }

            double pipeTemperature = preset.gasTemperatureC + 273;
            double gasDensity = Cylinder.AirPressure / (Cylinder.GasConstant * pipeTemperature);
            double soundSpeed = Math.Sqrt(Cylinder.HeatRatio * Cylinder.GasConstant * pipeTemperature);
            exhausts = BuildExhausts(gasDensity, soundSpeed, rate);
            metal = new MetalSound(preset.mechanicalPitch, rate);
            gearbox = new Gearbox(preset);

            throttleArea = 0.75 * Math.PI / 4 * preset.throttleMm * preset.throttleMm / 1e6;

            // The idle screw lets in enough air to fill a cylinder to about a third.
            double airPerCycle = 0.35 * 1.2 * preset.DisplacementCc() / count / 1e6;
            usualIdleAir = airPerCycle * preset.idleRpm / 120 / (0.67 * Math.Sqrt(Cylinder.AirPressure * 1.2));
            idleAir = usualIdleAir;
        }

        private Exhaust[] BuildExhausts(double gasDensity, double soundSpeed, double rate)
        {
            int exhaustCount = 1;
            foreach (CylinderPreset cylinder in preset.cylinders)
                exhaustCount = Math.Max(exhaustCount, cylinder.exhaust + 1);

            var result = new Exhaust[exhaustCount];
            for (int e = 0; e < exhaustCount; e++)
            {
                var lengths = new System.Collections.Generic.List<double>();
                for (int i = 0; i < preset.cylinders.Length; i++)
                {
                    if (preset.cylinders[i].exhaust != e) continue;
                    exhaustOf[i] = e;
                    headerOf[i] = lengths.Count;
                    lengths.Add(preset.cylinders[i].headerLength);
                }
                result[e] = new Exhaust(preset, lengths.ToArray(), gasDensity, soundSpeed, rate);
            }
            return result;
        }

        /// <summary>Changes the gear. 0 is neutral. The engine cuts out or blips for a moment.</summary>
        public void ShiftTo(int gear)
        {
            gearbox.Shift(gear);
        }

        /// <summary>For games: the engine follows this speed instead of finding its own.</summary>
        public void Follow(float rpm, float throttle)
        {
            followTurning = Math.Max(0, rpm) * Math.PI / 30;
            Throttle = throttle;
        }

        /// <summary>The engine finds its own speed again.</summary>
        public void StopFollowing()
        {
            followTurning = -1;
        }

        /// <summary>Takes over the speed and the gear of another engine, for example after changing the muffler.</summary>
        public void ContinueFrom(EngineSound other)
        {
            turning = other.turning;
            smoothRpm = other.smoothRpm;
            smoothThrottle = other.smoothThrottle;
            idleAir = usualIdleAir * other.idleAir / other.usualIdleAir;
            loudness = other.loudness;
            Throttle = other.Throttle;
            Brake = other.Brake;
            Running = other.Running;
            Volume = other.Volume;
            Leveling = other.Leveling;
            gearbox.ContinueFrom(other.gearbox);
        }

        /// <summary>Fills this part of the buffer with sound (one channel, -1 to 1).</summary>
        public void Render(float[] buffer, int offset, int count)
        {
            for (int i = 0; i < count; i++)
            {
                double sum = 0;
                for (int step = 0; step < StepsPerSample; step++)
                {
                    // Two soft filters remove tones that are too high for the sample rate.
                    halfA += 0.62 * (Step() - halfA);
                    halfB += 0.62 * (halfA - halfB);
                    sum += halfB;
                }
                buffer[offset + i] = (float)Master(sum / StepsPerSample);
            }
        }

        /// <summary>Moves the whole engine one small step on. Returns the sound in pascal at one meter.</summary>
        private double Step()
        {
            double turn = turning * time;
            angle += turn * 180 / Math.PI;
            if (angle >= 720) angle -= 720;

            double throttle = MoveThrottle();
            bool spark = Running && !LimiterCuts();
            double hiss = dice.Roll() * 2 - 1;
            noise += 0.35 * (hiss - noise);

            foreach (Exhaust exhaust in exhausts) exhaust.Arrive();

            // Slow engines need a late spark, fast engines an early one.
            double advance = 4 + (preset.sparkAdvance - 4) * Math.Min(1, smoothRpm / (0.35 * preset.redlineRpm));

            // 1. The gas in every cylinder
            double gasTorque = 0;
            double intakeFlow = 0;
            double knock = 0;
            double nudge = Math.Max(-0.5, Math.Min(0.5, 1 - smoothRpm / preset.idleRpm));
            double area = throttleArea * throttle + idleAir * (1 + nudge);
            for (int i = 0; i < cylinders.Length; i++)
            {
                Cylinder cylinder = cylinders[i];
                Exhaust exhaust = exhausts[exhaustOf[i]];
                cylinder.SparkAdvance = advance;
                intakeFlow += manifolds[i].Breathe(area, time);
                cylinder.Step(angle, turn, time, spark, manifolds[i], exhaust, headerOf[i]);
                gasTorque += cylinder.Torque;
                unburnedFuel += cylinder.UnburnedOut;

                // Valves tick when they close. The flame knocks when the pressure rises fast.
                double turns = turning / 600;
                if (cylinder.ValveClosed) knock += (0.5 + 0.5 * dice.Roll()) * 9 * turns;
                double rise = (cylinder.Pressure - lastPressure[i]) / Cylinder.AirPressure;
                lastPressure[i] = cylinder.Pressure;
                knock += rise * 0.9;
            }

            // 2. The crankshaft
            TurnCrankshaft(gasTorque);

            // 3. The sound
            return ExhaustSound() * preset.exhaustVolume
                 + IntakeSound(intakeFlow) * preset.intakeVolume
                 + MechanicalSound(knock) * preset.mechanicalVolume;
        }

        private double MoveThrottle()
        {
            double wanted = Math.Max(0, Math.Min(1, Throttle));
            if (gearbox.ShiftingUp) wanted = 0;
            if (gearbox.ShiftingDown) wanted = Math.Max(wanted, 0.35);
            smoothThrottle += (wanted - smoothThrottle) * time / 0.025;

            // The idle screw: a little more air when too slow, a little less when too fast.
            double tooSlow = 1 - smoothRpm / preset.idleRpm;
            if (tooSlow < -0.7) idleAir += (usualIdleAir - idleAir) * time;
            else if (smoothThrottle < 0.02) idleAir += tooSlow * usualIdleAir * time;
            idleAir = Math.Max(0.4 * usualIdleAir, Math.Min(3 * usualIdleAir, idleAir));
            // A butterfly valve opens slowly at first.
            return smoothThrottle * Math.Sqrt(smoothThrottle);
        }

        private bool LimiterCuts()
        {
            if (smoothRpm > preset.limiterRpm) limiterCutsSpark = true;
            if (smoothRpm < preset.limiterRpm - 150) limiterCutsSpark = false;
            return limiterCutsSpark;
        }

        private void TurnCrankshaft(double gasTorque)
        {
            // Friction grows with speed: oil, bearings, and the piston rings.
            double liters = preset.DisplacementCc() / 1000;
            double pistonSpeed = preset.strokeMm / 1000 * turning / Math.PI;
            double frictionPressure = (0.55 + 0.055 * pistonSpeed + 0.0022 * pistonSpeed * pistonSpeed) * 1e5;
            double friction = preset.friction * frictionPressure * liters / 1000 / (4 * Math.PI);
            if (turning < 1) friction = 0;

            double load;
            gearbox.Brake = Brake;
            if (followTurning >= 0)
            {
                // Follow the game quickly, but keep the small wobble of each stroke.
                load = averageTorque + (turning - followTurning) * preset.inertia / 0.02;
            }
            else
            {
                load = gearbox.Step(turning, time);
                // The electric starter is strong but slow. It lets go as soon as the engine is faster.
                double starterTurning = 0.33 * preset.idleRpm * Math.PI / 30;
                if (Running && turning < starterTurning)
                    load -= 0.5 * preset.DisplacementCc() * Math.Min(1, 2 * (1 - turning / starterTurning));
            }

            double left = gasTorque - friction;
            turning = Math.Max(0, turning + (left - load) / preset.inertia * time);
            smoothRpm += (turning * 30 / Math.PI - smoothRpm) * time / 0.06;
            averageTorque += (left - averageTorque) * time / 0.25;
        }

        private double ExhaustSound()
        {
            double sound = 0;
            foreach (Exhaust exhaust in exhausts)
            {
                Afterfire(exhaust);
                sound += exhaust.Step();

                // Gas that rushes out of a narrow pipe hisses, and more so the faster it is.
                double tail = preset.tailMm / 1000.0;
                double speed = Math.Abs(exhaust.OutFlow) / (Math.PI / 4 * tail * tail);
                sound += noise * preset.gasNoise * speed * speed * 0.00016;
            }
            return sound;
        }

        /// <summary>Fuel that did not burn in the engine sometimes burns in the hot pipe.</summary>
        private void Afterfire(Exhaust exhaust)
        {
            unburnedFuel *= 1 - time / 0.15;
            double oneFilling = preset.DisplacementCc() / cylinders.Length * 1.2e-6;
            double amount = Math.Min(1.5, unburnedFuel / oneFilling);
            if (amount < 0.12 || turning < 1.8 * preset.idleRpm * Math.PI / 30) return;
            if (dice.Roll() > preset.pops * amount * 60 * time) return;
            exhaust.Pop(amount * (0.3 + 0.7 * dice.Roll()) * 45000);
            unburnedFuel *= 0.3;
        }

        private double IntakeSound(double flow)
        {
            // Like the exhaust: we hear how fast the flow changes. The air box swallows the high tones.
            double change = (flow - lastIntakeFlow) / time;
            lastIntakeFlow = flow;
            double sound = change * 1.2 / (4 * Math.PI) + noise * Math.Abs(flow) * 14 * preset.gasNoise;
            intakeLow += 0.075 * (sound - intakeLow);
            intakeLower += 0.075 * (intakeLow - intakeLower);
            return intakeLower;
        }

        private double MechanicalSound(double knock)
        {
            // The cam chain whirrs: noise that swells with every tooth of the sprocket.
            chain += turning * time * 17;
            if (chain > 2 * Math.PI) chain -= 2 * Math.PI;
            double whirr = noise * (1 + Math.Cos(chain)) * 0.11 * Math.Min(1.5, turning / 600);
            return metal.Step(knock * 0.1 + whirr) * 0.16;
        }

        /// <summary>The microphone and the volume knob.</summary>
        private double Master(double sound)
        {
            // Remove the steady part of the pressure, which nobody can hear.
            steadyPart += 0.0025 * (sound - steadyPart);
            sound -= steadyPart;

            // Follow the loudness slowly and even it out.
            double sampleTime = time * StepsPerSample;
            double speed = Math.Abs(sound) > loudness ? 0.05 : 0.45;
            loudness += (Math.Abs(sound) - loudness) * sampleTime / speed;
            if (--untilNextGain <= 0)
            {
                gain = 0.17 / Math.Pow(Math.Max(0.004, loudness), Leveling);
                untilNextGain = 16;
            }
            sound *= gain;

            // When a peak gets too loud, turn everything down for a moment instead of cutting the peak.
            peak = Math.Max(Math.Abs(sound), peak * (1 - sampleTime / 0.08));
            if (peak > 0.7) sound *= 0.7 / peak;

            // The first moment fades in, so that nothing clicks.
            fadeIn = Math.Min(1, fadeIn + sampleTime / 0.02);
            return sound * 1.25 * fadeIn * Volume;
        }
    }
}
