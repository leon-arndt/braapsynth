# BraapSynth

BraapSynth makes motorcycle engine sounds from numbers, without any recordings. It calculates the gas in each cylinder, the valves, the exhaust pipe, and the crankshaft 96,000 times per second. Change the muffler or the bore, and you hear the difference.

It runs on Windows, Linux, and Android. The sound engine has no dependencies, so you can also use it in your own game.

## The motorcycles

| Preset | Engine |
|---|---|
| `honda-clr125` (default) | Honda CLR 125 CityFly, 124 cc single |
| `harley-shovelhead` | Harley-Davidson Shovelhead, 1340 cc V-twin |
| `honda-trx520` | Honda TRX520, 518 cc single from a quad bike |
| `suzuki-hayabusa` | Suzuki Hayabusa, 1340 cc four-cylinder |

Each one is a small JSON file in `presets/`. Its `sources` field says which numbers are known and which are guesses.

## Run it

You need the .NET 10 SDK.

    dotnet run --project src/BraapSynth.Desktop -c Release

`./build-desktop.sh` packs the exe and the deb, and `./build-apk.sh` packs the Android app. The results are in `dist/`.

## Work with an AI assistant

An assistant can't hear, but it can read numbers. The command line describes every sound as a beat, a loudness, and nine frequency bands:

    dotnet run --project src/BraapSynth.Cli -- measure honda-clr125 --rpm 5000 --throttle 1 --json
    dotnet run --project src/BraapSynth.Cli -- compare my-preset.json recording.wav --rpm 5000 --throttle 1
    dotnet run --project src/BraapSynth.Cli -- render my-preset.json out.wav

So you can record a real motorcycle with your phone, save it as a WAV file, and ask the assistant to change a preset until both match. You make the final decision with your ears.

## Use it in a game

    var engine = new EngineSound(preset, sampleRate: 48000);
    engine.Follow(rpm, throttle);            // whenever your game knows a new speed
    engine.Render(buffer, 0, buffer.Length); // in your audio callback, one channel

`src/BraapSynth.Core` uses only C# 9 and .NET Standard 2.1, so that Unity can compile the same files.

## Folders

| Folder | What is in it |
|---|---|
| `src/BraapSynth.Core` | The sound engine |
| `src/BraapSynth.Tools` | Presets, WAV files, and measuring |
| `src/BraapSynth.Cli` | The command line |
| `src/BraapSynth.App` | The interface, shared by all systems |
| `src/BraapSynth.Desktop`, `src/BraapSynth.Android` | The thin versions for each system |
| `src/BraapSynth.Tests` | The tests: `dotnet test src/BraapSynth.Tests` |

## Thanks

Ange Yaghi's [Engine Simulator](https://github.com/ange-yaghi/engine-sim) (MIT, Copyright 2022 AngeTheGreat) inspired this project. The main dimensions, firing orders, and speed limits of the Shovelhead, Hayabusa, and TRX520 come from its engine files. BraapSynth contains none of its code or recordings.

The app uses [Avalonia](https://avaloniaui.net) and [SoundFlow](https://github.com/LSXPrime/SoundFlow), both MIT. The motorcycle names belong to their makers, who have nothing to do with this project.

MIT license, see [LICENSE](LICENSE).
