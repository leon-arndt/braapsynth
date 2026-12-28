namespace BraapSynth.Tools;

/// <summary>
/// All engines that the app can play: the included ones, and the ones that somebody imported.
/// Imported engines are copied into a folder of their own, so they are still there after a restart.
/// </summary>
public sealed class EngineLibrary
{
    /// <summary>One engine in the list. Path is empty for included engines.</summary>
    public sealed record Entry(string Id, EnginePreset Preset, string Path)
    {
        public bool Imported => Path != "";
    }

    /// <summary>No honest engine file is larger than this.</summary>
    public const int LargestFile = 200_000;

    private readonly string folder;

    public EngineLibrary(string? folder = null) => this.folder = folder ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "BraapSynth", "engines");

    public List<Entry> All()
    {
        var all = PresetFile.Names().Select(name => new Entry(name, PresetFile.Load(name), "")).ToList();
        if (!Directory.Exists(folder)) return all;
        foreach (string path in Directory.GetFiles(folder, "*.json").Order())
        {
            // Skip a broken file, so that it can't stop the whole app.
            try { all.Add(new Entry("imported-" + Path.GetFileNameWithoutExtension(path), PresetFile.Load(path), path)); }
            catch (Exception problem) when (PresetFile.IsFileProblem(problem)) { }
        }
        return all;
    }

    /// <summary>Checks an engine file and keeps a copy. Gives an error if something is wrong with it.</summary>
    public Entry Import(string json)
    {
        EnginePreset preset = PresetFile.Parse(json, "This file");
        Directory.CreateDirectory(folder);
        string name = SafeName(preset.name), path = Path.Combine(folder, name + ".json");
        for (int number = 2; File.Exists(path); number++) path = Path.Combine(folder, $"{name}-{number}.json");
        File.WriteAllText(path, PresetFile.ToJson(preset));
        return new Entry("imported-" + Path.GetFileNameWithoutExtension(path), preset, path);
    }

    /// <summary>Deletes our copy of an imported engine. Included engines always stay.</summary>
    public void Remove(Entry entry)
    {
        if (entry.Imported) File.Delete(entry.Path);
    }

    /// <summary>Turns the name of an engine into a file name: small letters, digits, and dashes.</summary>
    public static string SafeName(string name)
    {
        var letters = name.ToLowerInvariant().Select(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' ? c : '-').ToArray();
        string safe = string.Join("-", new string(letters).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return safe == "" ? "engine" : safe[..Math.Min(40, safe.Length)].Trim('-');
    }
}
