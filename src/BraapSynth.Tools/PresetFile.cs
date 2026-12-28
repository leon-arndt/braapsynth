using System.Text.Json;
using System.Text.Json.Serialization;

namespace BraapSynth.Tools;

/// <summary>Finds and reads the presets, which are plain JSON files.</summary>
public static class PresetFile
{
    public const string Default = "honda-clr125";

    /// <summary>Names of all included presets, with the default one first.</summary>
    public static string[] Names() =>
        typeof(PresetFile).Assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".json"))
            .Select(name => Path.GetFileNameWithoutExtension(name))
            .OrderBy(name => name != Default).ThenBy(name => name)
            .ToArray();

    /// <summary>Loads an included preset by name, or any preset file by its path.</summary>
    public static EnginePreset Load(string nameOrPath)
    {
        string text;
        if (File.Exists(nameOrPath)) text = File.ReadAllText(nameOrPath);
        else
        {
            using Stream included = typeof(PresetFile).Assembly.GetManifestResourceStream(nameOrPath + ".json")
                ?? throw new FileNotFoundException($"No preset called '{nameOrPath}'. Included: {string.Join(", ", Names())}");
            text = new StreamReader(included).ReadToEnd();
        }
        return Parse(text, Path.GetFileName(nameOrPath));
    }

    /// <summary>Reads an engine from JSON text and checks it. The title is only for the error message.</summary>
    public static EnginePreset Parse(string json, string title)
    {
        if (json.Length > EngineLibrary.LargestFile) throw new InvalidDataException($"{title} is too large for an engine.");
        EnginePreset preset;
        try
        {
            preset = JsonSerializer.Deserialize(json, PresetJson.Default.EnginePreset)
                ?? throw new InvalidDataException($"{title} is empty.");
        }
        catch (JsonException problem)
        {
            throw new InvalidDataException($"{title} is not an engine file: {problem.Message}");
        }
        string wrong = FindProblem(preset);
        if (wrong != "") throw new InvalidDataException($"{title}: {wrong}");
        return preset;
    }

    /// <summary>True for errors that come from the file, and not from a mistake in this program.</summary>
    public static bool IsFileProblem(Exception problem) =>
        problem is IOException or InvalidDataException or UnauthorizedAccessException;

    public static string ToJson(EnginePreset preset) => JsonSerializer.Serialize(preset, PresetJson.Default.EnginePreset);

    /// <summary>Returns what is wrong with a preset, or an empty text.</summary>
    public static string FindProblem(EnginePreset p)
    {
        // Files can come from strangers, so nothing may be missing, endless, or absurdly large.
        if (p.name == null || p.description == null || p.sources == null || p.cylinders == null || p.gears == null)
            return "name, description, sources, cylinders, and gears can't be null.";
        if (p.name.Length is < 1 or > 80) return "the name needs 1 to 80 letters.";
        if (p.cylinders.Length is < 1 or > 8 || p.cylinders.Any(c => c == null)) return "it needs 1 to 8 cylinders.";
        if (p.gears.Length is < 1 or > 12) return "it needs 1 to 12 gears.";

        foreach (CylinderPreset c in p.cylinders)
        {
            if (c.fireAngle is not (>= 0 and < 720)) return "fireAngle must be from 0 to below 720.";
            if (c.exhaust is < 0 or > 3) return "exhaust must be 0 to 3.";
            if (c.headerLength is not (>= 0.1f and <= 3)) return "headerLength must be 0.1 to 3 meters.";
            if (c.tilt is not (>= -90 and <= 90)) return "tilt must be -90 to 90 degrees.";
        }
        foreach (float gear in p.gears)
            if (gear is not (>= 0.5f and <= 100)) return "every gear must be 0.5 to 100.";

        // A number that is no number at all (NaN) also fails these checks.
        foreach (var (name, value, lowest, highest) in Limits(p))
            if (!(value >= lowest && value <= highest)) return $"{name} must be {lowest:0.###} to {highest:0.###}.";
        if (p.rodLengthMm < p.strokeMm) return "rodLengthMm must be longer than strokeMm.";
        if (p.redlineRpm <= p.idleRpm || p.limiterRpm < p.redlineRpm)
            return "it needs idleRpm below redlineRpm, and limiterRpm above it.";
        return "";
    }

    private static (string Name, float Value, float Lowest, float Highest)[] Limits(EnginePreset p) =>
    [
        ("boreMm", p.boreMm, 20, 150), ("strokeMm", p.strokeMm, 20, 150), ("rodLengthMm", p.rodLengthMm, 20, 500),
        ("compressionRatio", p.compressionRatio, 5, 16),
        ("intakeOpensBeforeTop", p.intakeOpensBeforeTop, -40, 90), ("intakeClosesAfterBottom", p.intakeClosesAfterBottom, -40, 110),
        ("exhaustOpensBeforeBottom", p.exhaustOpensBeforeBottom, -40, 110), ("exhaustClosesAfterTop", p.exhaustClosesAfterTop, -40, 90),
        ("intakeValveCm2", p.intakeValveCm2, 0.1f, 100), ("exhaustValveCm2", p.exhaustValveCm2, 0.1f, 100),
        ("throttleMm", p.throttleMm, 5, 200), ("manifoldCc", p.manifoldCc, 5, 20000),
        ("inertia", p.inertia, 0.0005f, 20), ("friction", p.friction, 0, 10), ("sparkAdvance", p.sparkAdvance, 0, 60),
        ("idleRpm", p.idleRpm, 300, 19000), ("redlineRpm", p.redlineRpm, 300, 20000), ("limiterRpm", p.limiterRpm, 300, 20000),
        ("headerMm", p.headerMm, 10, 200), ("gasTemperatureC", p.gasTemperatureC, 0, 1500),
        ("mufflerLength", p.mufflerLength, 0.05f, 3), ("mufflerMm", p.mufflerMm, 10, 400), ("mufflerDamping", p.mufflerDamping, 0, 1),
        ("tailLength", p.tailLength, 0.02f, 3), ("tailMm", p.tailMm, 5, 200),
        ("unevenness", p.unevenness, 0, 1), ("pops", p.pops, 0, 1), ("gasNoise", p.gasNoise, 0, 20),
        ("exhaustVolume", p.exhaustVolume, 0, 20), ("intakeVolume", p.intakeVolume, 0, 20),
        ("mechanicalVolume", p.mechanicalVolume, 0, 20), ("mechanicalPitch", p.mechanicalPitch, 100, 15000),
        ("wheelRadius", p.wheelRadius, 0.05f, 2), ("massKg", p.massKg, 10, 50000), ("dragArea", p.dragArea, 0, 20),
    ];
}

/// <summary>
/// The code that reads and writes presets, generated while compiling. A phone app needs it this way.
/// A misspelled name gives an error instead of a silent wrong sound.
/// </summary>
[JsonSourceGenerationOptions(IncludeFields = true, WriteIndented = true, AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(EnginePreset))]
internal partial class PresetJson : JsonSerializerContext;
