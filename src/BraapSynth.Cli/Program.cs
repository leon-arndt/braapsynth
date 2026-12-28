using System.Globalization;
using BraapSynth;
using BraapSynth.Tools;

// Numbers always look like 1.5, in every country, so that scripts can read them.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

bool json = args.Contains("--json");
string[] words = args.Where((a, i) => !a.StartsWith("--") && (i == 0 || !TakesValue(args[i - 1]))).ToArray();

try
{
    switch (words.FirstOrDefault())
    {
        case "list": List(); return 0;
        case "render": Render(Word(1), Word(2)); return 0;
        case "dyno": ShowDyno(Word(1)); return 0;
        case "measure": Measure(Word(1)); return 0;
        case "compare": Compare(Word(1), Word(2)); return 0;
        default: Help(); return words.Length == 0 ? 0 : 2;
    }
}
catch (Exception problem) when (problem is IOException or InvalidDataException or ArgumentException
                                    or FormatException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine(problem.Message);
    return 1;
}

static string ToJson(object value) =>
    System.Text.Json.JsonSerializer.Serialize(value, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });

static bool TakesValue(string option) => option is "--ride" or "--rpm" or "--throttle" or "--seconds";

string Word(int index) => index < words.Length ? words[index]
    : throw new ArgumentException("Something is missing. Run 'braapsynth' without anything to see examples.");

string Option(string name, string otherwise)
{
    int i = Array.IndexOf(args, "--" + name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : otherwise;
}

float Number(string name, float otherwise) => float.Parse(Option(name, otherwise.ToString()));

void Help() => Console.WriteLine("""
    BraapSynth makes motorcycle engine sounds.

      braapsynth list                                  all included engines
      braapsynth render honda-clr125 out.wav           records a tour: start, idle, revs, a ride
      braapsynth render honda-clr125 out.wav --ride revs     (tour, idle, revs, ride, sweep)
      braapsynth render honda-clr125 out.wav --rpm 5000 --throttle 1 --seconds 4
      braapsynth dyno honda-clr125                     torque and power at each speed
      braapsynth measure honda-clr125 --rpm 5000 --throttle 1
      braapsynth measure recording.wav                 describes any WAV file in numbers
      braapsynth compare honda-clr125 recording.wav --rpm 5000 --throttle 1

    Instead of an included engine you can always give the path of your own JSON file.
    Add --json to dyno, measure, compare, or list to get output for scripts and AI assistants.
    """);

void List()
{
    var all = PresetFile.Names().Select(name => (name, preset: PresetFile.Load(name))).ToArray();
    if (json)
    {
        Console.WriteLine(ToJson(all.Select(p => new { p.name, p.preset.description, p.preset.sources })));
        return;
    }
    foreach (var (name, preset) in all)
        Console.WriteLine($"{name,-20} {preset.DisplacementCc(),5:0} cc  {preset.cylinders.Length} cyl  "
                        + $"{preset.redlineRpm,6:0} rpm  {preset.description}");
}

void Render(string engine, string file)
{
    EnginePreset preset = PresetFile.Load(engine);
    float[] samples = args.Contains("--rpm")
        ? Rides.Hold(preset, Number("rpm", 5000), Number("throttle", 1), Number("seconds", 4))
        : Rides.Record(preset, Option("ride", "tour"));
    WavFile.Write(file, samples, Rides.SampleRate);
    Console.WriteLine($"Wrote {samples.Length / (double)Rides.SampleRate:0.0} seconds to {Path.GetFullPath(file)}");
}

void ShowDyno(string engine)
{
    Dyno.Point[] points = Dyno.Run(PresetFile.Load(engine));
    if (json)
    {
        Console.WriteLine(ToJson(points.Select(p => new { rpm = p.Rpm, torqueNm = p.TorqueNm, powerPs = p.PowerPs })));
        return;
    }
    float most = points.Max(p => p.PowerPs);
    foreach (var p in points)
        Console.WriteLine($"{p.Rpm,6:0} rpm {p.TorqueNm,7:0.0} Nm {p.PowerPs,7:0.0} PS  "
                        + new string('#', Math.Max(0, (int)(p.PowerPs / most * 40))));
}

(string Name, SoundReport Report) Describe(string engineOrFile)
{
    if (engineOrFile.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
    {
        var (samples, rate) = WavFile.Read(engineOrFile);
        return (Path.GetFileName(engineOrFile), SoundReport.Measure(samples, rate));
    }
    EnginePreset preset = PresetFile.Load(engineOrFile);
    float[] sound = Rides.Hold(preset, Number("rpm", preset.idleRpm), Number("throttle", 0), 4);
    return (preset.name, SoundReport.Measure(sound, Rides.SampleRate));
}

void Measure(string engineOrFile)
{
    var (name, report) = Describe(engineOrFile);
    if (json) Console.WriteLine(ToJson(new { name, bandEdgesHz = SoundReport.Edges, report }));
    else Print((name, report));
}

void Compare(string first, string second)
{
    var a = Describe(first);
    var b = Describe(second);
    if (json)
        Console.WriteLine(ToJson(new { bandEdgesHz = SoundReport.Edges, a = new { a.Name, a.Report }, b = new { b.Name, b.Report } }));
    else Print(a, b);
}

static void Print(params (string Name, SoundReport Report)[] all)
{
    void Row(string title, Func<SoundReport, double> value, string unit) =>
        Console.WriteLine($"{title,-18}" + string.Concat(all.Select(a => $"{value(a.Report),12:0.0} {unit,-3}")));

    Console.WriteLine($"{"",-18}" + string.Concat(all.Select(a => $"{a.Name[..Math.Min(15, a.Name.Length)],16}")));
    Row("Beat", r => r.BeatHz, "Hz");
    Row("Loudness", r => r.LoudnessDb, "dB");
    Row("Punch", r => r.PunchDb, "dB");
    Row("Brightness", r => r.BrightnessHz, "Hz");
    for (int i = 0; i + 1 < SoundReport.Edges.Length; i++)
    {
        int band = i;
        Row($"{SoundReport.Edges[i]} to {SoundReport.Edges[i + 1]} Hz", r => r.BandsDb[band], "dB");
    }
}
