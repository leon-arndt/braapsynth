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
    public sealed unsafe class EngineSound
    {
        private readonly EnginePreset preset;
        private readonly EngineCore* core;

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
        public float Rpm { get; private set; }
        /// <summary>Force that the gas and the friction leave over, in newton meters, averaged.</summary>
        public float Torque { get; private set; }
        /// <summary>Power at the crankshaft in kilowatts, averaged.</summary>
        public float PowerKw { get { return (float)(Torque * Rpm * Math.PI / 30 / 1000); } }
        /// <summary>0 is neutral.</summary>
        public int Gear { get; private set; }
        /// <summary>Speed of the motorcycle in kilometers per hour.</summary>
        public float SpeedKmh { get; private set; }
        public EnginePreset Preset { get { return preset; } }

        /// <param name="seed">The same number always gives exactly the same sound.</param>
        public EngineSound(EnginePreset preset, int sampleRate, int seed = 1)
        {
            this.preset = preset;
            core = EngineCore.Create(preset, sampleRate, seed);
        }

        // C# calls this when nobody uses the engine anymore.
        ~EngineSound()
        {
            EngineCore.Destroy(core);
        }

        /// <summary>Changes the gear. 0 is neutral. The engine cuts out or blips for a moment.</summary>
        public void ShiftTo(int gear)
        {
            core->ShiftTo(gear);
            ReadGauges();
        }

        /// <summary>For games: the engine follows this speed instead of finding its own.</summary>
        public void Follow(float rpm, float throttle)
        {
            Throttle = throttle;
            core->Follow(rpm, throttle);
            GC.KeepAlive(this);
        }

        /// <summary>The engine finds its own speed again.</summary>
        public void StopFollowing()
        {
            core->StopFollowing();
            GC.KeepAlive(this);
        }

        /// <summary>Takes over the speed and the gear of another engine, for example after changing the muffler.</summary>
        public void ContinueFrom(EngineSound other)
        {
            core->ContinueFrom(in *other.core);
            GC.KeepAlive(other);
            Throttle = other.Throttle;
            Brake = other.Brake;
            Running = other.Running;
            Volume = other.Volume;
            Leveling = other.Leveling;
            ReadGauges();
        }

        /// <summary>Fills this part of the buffer with sound (one channel, -1 to 1).</summary>
        public void Render(float[] buffer, int offset, int count)
        {
            core->Throttle = Throttle;
            core->Brake = Brake;
            core->Running = Running;
            core->Volume = Volume;
            core->Leveling = Leveling;
            for (int i = 0; i < count; i++) buffer[offset + i] = core->Next();
            ReadGauges();
        }

        private void ReadGauges()
        {
            Rpm = core->Rpm;
            Torque = core->Torque;
            Gear = core->Gear;
            SpeedKmh = core->SpeedKmh;
            // The memory must not be given back while we still read from it.
            GC.KeepAlive(this);
        }
    }
}
