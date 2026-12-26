namespace PhoneMirror.Core;

public static class Scrcpy
{
    /// <summary>scrcpy's exit code when the phone goes away while mirroring.</summary>
    public const int DeviceDisconnected = 2;

    public static IReadOnlyList<string> BuildArguments(Settings settings, string serial, string title)
    {
        var arguments = new List<string> { $"--serial={serial}", $"--window-title={title}", "--keyboard=uhid" };
        if (settings.TurnPhoneScreenOff) arguments.Add("--turn-screen-off");
        if (!settings.PlaySoundOnPc) arguments.Add("--no-audio");
        return arguments;
    }

    /// <summary>Finds scrcpy.exe with adb.exe beside it: next to the app first, then a winget install.</summary>
    public static string? Find(string appFolder, string localAppData)
    {
        var packages = Path.Combine(localAppData, "Microsoft", "WinGet", "Packages");
        IEnumerable<string> candidates = [Path.Combine(appFolder, "scrcpy", "scrcpy.exe")];
        if (Directory.Exists(packages))
            candidates = candidates.Concat(Directory.EnumerateDirectories(packages, "Genymobile.scrcpy*")
                .SelectMany(d => Directory.EnumerateFiles(d, "scrcpy.exe", SearchOption.AllDirectories))
                .OrderByDescending(File.GetLastWriteTimeUtc));
        return candidates.FirstOrDefault(f => File.Exists(f) && File.Exists(AdbBeside(f)));
    }

    public static string AdbBeside(string scrcpyPath) => Path.Combine(Path.GetDirectoryName(scrcpyPath)!, "adb.exe");
}
