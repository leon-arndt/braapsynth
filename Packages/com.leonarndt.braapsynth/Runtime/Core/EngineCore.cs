using System;

namespace BraapSynth
{
    /// <summary>
    /// The whole running engine as plain numbers, without a single class.
    /// That way the sound thread of a game can run it, and Unity can translate it into very fast code.
    /// Normal programs use EngineSound, which looks after one of these.
    /// </summary>
    internal unsafe struct EngineCore
    {
        // The gas moves fast, so we calculate twice for each sample that we hear.
        private const int StepsPerSample = 2;

        private EngineMemory memory;

        // Numbers from the preset
        private float strokeMm, friction, inertia, sparkAdvance, idleRpm, redlineRpm, limiterRpm;
        private float tailMm, pops, gasNoise, exhaustVolume, intakeVolume, mechanicalVolume;
        private float displacementCc;

        // The parts
        private int cylinderCount, exhaustCount;
        private Cylinder* cylinders;
        private Manifold* manifolds;
        private Exhaust* exhausts;
        private int* exhaustOf;
        private int* headerOf;
        private double* lastPressure;
        private MetalSound metal;
        private Gearbox gearbox;
        private Dice dice;
        private double time;
        private double throttleArea;

        // The crankshaft
        private double angle;
        private double turning;
        private double smoothThrottle;
        private double idleAir;
        private double usualIdleAir;
        private double smoothRpm;
        private bool limiterCutsSpark;
        private double followTurning;

        // The sound
        private double lastIntakeFlow, intakeLow, intakeLower;
        private double noise, chain;
        private double unburnedFuel;
        private double steadyPart;
        private double loudness;
        private double gain;
        private int untilNextGain;
        private double peak;
        private double fadeIn;
        private double halfA, halfB;
        private double averageTorque;

        // Wishes from outside. EngineSound explains them.
        public float Throttle, Brake, Volume, Leveling;
        public bool Running;

        public int SampleRate { get; private set; }
        public float Rpm { get { return (float)smoothRpm; } }
        public float Torque { get { return (float)averageTorque; } }
        public int Gear { get { return gearbox.Gear; } }
        public float SpeedKmh { get { return (float)(gearbox.Speed * 3.6); } }

        /// <summary>Builds an engine in its own memory. Every engine needs a Destroy at the end.</summary>
        public static EngineCore* Create(EnginePreset preset, int sampleRate, int seed)
        {
            var memory = new EngineMemory();
            EngineCore* engine = memory.Take<EngineCore>(1);
            engine->Build(preset, sampleRate, seed, ref memory);
            engine->memory = memory;
            return engine;
        }

        public static void Destroy(EngineCore* engine)
        {
            if (engine == null) return;
            // The note about the memory is inside that memory, so take it out first.
            EngineMemory memory = engine->memory;
            memory.GiveBackAll();
        }

        private void Build(EnginePreset preset, int sampleRate, int seed, ref EngineMemory memory)
        {
            SampleRate = sampleRate;
            dice = new Dice(seed);
            double rate = sampleRate * StepsPerSample;
            time = 1 / rate;

            strokeMm = preset.strokeMm;
            friction = preset.friction;
            inertia = preset.inertia;
            sparkAdvance = preset.sparkAdvance;
            idleRpm = preset.idleRpm;
            redlineRpm = preset.redlineRpm;
            limiterRpm = preset.limiterRpm;
            tailMm = preset.tailMm;
            pops = preset.pops;
            gasNoise = preset.gasNoise;
            exhaustVolume = preset.exhaustVolume;
            intakeVolume = preset.intakeVolume;
            mechanicalVolume = preset.mechanicalVolume;
            displacementCc = preset.DisplacementCc();

            Running = true;
            Volume = 1;
            Leveling = 0.6f;
            loudness = 0.02;
            followTurning = -1;

            cylinderCount = preset.cylinders.Length;
            cylinders = memory.Take<Cylinder>(cylinderCount);
            manifolds = memory.Take<Manifold>(cylinderCount);
            exhaustOf = memory.Take<int>(cylinderCount);
            headerOf = memory.Take<int>(cylinderCount);
            lastPressure = memory.Take<double>(cylinderCount);
            for (int i = 0; i < cylinderCount; i++)
            {
                cylinders[i] = new Cylinder(preset, preset.cylinders[i].fireAngle);
                manifolds[i] = new Manifold(preset.manifoldCc / 1e6);
                lastPressure[i] = cylinders[i].Pressure;
            }

            double pipeTemperature = preset.gasTemperatureC + 273;
            double gasDensity = Cylinder.AirPressure / (Cylinder.GasConstant * pipeTemperature);
            double soundSpeed = Math.Sqrt(Cylinder.HeatRatio * Cylinder.GasConstant * pipeTemperature);
            BuildExhausts(preset, gasDensity, soundSpeed, rate, ref memory);
            metal = new MetalSound(preset.mechanicalPitch, rate, ref memory);
            gearbox = new Gearbox(preset, ref memory);

            throttleArea = 0.75 * Math.PI / 4 * preset.throttleMm * preset.throttleMm / 1e6;

            // The idle screw lets in enough air to fill a cylinder to about a third.
            double airPerCycle = 0.35 * 1.2 * displacementCc / cylinderCount / 1e6;
            usualIdleAir = airPerCycle * preset.idleRpm / 120 / (0.67 * Math.Sqrt(Cylinder.AirPressure * 1.2));
            idleAir = usualIdleAir;
        }

