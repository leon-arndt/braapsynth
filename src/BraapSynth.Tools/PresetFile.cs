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
        string wrong = PresetCheck.FindProblem(preset);
        if (wrong != "") throw new InvalidDataException($"{title}: {wrong}");
        return preset;
    }

    /// <summary>True for errors that come from the file, and not from a mistake in this program.</summary>
    public static bool IsFileProblem(Exception problem) =>
        problem is IOException or InvalidDataException or UnauthorizedAccessException;

    public static string ToJson(EnginePreset preset) => JsonSerializer.Serialize(preset, PresetJson.Default.EnginePreset);
}

/// <summary>
/// The code that reads and writes presets, generated while compiling. A phone app needs it this way.
/// A misspelled name gives an error instead of a silent wrong sound.
/// </summary>
[JsonSourceGenerationOptions(IncludeFields = true, WriteIndented = true, AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(EnginePreset))]
internal partial class PresetJson : JsonSerializerContext;
