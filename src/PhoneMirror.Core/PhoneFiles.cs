using System.Globalization;
using System.Text.RegularExpressions;

namespace PhoneMirror.Core;

public sealed record PhoneFile(string Path, bool IsFolder, long Size, DateTime ModifiedUtc)
{
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
}

public sealed record CopyProgress(string Name, int FilesDone, int FilesTotal, long BytesDone, long BytesTotal);

public sealed record CopyFailure(string Name, string Reason);

/// <param name="PhoneLost">Copying stopped early because the phone went away.</param>
public sealed record CopyResult(int Copied, IReadOnlyList<CopyFailure> Failures, bool PhoneLost);

/// <summary>A problem that can be shown to the user as it is.</summary>
public sealed class PhoneFilesException(string message) : Exception(message);

/// <summary>Lists and copies files from one phone. Never changes anything on the phone.</summary>
public sealed partial class PhoneFiles(IAdb adb, string target)
{
    public const string Root = "/sdcard";
    public const int RecentLimit = 300;

    private const string StatFormat = "stat -c '%f %s %Y %n' {} +";
    private static readonly string[] RecentFolders = ["DCIM/Camera", "DCIM/Screenshots", "Pictures/Screenshots", "Download"];
    private static readonly TimeSpan ListTime = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollTime = TimeSpan.FromMilliseconds(200);

    /// <summary>How long a copy may make no progress before it is given up.</summary>
    public TimeSpan StallTime { get; init; } = TimeSpan.FromSeconds(30);

    [GeneratedRegex(@"^(?<mode>[0-9a-f]+) (?<size>\d+) (?<time>-?\d+) (?<path>/.*)$")]
    private static partial Regex StatLine();

    /// <summary>The newest photos, screenshots and downloads.</summary>
    public async Task<IReadOnlyList<PhoneFile>> ListRecentAsync()
    {
        var folders = string.Join(' ', RecentFolders.Select(f => Quote($"{Root}/{f}/")));
        var files = await ListAsync($"find {folders} -maxdepth 1 -type f ! -name '.*' -exec {StatFormat} 2>/dev/null; true").ConfigureAwait(false);
        return [.. files.OrderByDescending(f => f.ModifiedUtc).Take(RecentLimit)];
    }