        private void BuildExhausts(EnginePreset preset, double gasDensity, double soundSpeed, double rate,
                                   ref EngineMemory memory)
        {
            exhaustCount = 1;
            foreach (CylinderPreset cylinder in preset.cylinders)
                exhaustCount = Math.Max(exhaustCount, cylinder.exhaust + 1);

            exhausts = memory.Take<Exhaust>(exhaustCount);
            for (int e = 0; e < exhaustCount; e++)
            {
                var lengths = new System.Collections.Generic.List<double>();
                for (int i = 0; i < cylinderCount; i++)
                {
                    if (preset.cylinders[i].exhaust != e) continue;
                    exhaustOf[i] = e;
                    headerOf[i] = lengths.Count;
                    lengths.Add(preset.cylinders[i].headerLength);
                }
                exhausts[e] = new Exhaust(preset, lengths.ToArray(), gasDensity, soundSpeed, rate, ref memory);
            }
        }

        public void ShiftTo(int gear)
        {
            gearbox.Shift(gear);
        }

        public void Follow(float rpm, float throttle)
        {
            followTurning = Math.Max(0, rpm) * Math.PI / 30;
            Throttle = throttle;
        }

        public void StopFollowing()
        {
            followTurning = -1;
        }

        public void ContinueFrom(in EngineCore other)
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

