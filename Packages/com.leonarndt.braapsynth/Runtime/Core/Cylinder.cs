using System;

namespace BraapSynth
{
    /// <summary>
    /// The gas inside one cylinder. It follows the four strokes: intake, compression, power, exhaust.
    /// Angle 0 is the moment when the piston is at the top and the gas burns.
    /// </summary>
    internal struct Cylinder
    {
        // Gas constants, in standard units (joule, kilogram, kelvin).
        public const double GasConstant = 287;
        public const double HeatRatio = 1.33;
        public const double AirPressure = 101325;
        private const double HeatAtVolume = GasConstant / (HeatRatio - 1);
        private const double HeatAtPressure = HeatAtVolume + GasConstant;
        private const double FreshTemperature = 305;
        private const double WallTemperature = 450;
        /// <summary>Energy in one kilogram of air mixed with fuel.</summary>
        private const double FuelEnergy = 2.75e6;

        private readonly float boreMm, intakeValveCm2, exhaustValveCm2, unevenness;
        private readonly double pistonArea, crankRadius, rodLength, smallestVolume;
        private readonly double intakeOpens, intakeLasts, exhaustOpens, exhaustLasts;
        private readonly double pipeTemperature;

        private double mass, burnedMass, energy;
        private double burnStart, burnLength, burnEnergy, burnedSoFar;
        private bool lit;

        public readonly double FireAngle;
        /// <summary>How many degrees before the top the spark comes.</summary>
        public double SparkAdvance;

        public double Pressure { get; private set; }
        /// <summary>Turning force on the crankshaft, in newton meters.</summary>
        public double Torque { get; private set; }
        /// <summary>True in the one step in which a valve closes. We hear that as a tick.</summary>
        public bool ValveClosed { get; private set; }
        /// <summary>Fuel that left the cylinder without burning, in this step.</summary>
        public double UnburnedOut { get; private set; }

        private double lastAngle;

        public Cylinder(EnginePreset preset, double fireAngle) : this()
        {
            boreMm = preset.boreMm;
            intakeValveCm2 = preset.intakeValveCm2;
            exhaustValveCm2 = preset.exhaustValveCm2;
            unevenness = preset.unevenness;
            FireAngle = fireAngle;
            SparkAdvance = 10;

            double bore = preset.boreMm / 1000.0;
            double stroke = preset.strokeMm / 1000.0;
            pistonArea = Math.PI / 4 * bore * bore;
            crankRadius = stroke / 2;
            rodLength = preset.rodLengthMm / 1000.0;
            smallestVolume = pistonArea * stroke / (preset.compressionRatio - 1);
            pipeTemperature = preset.gasTemperatureC + 273;

            // The four strokes: power 0 to 180, exhaust 180 to 360, intake 360 to 540, compression 540 to 720.
            exhaustOpens = 180 - preset.exhaustOpensBeforeBottom;
            exhaustLasts = 360 + preset.exhaustClosesAfterTop - exhaustOpens;
            intakeOpens = 360 - preset.intakeOpensBeforeTop;
            intakeLasts = 540 + preset.intakeClosesAfterBottom - intakeOpens;

            // Before the start, every cylinder holds air at normal pressure.
            lastAngle = (720 - fireAngle) % 720;
            double volume = VolumeAt(lastAngle * Math.PI / 180);
            mass = AirPressure * volume / (GasConstant * FreshTemperature);
            Pressure = AirPressure;
            burnedMass = mass * 0.5;
            energy = mass * HeatAtVolume * FreshTemperature;
        }

        /// <summary>Moves the gas one small time step on.</summary>
        /// <param name="crankAngle">Angle of the crankshaft, 0 to 720 degrees.</param>
        /// <param name="turn">How far the crankshaft turns in this step, in radians.</param>
        public void Step(double crankAngle, double turn, double time, bool spark,
                         ref Manifold manifold, ref Exhaust exhaust, int header, ref Dice dice)
        {
            double angle = crankAngle - FireAngle;
            if (angle < 0) angle += 720;

            // Where is the piston, and how fast does the space change?
            double radians = angle * Math.PI / 180;
            double sin = Math.Sin(radians), cos = Math.Cos(radians);
            double rod = Math.Sqrt(rodLength * rodLength - crankRadius * crankRadius * sin * sin);
            double volume = smallestVolume + pistonArea * (crankRadius * (1 - cos) + rodLength - rod);
            double volumePerRadian = pistonArea * crankRadius * sin * (1 + crankRadius * cos / rod);

            double temperature = energy / (mass * HeatAtVolume);
            Pressure = mass * GasConstant * temperature / volume;

            energy -= Pressure * volumePerRadian * turn;
            energy += Burn(angle, spark, ref dice);
            double wallArea = 2 * pistonArea + 4 * volume / (boreMm / 1000.0);
            energy -= (150 + 0.0004 * Pressure) * wallArea * (temperature - WallTemperature) * time;

            // How much the pressure drops when a kilogram per second leaves during this step.
            double softness = HeatRatio * GasConstant * temperature * time / volume;

            double intakeArea = ValveArea(angle, intakeOpens, intakeLasts, intakeValveCm2);
            if (intakeArea > 0) FlowIn(intakeArea, temperature, softness, time, ref manifold);

            UnburnedOut = 0;
            double exhaustArea = ValveArea(angle, exhaustOpens, exhaustLasts, exhaustValveCm2);
            if (exhaustArea > 0) FlowOut(exhaustArea, temperature, softness, time, ref exhaust, header);
            else exhaust.Blow(header, 0);

            ValveClosed = Passed(angle, intakeOpens + intakeLasts) || Passed(angle, exhaustOpens + exhaustLasts);
            lastAngle = angle;

            // Rounding must never leave the cylinder empty or colder than ice.
            if (mass < 1e-8) mass = 1e-8;
            burnedMass = Math.Max(0, Math.Min(mass, burnedMass));
            energy = Math.Max(energy, mass * HeatAtVolume * 200);

            Torque = (Pressure - AirPressure) * volumePerRadian;
        }

