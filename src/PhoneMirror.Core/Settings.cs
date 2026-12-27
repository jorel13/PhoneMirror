using System.Text.Json;

namespace PhoneMirror.Core;

public sealed class SavedPhone
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class Settings
{
    public bool TurnPhoneScreenOff { get; set; } = true;
    public bool PlaySoundOnPc { get; set; }
    public string? LastPhoneId { get; set; }
    public List<SavedPhone> Phones { get; set; } = [];

    public string? NameOf(string id) => Phones.FirstOrDefault(p => p.Id == id)?.Name;

    public void Remember(string id, string name)
    {
        var saved = Phones.FirstOrDefault(p => p.Id == id);
        if (saved is null) Phones.Add(new SavedPhone { Id = id, Name = name });
        else saved.Name = name;
        LastPhoneId = id;
    }

    public void Forget(string id)
    {
        Phones.RemoveAll(p => p.Id == id);
        if (LastPhoneId == id) LastPhoneId = null;
    }
}

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PhoneMirror", "settings.json");

    public Settings Load()
    {
        if (!File.Exists(path)) return new Settings();
        try
        {
            var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new Settings();
            settings.Phones ??= [];
            return settings;
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".bad", overwrite: true);   // keep it, but start with defaults
            return new Settings();
        }
    }

    public void Save(Settings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, path, overwrite: true);
    }
}