        /// <summary>Returns the next sample of the sound, -1 to 1.</summary>
        public float Next()
        {
            double sum = 0;
            for (int step = 0; step < StepsPerSample; step++)
            {
                // Two soft filters remove tones that are too high for the sample rate.
                halfA += 0.62 * (Step() - halfA);
                halfB += 0.62 * (halfA - halfB);
                sum += halfB;
            }
            return (float)Master(sum / StepsPerSample);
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

            for (int e = 0; e < exhaustCount; e++) exhausts[e].Arrive();

            // Slow engines need a late spark, fast engines an early one.
            double advance = 4 + (sparkAdvance - 4) * Math.Min(1, smoothRpm / (0.35 * redlineRpm));

            // 1. The gas in every cylinder
            double gasTorque = 0;
            double intakeFlow = 0;
            double knock = 0;
            double nudge = Math.Max(-0.5, Math.Min(0.5, 1 - smoothRpm / idleRpm));
            double area = throttleArea * throttle + idleAir * (1 + nudge);
            for (int i = 0; i < cylinderCount; i++)
            {
                // "ref" means: work on the cylinder itself, not on a copy.
                ref Cylinder cylinder = ref cylinders[i];
                cylinder.SparkAdvance = advance;
                intakeFlow += manifolds[i].Breathe(area, time);
                cylinder.Step(angle, turn, time, spark, ref manifolds[i], ref exhausts[exhaustOf[i]], headerOf[i], ref dice);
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
            return ExhaustSound() * exhaustVolume
                 + IntakeSound(intakeFlow) * intakeVolume
                 + MechanicalSound(knock) * mechanicalVolume;
        }

        private double MoveThrottle()
        {
            double wanted = Math.Max(0, Math.Min(1, Throttle));
            if (gearbox.ShiftingUp) wanted = 0;
            if (gearbox.ShiftingDown) wanted = Math.Max(wanted, 0.35);
            smoothThrottle += (wanted - smoothThrottle) * time / 0.025;

            // The idle screw: a little more air when too slow, a little less when too fast.
            double tooSlow = 1 - smoothRpm / idleRpm;
            if (tooSlow < -0.7) idleAir += (usualIdleAir - idleAir) * time;
            else if (smoothThrottle < 0.02) idleAir += tooSlow * usualIdleAir * time;
            idleAir = Math.Max(0.4 * usualIdleAir, Math.Min(3 * usualIdleAir, idleAir));
            // A butterfly valve opens slowly at first.
            return smoothThrottle * Math.Sqrt(smoothThrottle);
        }

        private bool LimiterCuts()
        {
            if (smoothRpm > limiterRpm) limiterCutsSpark = true;
            if (smoothRpm < limiterRpm - 150) limiterCutsSpark = false;
            return limiterCutsSpark;
        }

        private void TurnCrankshaft(double gasTorque)
        {
            // Friction grows with speed: oil, bearings, and the piston rings.
            double liters = displacementCc / 1000;
            double pistonSpeed = strokeMm / 1000 * turning / Math.PI;
            double frictionPressure = (0.55 + 0.055 * pistonSpeed + 0.0022 * pistonSpeed * pistonSpeed) * 1e5;
            double resistance = friction * frictionPressure * liters / 1000 / (4 * Math.PI);
            if (turning < 1) resistance = 0;

            double load;
            gearbox.Brake = Brake;
            gearbox.PassTime(time);
            if (followTurning >= 0)
            {
                // Follow the game quickly, but keep the small wobble of each stroke.
                load = averageTorque + (turning - followTurning) * inertia / 0.02;
            }
            else
            {
                load = gearbox.Step(turning, time);
                // The electric starter is strong but slow. It lets go as soon as the engine is faster.
                double starterTurning = 0.33 * idleRpm * Math.PI / 30;
                if (Running && turning < starterTurning)
                    load -= 0.5 * displacementCc * Math.Min(1, 2 * (1 - turning / starterTurning));
            }

            double left = gasTorque - resistance;
            turning = Math.Max(0, turning + (left - load) / inertia * time);
            smoothRpm += (turning * 30 / Math.PI - smoothRpm) * time / 0.06;
            averageTorque += (left - averageTorque) * time / 0.25;
        }

        private double ExhaustSound()
        {
            double sound = 0;
            for (int e = 0; e < exhaustCount; e++)
            {
                ref Exhaust exhaust = ref exhausts[e];
                Afterfire(ref exhaust);
                sound += exhaust.Step();

                // Gas that rushes out of a narrow pipe hisses, and more so the faster it is.
                double tail = tailMm / 1000.0;
                double speed = Math.Abs(exhaust.OutFlow) / (Math.PI / 4 * tail * tail);
                sound += noise * gasNoise * speed * speed * 0.00016;
            }
            return sound;
        }

        /// <summary>Fuel that did not burn in the engine sometimes burns in the hot pipe.</summary>
        private void Afterfire(ref Exhaust exhaust)
        {
            unburnedFuel *= 1 - time / 0.15;
            double oneFilling = displacementCc / cylinderCount * 1.2e-6;
            double amount = Math.Min(1.5, unburnedFuel / oneFilling);
            if (amount < 0.12 || turning < 1.8 * idleRpm * Math.PI / 30) return;
            if (dice.Roll() > pops * amount * 60 * time) return;
            exhaust.Pop(amount * (0.3 + 0.7 * dice.Roll()) * 45000);
            unburnedFuel *= 0.3;
        }

        private double IntakeSound(double flow)
        {
            // Like the exhaust: we hear how fast the flow changes. The air box swallows the high tones.
            double change = (flow - lastIntakeFlow) / time;
            lastIntakeFlow = flow;
            double sound = change * 1.2 / (4 * Math.PI) + noise * Math.Abs(flow) * 14 * gasNoise;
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
