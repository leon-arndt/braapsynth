# BraapSynth

BraapSynth makes engine sounds from numbers, without any recordings. It focuses on motorcycles, with a small car for comparison. It calculates the gas in each cylinder, the valves, the exhaust pipe, and the crankshaft 96,000 times per second. Change the muffler or the bore, and you hear the difference.

It runs on Windows, Linux, and Android. The sound engine has no dependencies, so you can also use it in your own game.

## The engines

| Preset | Engine |
|---|---|
| `honda-clr125` (default) | Honda CLR 125 CityFly, 124 cc single |
| `harley-shovelhead` | Harley-Davidson Shovelhead, 1340 cc V-twin |
| `honda-trx520` | Honda TRX520, 518 cc single from a quad bike |
| `suzuki-hayabusa` | Suzuki Hayabusa, 1340 cc four-cylinder |
| `toyota-aygo` | Toyota Aygo Mk1, 998 cc three-cylinder car |

Each one is a small JSON file in `Packages/com.leonarndt.braapsynth/Presets/`. Its `sources` field says which numbers are known and which are guesses. In the app, you find the same text under Help > Where the numbers come from.

## Run it

You need the .NET 10 SDK.

    dotnet run --project src/BraapSynth.Desktop -c Release

`./build-desktop.sh` packs the exe and the deb, and `./build-apk.sh` packs the Android app. The results are in `dist/`.

## What you see

- **The engine from the inside:** the pistons, valves, and crankshaft move with the sound, 25 times slower. Blue is fresh air, red is burning gas, and brown is exhaust.
- **The instruments:** speed, gear, power, and torque.
- **The wave and the spectrogram:** the spectrogram shows time from left to right and pitch from bottom to top. Bright means loud. When you open the throttle, the lines climb.
- **The power curve:** Engine > Power curve measures the engine at full throttle over its whole range.

## Share engines

1. Change an engine with the sliders until you like it.
2. Choose File > Export this engine. You get one small JSON file.
3. Send the file to someone. They open it with File > Import engine, and it appears in their list.

You can also write such a file yourself: copy one from `Packages/com.leonarndt.braapsynth/Presets/` and change the numbers. When you import it, BraapSynth checks every number and tells you which one is out of range. A file holds only text and numbers, no programs.

For V engines, `tilt` leans a cylinder in the picture. It doesn't change the sound.

## Work with an AI assistant

An assistant can't hear, but it can read numbers. The command line describes every sound as a beat, a loudness, and nine frequency bands:

    dotnet run --project src/BraapSynth.Cli -- measure honda-clr125 --rpm 5000 --throttle 1 --json
    dotnet run --project src/BraapSynth.Cli -- compare my-preset.json recording.wav --rpm 5000 --throttle 1
    dotnet run --project src/BraapSynth.Cli -- render my-preset.json out.wav

So you can record a real motorcycle with your phone, save it as a WAV file, and ask the assistant to change a preset until both match. You make the final decision with your ears.

## Use it in Unity

BraapSynth is also a Unity package. It needs Unity 6.7 or newer. Its component **Braap Engine** is an audio generator: an AudioSource plays it instead of a clip. See its [README](Packages/com.leonarndt.braapsynth/README.md).

## Use it in another game or program

    var engine = new EngineSound(preset, sampleRate: 48000);
    engine.Follow(rpm, throttle);            // whenever your game knows a new speed
    engine.Render(buffer, 0, buffer.Length); // in your audio callback, one channel

The sound engine uses only C# 9 and .NET Standard 2.1. Its files are in the Unity package, and `src/BraapSynth.Core` compiles the same files for all other programs, so there is only one copy. Inside, it is made of structs in memory of its own. That way, a game's memory cleanup can't interrupt the sound.

## Folders

| Folder | What is in it |
|---|---|
| `Packages/com.leonarndt.braapsynth/` | The Unity package, with the sound engine and the presets |
| `src/BraapSynth.Core` | Compiles the sound engine from the package |
| `src/BraapSynth.Tools` | Presets, WAV files, and measuring |
| `src/BraapSynth.Cli` | The command line |
| `src/BraapSynth.App` | The interface, shared by all systems |
| `src/BraapSynth.Desktop`, `src/BraapSynth.Android` | The thin versions for each system |
| `src/BraapSynth.Tests` | The tests: `dotnet test src/BraapSynth.Tests` |

## Thanks

Ange Yaghi's [Engine Simulator](https://github.com/ange-yaghi/engine-sim) (MIT, Copyright 2022 AngeTheGreat) inspired this project. The main dimensions, firing orders, and speed limits of the Shovelhead, Hayabusa, and TRX520 come from its engine files. BraapSynth contains none of its code or recordings.

The app uses [Avalonia](https://avaloniaui.net) and [SoundFlow](https://github.com/LSXPrime/SoundFlow), both MIT. The motorcycle names belong to their makers, who have nothing to do with this project.

MIT license, see [LICENSE](LICENSE).
