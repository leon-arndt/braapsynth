using System;

namespace BraapSynth
{
    /// <summary>One cylinder: when it fires, and which exhaust it blows into.</summary>
    [Serializable]
    public class CylinderPreset
    {
        /// <summary>When it fires, in crank degrees. One full cycle has 720 degrees.</summary>
        public float fireAngle;

        /// <summary>Which exhaust it uses: 0 for the first, 1 for the second.</summary>
        public int exhaust;

        /// <summary>Length of its own pipe, from the valve to the muffler, in meters.</summary>
        public float headerLength = 0.7f;

        /// <summary>How far it leans to the side, in degrees, as in a V engine. Only for the picture.</summary>
        public float tilt;
    }

    /// <summary>
    /// Everything that makes one engine sound different from another.
    /// The JSON files in the Presets folder hold exactly these fields.
    /// </summary>
    [Serializable]
    public class EnginePreset
    {
        public string name = "Unnamed";
        public string description = "";
        /// <summary>Where the numbers come from, and which of them are guesses.</summary>
        public string sources = "";

        // The cylinders
        public CylinderPreset[] cylinders = { new CylinderPreset() };
        public float boreMm = 56.5f;
        public float strokeMm = 49.5f;
        public float rodLengthMm = 95f;
        public float compressionRatio = 10f;

        // The valves. The angles say how far before or after the piston's turning point.
        public float intakeOpensBeforeTop = 10f;
        public float intakeClosesAfterBottom = 35f;
        public float exhaustOpensBeforeBottom = 40f;
        public float exhaustClosesAfterTop = 8f;
        /// <summary>How much gas each valve really lets through, as an open area.</summary>
        public float intakeValveCm2 = 2.6f;
        public float exhaustValveCm2 = 2.0f;

        // The intake
        public float throttleMm = 24f;
        public float manifoldCc = 60f;

        // Turning
        public float inertia = 0.006f;
        public float friction = 1f;
        public float sparkAdvance = 28f;
        public float idleRpm = 1400f;
        public float redlineRpm = 9500f;
        public float limiterRpm = 10500f;

        // The exhaust
        public float headerMm = 28f;
        public float gasTemperatureC = 550f;
        public float mufflerLength = 0.4f;
        public float mufflerMm = 90f;
        /// <summary>0 is an empty can, 1 swallows nearly all high tones.</summary>
        public float mufflerDamping = 0.5f;
        public float tailLength = 0.12f;
        public float tailMm = 22f;

        // Character
        /// <summary>How much one bang differs from the next, 0 to 1.</summary>
        public float unevenness = 0.3f;
        /// <summary>Pops in the exhaust after closing the throttle, 0 to 1.</summary>
        public float pops = 0.2f;
        /// <summary>Rushing gas, 0 to 1.</summary>
        public float gasNoise = 0.4f;

        // The mix
        public float exhaustVolume = 1f;
        public float intakeVolume = 1f;
        public float mechanicalVolume = 1f;
        /// <summary>The main ringing tone of the metal, in hertz. Small engines ring higher.</summary>
        public float mechanicalPitch = 1700f;

        // The vehicle around the engine
        /// <summary>Turns of the engine for one turn of the wheel, for each gear.</summary>
        public float[] gears = { 30f, 20f, 15f, 12f, 10f };
        public float wheelRadius = 0.31f;
        public float massKg = 200f;
        public float dragArea = 0.6f;

        /// <summary>Engine size in cubic centimeters.</summary>
        public float DisplacementCc()
        {
            return (float)(Math.PI / 4 * boreMm * boreMm * strokeMm / 1000 * cylinders.Length);
        }
    }
}
