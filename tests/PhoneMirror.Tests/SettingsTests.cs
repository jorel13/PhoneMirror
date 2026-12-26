using PhoneMirror.Core;

namespace PhoneMirror.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("phonemirror-").FullName;
    private string FilePath => Path.Combine(_folder, "sub", "settings.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Round_trips_and_starts_with_agreed_defaults()
    {
        var store = new SettingsStore(FilePath);
        var settings = store.Load();
        Assert.True(settings.TurnPhoneScreenOff);
        Assert.False(settings.PlaySoundOnPc);
        settings.Remember("TEST123", "Sam's phone");
        settings.Remember("TEST123", "New name");
        store.Save(settings);
        var loaded = store.Load();
        Assert.Equal("New name", Assert.Single(loaded.Phones).Name);
        Assert.Equal("TEST123", loaded.LastPhoneId);
        loaded.Forget("TEST123");
        Assert.Null(loaded.LastPhoneId);
    }

    [Fact]
    public void Damaged_file_is_kept_and_replaced_by_defaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ not json");
        Assert.Empty(new SettingsStore(FilePath).Load().Phones);
        Assert.True(File.Exists(FilePath + ".bad"));
    }

    [Fact]
    public void Scrcpy_arguments_follow_settings()
    {
        Assert.Equal(["--serial=S", "--window-title=Sam's phone", "--keyboard=uhid", "--turn-screen-off", "--no-audio"],
            Scrcpy.BuildArguments(new Settings(), "S", "Sam's phone"));
        Assert.DoesNotContain("--no-audio", Scrcpy.BuildArguments(new Settings { PlaySoundOnPc = true }, "S", "x"));
    }

    [Fact]
    public void Finds_scrcpy_only_with_adb_beside_it()
    {
        var app = Directory.CreateDirectory(Path.Combine(_folder, "scrcpy")).FullName;
        File.WriteAllText(Path.Combine(app, "scrcpy.exe"), "");
        Assert.Null(Scrcpy.Find(_folder, _folder));
        File.WriteAllText(Path.Combine(app, "adb.exe"), "");
        Assert.Equal(Path.Combine(app, "scrcpy.exe"), Scrcpy.Find(_folder, _folder));
    }
}
