using Unity.Burst;
using Unity.IntegerTime;
using UnityEngine;
using UnityEngine.Audio;
using static UnityEngine.Audio.ProcessorInstance;

namespace BraapSynth
{
    /// <summary>
    /// A motorcycle engine for an AudioSource. Drag this component into the Generator field
    /// of an AudioSource, or write source.generator = engine and call source.Play().
    /// Then set Revs, Throttle, and Gear in every frame.
    /// </summary>
    [AddComponentMenu("Audio/Braap Engine")]
    public class BraapEngine : MonoBehaviour, IAudioGenerator
    {
        [Tooltip("An engine from the Presets folder of BraapSynth. A new one is used the next time the AudioSource starts to play.")]
        public TextAsset engine;
        [Tooltip("0 is like real life, where full throttle is far louder than idling. 1 makes everything equally loud.")]
        [Range(0f, 1f)] public float leveling = 0.6f;

        [Header("What the engine does right now")]
        [Tooltip("How fast the engine turns, from 0 (idle) to 1 (the red line).")]
        [Range(0f, 1f)] public float revs;
        [Tooltip("How far the throttle is open.")]
        [Range(0f, 1f)] public float throttle;
        [Tooltip("0 is neutral. The engine cuts out or blips for a moment when this changes.")]
        public int gear;

        EnginePreset preset;
        GeneratorInstance instance;

        // Unity asks for these three. An engine never ends, and it can be calculated ahead of time.
        public bool isFinite => false;
        public bool isRealtime => false;
        public DiscreteTime? length => null;

        /// <summary>Unity calls this when an AudioSource starts to play the engine.</summary>
        public GeneratorInstance CreateInstance(ControlContext context, AudioFormat? nestedFormat,
                                                GeneratorInstance.CreationParameters creationParameters)
        {
            preset = Read(engine);
            Sound sound = new Sound(preset, AudioSettings.outputSampleRate);
            sound.Take(CurrentWishes());
            instance = context.AllocateGenerator(sound, new Control(), nestedFormat, creationParameters);
            return instance;
        }

        void Update()
        {
            // The instance is gone while the AudioSource is stopped.
            if (preset == null || !ControlContext.builtIn.Exists(instance)) return;
            Wishes wishes = CurrentWishes();
            ControlContext.builtIn.SendMessage(instance, ref wishes);
        }

        Wishes CurrentWishes()
        {
            return new Wishes
            {
                rpm = Mathf.Lerp(preset.idleRpm, preset.redlineRpm, revs),
                throttle = Mathf.Clamp01(throttle),
                leveling = leveling,
                gear = gear,
            };
        }

        static EnginePreset Read(TextAsset file)
        {
            if (file == null) return new EnginePreset();
            string problem;
            try
            {
                EnginePreset preset = JsonUtility.FromJson<EnginePreset>(file.text);
                problem = preset == null ? "the file is empty." : PresetCheck.FindProblem(preset);
                if (problem == "") return preset;
            }
            catch (System.ArgumentException)
            {
                problem = "a comma, a quotation mark, or a bracket is missing or in the wrong place.";
            }
            Debug.LogError(file.name + " is not a good engine: " + problem + " The standard engine plays instead.", file);
            return new EnginePreset();
        }

        // What the game wants from the engine. This small package travels to the sound thread in every frame.
        struct Wishes
        {
            public float rpm, throttle, leveling;
            public int gear;
        }

        // The part that runs together with the game. It only passes the wishes on.
        // (Unity calls the way to the sound thread a pipe. It has nothing to do with the exhaust.)
        struct Control : GeneratorInstance.IControl<Sound>
        {
            public void Configure(ControlContext context, ref Sound sound, in AudioFormat format,
                                  out GeneratorInstance.Setup setup, ref GeneratorInstance.Properties properties)
            {
                // One channel. Unity copies it to all speakers, and converts the sample rate if it has to.
                setup = new GeneratorInstance.Setup(AudioSpeakerMode.Mono, sound.SampleRate);
            }

            public Response OnMessage(ControlContext context, ProcessorInstance.Pipe pipe, Message message)
            {
                if (!message.Is<Wishes>()) return Response.Unhandled;
                pipe.SendData(context, message.Get<Wishes>());
                return Response.Handled;
            }

            public void Update(ControlContext context, ProcessorInstance.Pipe pipe) { }

            public void Dispose(ControlContext context, ref Sound sound) { sound.Dispose(); }
        }

        // The part that runs on the sound thread. Burst translates it, and everything it calls, into very fast code.
        [BurstCompile(CompileSynchronously = true)]
        unsafe struct Sound : GeneratorInstance.IRealtime
        {
            EngineCore* core;

            public Sound(EnginePreset preset, int sampleRate) { core = EngineCore.Create(preset, sampleRate, 1); }

            public int SampleRate => core->SampleRate;
            public bool isFinite => false;
            public bool isRealtime => false;
            public DiscreteTime? length => null;

            public void Take(Wishes wishes)
            {
                core->Follow(wishes.rpm, wishes.throttle);
                core->ShiftTo(wishes.gear);
                core->Leveling = wishes.leveling;
            }

            public void Update(UpdatedDataContext context, ProcessorInstance.Pipe pipe)
            {
                foreach (var data in pipe.GetAvailableData(context))
                    if (data.TryGetData(out Wishes wishes)) Take(wishes);
            }

            public GeneratorInstance.Result Process(in RealtimeContext context, ProcessorInstance.Pipe pipe,
                                                    ChannelBuffer buffer, GeneratorInstance.Arguments args)
            {
                for (int frame = 0; frame < buffer.frameCount; frame++)
                {
                    float sample = core->Next();
                    for (int channel = 0; channel < buffer.channelCount; channel++) buffer[channel, frame] = sample;
                }
                return buffer.frameCount;
            }

            public void Dispose()
            {
                EngineCore.Destroy(core);
                core = null;
            }
        }
    }
}
