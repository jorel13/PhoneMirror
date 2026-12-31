using PhoneMirror.Core;

namespace PhoneMirror.Tests;

public sealed class PhoneFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("PhoneMirrorTests").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static PhoneFile File_(string path, long size = 5) => new(path, false, size, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));

    private static FakeAdb Phone(string listing = "", int exit = 0) => new()
    {
        Shell = _ => new AdbResult(exit, listing),
        Pull = async (remote, local, _) => { await File.WriteAllTextAsync(local, "hello"); return new AdbResult(0, ""); },
    };

    private string[] Names() => [.. Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(_folder, f)).Order()];

    [Fact]
    public void Parses_files_folders_and_awkward_names()
    {
        var files = PhoneFiles.ParseStat("41f8 3452 1766700000 /sdcard//My Folder\n81b0 12 1766700000 /sdcard//it's 日本 a.jpg\r\na1ff 5 1 /sdcard/link\nfind: error\n");
        Assert.Equal(["My Folder", "it's 日本 a.jpg"], files.Select(f => f.Name));
        Assert.Equal([true, false], files.Select(f => f.IsFolder));
        Assert.Equal("/sdcard/My Folder", files[0].Path);
        Assert.Equal(12, files[1].Size);
    }

    [Fact]
    public async Task Folder_listing_has_folders_first_then_newest_files()
    {
        var adb = Phone("81b0 1 100 /sdcard/old.txt\n41f8 1 1 /sdcard/b\n81b0 1 200 /sdcard/new.txt\n41f8 1 2 /sdcard/A\n");
        Assert.Equal(["A", "b", "new.txt", "old.txt"], (await new PhoneFiles(adb, "T").ListFolderAsync("/sdcard")).Select(f => f.Name));
    }

    [Theory]
    [InlineData(3, "does not allow")]
    [InlineData(1, "not connected")]
    public async Task Listing_failures_are_told_apart(int exit, string expected)
    {
        var error = await Assert.ThrowsAsync<PhoneFilesException>(() => new PhoneFiles(Phone("", exit), "T").ListFolderAsync("/sdcard/x"));
        Assert.Contains(expected, error.Message);
    }

    [Theory]
    [InlineData("a:b?.jpg", "a_b_.jpg")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("name. ", "name")]
    [InlineData("...", "_")]
    [InlineData("日本.jpg", "日本.jpg")]
    public void Names_are_made_safe_for_windows(string name, string expected) => Assert.Equal(expected, PhoneFiles.SafeName(name));

    [Fact]
    public void Quoting_keeps_a_name_from_running_as_a_command() => Assert.Equal(@"'a'\''; rm x'", PhoneFiles.Quote("a'; rm x"));

    [Fact]
    public async Task Existing_files_are_kept()
    {
        File.WriteAllText(Path.Combine(_folder, "a.jpg"), "mine");
        var result = await new PhoneFiles(Phone(), "T").CopyAsync([File_("/sdcard/x/a.jpg"), File_("/sdcard/y/a.jpg")], _folder, null, default);
        Assert.Equal(2, result.Copied);
        Assert.Equal(["a (2).jpg", "a (3).jpg", "a.jpg"], Names());
        Assert.Equal("mine", File.ReadAllText(Path.Combine(_folder, "a.jpg")));
        Assert.Equal(File_("").ModifiedUtc, File.GetLastWriteTimeUtc(Path.Combine(_folder, "a (2).jpg")));
    }

    [Fact]
    public async Task Folders_keep_their_structure()
    {
        var adb = Phone("81b0 5 1 /sdcard/Trip//one.jpg\n81b0 5 1 /sdcard/Trip/day:2/two.jpg\n");
        var result = await new PhoneFiles(adb, "T").CopyAsync([new PhoneFile("/sdcard/Trip", true, 0, default)], _folder, null, default);
        Assert.Equal(2, result.Copied);
        Assert.Equal([Path.Combine("Trip", "day_2", "two.jpg"), Path.Combine("Trip", "one.jpg")], Names());
    }

    [Fact]
    public async Task One_failure_does_not_stop_the_rest()
    {
        var adb = Phone();
        var pull = adb.Pull!;
        adb.Pull = (remote, local, c) => remote.EndsWith("bad") ? Task.FromResult(new AdbResult(1, "adb: error: failed to stat: No such file or directory")) : pull(remote, local, c);
        var result = await new PhoneFiles(adb, "T").CopyAsync([File_("/sdcard/bad"), File_("/sdcard/good")], _folder, null, default);
        Assert.Equal((1, false), (result.Copied, result.PhoneLost));
        Assert.Contains("no longer", Assert.Single(result.Failures).Reason);
        Assert.Equal(["good"], Names());
    }

    [Fact]
    public async Task Stops_when_the_phone_goes_away()
    {
        var adb = Phone("", exit: 1);
        var tries = 0;
        adb.Pull = (_, local, _) => { tries++; File.WriteAllText(local, "ha"); return Task.FromResult(new AdbResult(1, "adb: error: device offline")); };
        var result = await new PhoneFiles(adb, "T").CopyAsync([File_("/sdcard/a"), File_("/sdcard/b")], _folder, null, default);
        Assert.True(result.PhoneLost);
        Assert.Equal(1, tries);
        Assert.Empty(Names());
    }

    [Fact]
    public async Task Cancel_and_stall_leave_nothing_behind()
    {
        var adb = Phone();
        adb.Pull = async (_, local, cancel) => { File.WriteAllText(local, "ha"); await Task.Delay(Timeout.Infinite, cancel); return new AdbResult(0, ""); };
        using var cancel = new CancellationTokenSource(300);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new PhoneFiles(adb, "T").CopyAsync([File_("/sdcard/a")], _folder, null, cancel.Token));
        Assert.Empty(Names());
        var stalled = await new PhoneFiles(adb, "T") { StallTime = TimeSpan.FromMilliseconds(500) }.CopyAsync([File_("/sdcard/a")], _folder, null, default);
        Assert.Contains("stopped responding", Assert.Single(stalled.Failures).Reason);
        Assert.Empty(Names());
    }

    [Fact]
    public async Task Refuses_when_the_disk_is_too_small() =>
        Assert.Contains("not enough space", (await Assert.ThrowsAsync<PhoneFilesException>(() =>
            new PhoneFiles(Phone(), "T").CopyAsync([File_("/sdcard/a", long.MaxValue)], _folder, null, default))).Message);
}
