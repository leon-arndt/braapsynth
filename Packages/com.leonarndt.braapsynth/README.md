# BraapSynth for Unity

Engine sound that is calculated while the game runs, without any recordings. You give it the revs, the throttle, and the gear. It simulates the gas in every cylinder and the waves in the exhaust pipe.

It needs Unity 6.7 or newer. It does not work in web builds, because Unity has no audio generators there.

## Set it up

1. In the Package Manager, choose **Install package from git URL** or **Install package from disk** and pick this folder.
2. Add an **Audio Source** and a **Braap Engine** (Audio > Braap Engine) to a GameObject.
3. Drag an engine from `Packages/BraapSynth/Presets` into the **Engine** field.
4. Drag the Braap Engine component into the **Generator** field of the Audio Source.
5. Press Play and move the **Revs** and **Throttle** sliders.

## Use it from a script

```csharp
using BraapSynth;
using UnityEngine;

public class EngineExample : MonoBehaviour
{
    public BraapEngine engine;
    public AudioSource source;

    void Start()
    {
        source.generator = engine;
        source.Play();
    }

    void Update()
    {
        engine.revs = 0.5f;      // 0 is idle, 1 is the red line
        engine.throttle = 1f;    // 0 is closed, 1 is wide open
        engine.gear = 3;         // the engine cuts out for a moment when this changes
    }
}
```

To change the engine, set `engine.engine` to another file, then call `source.Stop()` and `source.Play()`.

## Good to know

- **Volume:** the engine already gets louder under load. Set `leveling` to 0 for real differences, or to 1 for an even loudness.
- **Speed:** Burst translates the sound code. On an Intel i5-14500, a four-cylinder engine needs about 6% of one processor core. The cost grows with the number of cylinders and the number of engines.
- **Your own engine:** copy a preset into your project and change its numbers. If a number is out of range, the Console says which one, and a standard engine plays instead.
