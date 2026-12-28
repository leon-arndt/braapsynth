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
        EnginePreset preset = JsonSerializer.Deserialize(text, PresetJson.Default.EnginePreset)
            ?? throw new InvalidDataException($"{nameOrPath} is empty.");
        string problem = FindProblem(preset);
        if (problem != "") throw new InvalidDataException($"{Path.GetFileName(nameOrPath)}: {problem}");
        return preset;
    }

    public static string ToJson(EnginePreset preset) => JsonSerializer.Serialize(preset, PresetJson.Default.EnginePreset);

    /// <summary>Returns what is wrong with a preset, or an empty text.</summary>
    public static string FindProblem(EnginePreset p)
    {
        if (p.cylinders.Length is < 1 or > 8) return "it needs 1 to 8 cylinders.";
        if (p.cylinders.Any(c => c.fireAngle is < 0 or >= 720)) return "fireAngle must be from 0 to below 720.";
        if (p.cylinders.Any(c => c.exhaust is < 0 or > 3)) return "exhaust must be 0 to 3.";
        if (p.cylinders.Any(c => c.headerLength is < 0.1f or > 3)) return "headerLength must be 0.1 to 3 meters.";
        if (p.boreMm is < 20 or > 150 || p.strokeMm is < 20 or > 150) return "boreMm and strokeMm must be 20 to 150.";
        if (p.rodLengthMm < p.strokeMm) return "rodLengthMm must be longer than strokeMm.";
        if (p.compressionRatio is < 5 or > 16) return "compressionRatio must be 5 to 16.";
        if (p.idleRpm < 300 || p.redlineRpm <= p.idleRpm || p.limiterRpm < p.redlineRpm || p.limiterRpm > 20000)
            return "it needs idleRpm below redlineRpm, and limiterRpm above it, up to 20000.";
        if (p.inertia <= 0 || p.manifoldCc < 5 || p.throttleMm < 5) return "inertia, manifoldCc, or throttleMm is too small.";
        if (p.intakeValveCm2 <= 0 || p.exhaustValveCm2 <= 0) return "both valves need an area above 0.";
        if (p.headerMm < 10 || p.mufflerMm < 10 || p.tailMm < 5) return "a pipe is too narrow.";
        if (p.mufflerLength is < 0.05f or > 3 || p.tailLength is < 0.02f or > 3) return "a pipe is too short or too long.";
        if (p.mufflerDamping is < 0 or > 1) return "mufflerDamping must be 0 to 1.";
        if (p.gears.Length < 1 || p.gears.Any(g => g <= 0)) return "it needs at least one gear, and all above 0.";
        return "";
    }
}

/// <summary>
/// The code that reads and writes presets, generated while compiling. A phone app needs it this way.
/// A misspelled name gives an error instead of a silent wrong sound.
/// </summary>
[JsonSourceGenerationOptions(IncludeFields = true, WriteIndented = true, AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(EnginePreset))]
internal partial class PresetJson : JsonSerializerContext;