        private double VolumeAt(double radians)
        {
            double sin = Math.Sin(radians);
            double rod = Math.Sqrt(rodLength * rodLength - crankRadius * crankRadius * sin * sin);
            return smallestVolume + pistonArea * (crankRadius * (1 - Math.Cos(radians)) + rodLength - rod);
        }

        /// <summary>Returns the heat that the flame gives in this step.</summary>
        private double Burn(double angle, bool spark, ref Dice dice)
        {
            if (Passed(angle, 720 - SparkAdvance)) Ignite(spark, ref dice);
            if (!lit) return 0;

            double sinceSpark = angle - burnStart;
            if (sinceSpark < 0) sinceSpark += 720;
            double part = sinceSpark / burnLength;
            if (part >= 1.2)
            {
                lit = false;
                burnedMass = mass;
                return 0;
            }
            // The flame starts slowly, spreads fast, and dies out slowly (the Wiebe curve).
            double burned = 1 - Math.Exp(-5 * part * part * part);
            double heat = (burned - burnedSoFar) * burnEnergy;
            burnedSoFar = burned;
            return heat;
        }

        private void Ignite(bool spark, ref Dice dice)
        {
            lit = false;
            if (!spark) return;

            // Old exhaust gas in the mix makes the flame weak and irregular. That is why idling sounds uneven.
            double old = burnedMass / mass;
            double chance = dice.Roll() - 0.5;
            double strength = Math.Min(1, (0.72 - old) / 0.25);
            strength *= 1 - (chance + 0.5) * unevenness * Math.Min(1, 0.12 + 1.8 * old);
            if (strength < 0.12) return;

            lit = true;
            burnStart = 720 - SparkAdvance;
            burnLength = 44 + 70 * old + chance * 30 * unevenness;
            burnEnergy = (mass - burnedMass) * FuelEnergy * 0.9 * strength;
            burnedSoFar = 0;
        }

        private void FlowIn(double area, double temperature, double softness, double time, ref Manifold manifold)
        {
            double difference = manifold.Pressure - Pressure;
            double resistance = softness + manifold.Softness(time);
            if (difference >= 0)
            {
                double density = manifold.Pressure / (GasConstant * FreshTemperature);
                double moved = Orifice.Flow(difference, manifold.Pressure, density, area, resistance) * time;
                mass += moved;
                burnedMass += moved * manifold.BurnedPart;
                energy += moved * HeatAtPressure * FreshTemperature;
                manifold.Take(moved);
            }
            else
            {
                double density = Pressure / (GasConstant * temperature);
                double moved = Orifice.Flow(-difference, Pressure, density, area, resistance) * time;
                moved = Math.Min(moved, mass * 0.3);
                double old = burnedMass / mass;
                Remove(moved, temperature);
                manifold.Give(moved, old);
            }
        }

        private void FlowOut(double area, double temperature, double softness, double time,
                             ref Exhaust exhaust, int header)
        {
            double pipeDensity = AirPressure / (GasConstant * pipeTemperature);
            double difference = Pressure - AirPressure - exhaust.PressureAtValve(header);
            double resistance = softness + exhaust.ImpedanceAtValve(header) / pipeDensity;
            double flow;
            if (difference >= 0)
            {
                double density = Pressure / (GasConstant * temperature);
                flow = Orifice.Flow(difference, Pressure, density, area, resistance);
                double moved = Math.Min(flow * time, mass * 0.3);
                UnburnedOut = moved * (1 - burnedMass / mass);
                Remove(moved, temperature);
            }
            else
            {
                // The pipe pushes old gas back into the cylinder.
                flow = -Orifice.Flow(-difference, AirPressure, pipeDensity, area, resistance);
                double moved = -flow * time;
                mass += moved;
                burnedMass += moved;
                energy += moved * HeatAtPressure * pipeTemperature;
            }
            exhaust.Blow(header, flow / pipeDensity);
        }

        private void Remove(double moved, double temperature)
        {
            burnedMass -= moved * burnedMass / mass;
            mass -= moved;
            energy -= moved * HeatAtPressure * temperature;
        }

        /// <summary>True if the crankshaft moved past this angle in the last step.</summary>
        private bool Passed(double angle, double mark)
        {
            return lastAngle < mark && angle >= mark && angle - lastAngle < 360;
        }

        private static double ValveArea(double angle, double opens, double lasts, double cm2)
        {
            double part = (angle - opens) / lasts;
            if (part <= 0 || part >= 1) return 0;
            double lift = Math.Sin(Math.PI * part);
            return Math.Min(1, 1.25 * lift * lift) * cm2 / 10000;
        }
    }
}