    /// <summary>One folder's contents: folders by name, then files with the newest first.</summary>
    public async Task<IReadOnlyList<PhoneFile>> ListFolderAsync(string path)
    {
        var folder = Quote(path + "/");
        var items = await ListAsync($"[ -d {folder} ] && [ -r {folder} ] || exit 3; find {folder} -mindepth 1 -maxdepth 1 -exec {StatFormat} 2>/dev/null; true").ConfigureAwait(false);
        return [.. items.Where(f => f.IsFolder).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase),
            .. items.Where(f => !f.IsFolder).OrderByDescending(f => f.ModifiedUtc)];
    }

    /// <summary>Copies files and whole folders. Existing files on the PC are never replaced.</summary>
    public async Task<CopyResult> CopyAsync(IEnumerable<PhoneFile> items, string destination, IProgress<CopyProgress>? progress, CancellationToken cancel)
    {
        Directory.CreateDirectory(destination);
        var work = new List<(PhoneFile File, string Folder)>();
        foreach (var item in items)
        {
            if (!item.IsFolder) { work.Add((item, destination)); continue; }
            var top = Unused(Path.Combine(destination, SafeName(item.Name)));
            Directory.CreateDirectory(top);   // also keeps an empty folder
            var inside = await ListAsync($"find {Quote(item.Path + "/")} -type f -exec {StatFormat} 2>/dev/null; true").ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            foreach (var file in inside)
            {
                var parents = file.Path[(item.Path.Length + 1)..].Split('/', StringSplitOptions.RemoveEmptyEntries)[..^1];
                work.Add((file, Path.Combine([top, .. parents.Select(SafeName)])));
            }
        }

        var total = work.Sum(w => w.File.Size);
        if (FreeSpace(destination) is { } free && free < total)
            throw new PhoneFilesException($"There is not enough space on this PC. The files need {FormatSize(total)}, and {FormatSize(free)} is free.");

        var copied = 0;
        long bytes = 0;
        var failures = new List<CopyFailure>();
        for (var i = 0; i < work.Count; i++)
        {
            var (file, folder) = work[i];
            var done = i;
            var before = bytes;
            void Report(long size) => progress?.Report(new CopyProgress(file.Name, done, work.Count, before + Math.Min(size, file.Size), total));
            Report(0);
            var problem = await CopyOneAsync(file, folder, destination, Report, cancel).ConfigureAwait(false);
            bytes += file.Size;
            if (problem is null) { copied++; continue; }
            failures.Add(new CopyFailure(file.Name, problem));
            if (!await IsConnectedAsync().ConfigureAwait(false)) return new CopyResult(copied, failures, true);
        }
        return new CopyResult(copied, failures, false);
    }

    // Copies under a temporary name, so a stopped copy never looks like a finished file.
    private async Task<string?> CopyOneAsync(PhoneFile file, string folder, string destination, Action<long> report, CancellationToken cancel)
    {
        var partial = Path.Combine(destination, $"{Guid.NewGuid():N}.part");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        try
        {
            Directory.CreateDirectory(folder);
            var pull = adb.PullAsync(target, file.Path, partial, stop.Token);
            long size = 0;
            var lastChange = DateTime.UtcNow;
            while (await Task.WhenAny(pull, Task.Delay(PollTime, CancellationToken.None)).ConfigureAwait(false) != pull)
            {
                var info = new FileInfo(partial);
                var now = info.Exists ? info.Length : 0;
                if (now != size) { size = now; lastChange = DateTime.UtcNow; report(size); }
                else if (DateTime.UtcNow - lastChange > StallTime) stop.Cancel();
            }
            var result = await pull.ConfigureAwait(false);
            if (result.ExitCode != 0 || !File.Exists(partial)) return Reason(result.Output);
            File.SetLastWriteTimeUtc(partial, file.ModifiedUtc);
            File.Move(partial, Unused(Path.Combine(folder, SafeName(file.Name))));
            return null;
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return "The phone stopped responding."; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message; }
        finally
        {
            try { File.Delete(partial); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private async Task<List<PhoneFile>> ListAsync(string script)
    {
        var result = await adb.RunAsync(ListTime, "-s", target, "shell", script).ConfigureAwait(false);
        if (result.ExitCode == 3) throw new PhoneFilesException("The phone does not allow this folder to be opened.");
        if (result.ExitCode != 0) throw new PhoneFilesException("The phone is not connected. Check the connection, then choose Refresh.");
        return ParseStat(result.Output);
    }

    public static List<PhoneFile> ParseStat(string output)
    {
        var files = new List<PhoneFile>();
        foreach (var line in output.Split('\n'))
        {
            var match = StatLine().Match(line.TrimEnd('\r'));
            if (!match.Success) continue;
            var kind = int.Parse(match.Groups["mode"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) & 0xF000;
            if (kind is not (0x4000 or 0x8000)) continue;   // only folders and ordinary files
            files.Add(new PhoneFile(match.Groups["path"].Value.Replace("//", "/"), kind == 0x4000,
                long.Parse(match.Groups["size"].Value, CultureInfo.InvariantCulture),
                DateTime.UnixEpoch.AddSeconds(long.Parse(match.Groups["time"].Value, CultureInfo.InvariantCulture))));
        }
        return files;
    }

    private async Task<bool> IsConnectedAsync() =>
        (await adb.RunAsync(TimeSpan.FromSeconds(5), "-s", target, "shell", "true").ConfigureAwait(false)).ExitCode == 0;

    private static string Reason(string output)
    {
        var line = output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Contains("error", StringComparison.OrdinalIgnoreCase)) ?? "";
        return line.Contains("Permission denied", StringComparison.OrdinalIgnoreCase) ? "The phone does not allow this file to be copied."
            : line.Contains("No such file", StringComparison.OrdinalIgnoreCase) ? "The file is no longer on the phone."
            : line.Length > 0 ? line : "The copy did not finish.";
    }

    /// <summary>Turns a phone file name into one Windows accepts.</summary>
    public static string SafeName(string name)
    {
        var safe = string.Concat(name.Select(c => c < ' ' || "<>:\"/\\|?*".Contains(c) ? '_' : c)).TrimEnd('.', ' ');
        if (safe.Length == 0) return "_";
        return ReservedName().IsMatch(safe) ? "_" + safe : safe;
    }

    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ReservedName();

    private static string Unused(string path)
    {
        if (!Path.Exists(path)) return path;
        var (folder, name, extension) = (Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path), Path.GetExtension(path));
        for (var n = 2; ; n++)
        {
            var next = Path.Combine(folder, $"{name} ({n}){extension}");
            if (!Path.Exists(next)) return next;
        }
    }

    private static long? FreeSpace(string folder)
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace; }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { return null; }   // such as a network folder
    }

    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => $"{bytes / 1024.0:0} KB",
        < 1024L * 1024 * 1024 => $"{bytes / 1048576.0:0.0} MB",
        _ => $"{bytes / 1073741824.0:0.0} GB",
    };

    /// <summary>Quotes text for the phone's shell, so a file name can never run as a command.</summary>
    public static string Quote(string text) => "'" + text.Replace("'", @"'\''") + "'";
}
