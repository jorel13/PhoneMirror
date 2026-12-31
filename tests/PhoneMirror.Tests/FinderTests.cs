using PhoneMirror.Core;

namespace PhoneMirror.Tests;

internal sealed class FakeAdb : IAdb
{
    public string Devices = "";
    public string Services = "";
    public Action<string>? OnConnect;
    public List<string> Calls = [];
    public List<string> Dead = [];

    public Func<string[], AdbResult>? Shell;
    public Func<string, string, CancellationToken, Task<AdbResult>>? Pull;

    public Task<AdbResult> PullAsync(string serial, string remotePath, string localPath, CancellationToken cancel) =>
        Pull!(remotePath, localPath, cancel);

    public Task<AdbResult> RunAsync(TimeSpan timeout, params string[] arguments)
    {
        var call = string.Join(' ', arguments);
        lock (Calls) Calls.Add(call);
        if (Shell is not null) return Task.FromResult(Shell(arguments));
        if (arguments[0] == "connect") OnConnect?.Invoke(arguments[1]);
        if (call.EndsWith("shell true") && Dead.Any(d => call.Contains(d))) return Task.FromResult(new AdbResult(1, "error: closed"));
        return Task.FromResult(new AdbResult(0, call switch
        {
            "devices -l" => Devices,
            "mdns services" => Services,
            _ when call.EndsWith("getprop ro.serialno") => "TEST123\n",
            _ => "",
        }));
    }
}

public class FinderTests
{
    private const string Wireless = "adb-TEST123-abCD12._adb-tls-connect._tcp";
    private const string Announcement = "adb-TEST123-abCD12\t_adb-tls-connect._tcp\t192.0.2.5:38603\n";
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(50);

    [Fact]
    public async Task Same_phone_over_usb_address_and_wireless_is_one_entry()
    {
        var adb = new FakeAdb
        {
            Devices = $"TEST123 device model:A\n192.0.2.5:38603 device model:A\n{Wireless} device model:A\n192.0.2.5:1111 offline\n",
            Services = Announcement,
        };
        var phone = Assert.Single(await new PhoneFinder(adb).ScanAsync());
        Assert.Equal(new Phone("TEST123", "A", PhoneState.Ready, Wireless), phone);
    }

    [Fact]
    public async Task Working_usb_beats_offline_wireless()
    {
        var adb = new FakeAdb { Devices = $"{Wireless} offline\nTEST123 device\n" };
        Assert.Equal("TEST123", Assert.Single(await new PhoneFinder(adb).ScanAsync()).Target);
    }

    [Fact]
    public async Task Usb_is_used_when_wifi_is_listed_but_does_not_answer()
    {
        var adb = new FakeAdb { Devices = $"{Wireless} device\nTEST123 device\n" };
        Assert.Equal(Wireless, (await new PhoneFinder(adb).ConnectAsync("TEST123", Short)).Phone!.Target);
        adb.Dead.Add(Wireless);
        Assert.Equal("TEST123", (await new PhoneFinder(adb).ConnectAsync("TEST123", Short)).Phone!.Target);
    }

    [Theory]
    [InlineData(Wireless + " offline\nTEST123 unauthorized\n", "")]
    [InlineData("TEST123 unauthorized\n", Announcement)]
    public async Task Usb_waiting_for_approval_is_not_hidden_by_broken_wifi(string devices, string services)
    {
        var adb = new FakeAdb { Devices = devices, Services = services };
        Assert.Equal(ConnectOutcome.NotApproved, (await new PhoneFinder(adb).ConnectAsync("TEST123", Short)).Outcome);
    }

    [Fact]
    public async Task Usb_scan_ignores_wifi_phones_and_emulators()
    {
        var adb = new FakeAdb { Devices = $"{Wireless} device\nemulator-5554 device\nUSB456 unauthorized\n" };
        var phone = Assert.Single(await new PhoneFinder(adb).ScanUsbAsync());
        Assert.Equal(new Phone("USB456", null, PhoneState.NotApproved, "USB456"), phone);
    }

    [Fact]
    public void Finds_scrcpy_in_a_versioned_folder_only_with_adb_beside_it()
    {
        var root = Directory.CreateTempSubdirectory("PhoneMirrorTests").FullName;
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, "scrcpy", "scrcpy-win64-v5.2")).FullName;
            var exe = Path.Combine(folder, "scrcpy.exe");
            File.WriteAllText(exe, "");
            Assert.Null(Scrcpy.Find(root, root));
            File.WriteAllText(Path.Combine(folder, "adb.exe"), "");
            Assert.Equal(exe, Scrcpy.Find(root, root));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task Connects_to_announced_phone_once()
    {
        var adb = new FakeAdb { Services = Announcement };
        adb.OnConnect = address => adb.Devices = $"{address} device\n";
        var result = await new PhoneFinder(adb).ConnectAsync("TEST123", TimeSpan.FromSeconds(5));
        Assert.Equal(ConnectOutcome.Ready, result.Outcome);
        Assert.Single(adb.Calls, c => c.StartsWith("connect"));
    }

    [Fact]
    public async Task Failures_are_told_apart()
    {
        Assert.Equal(ConnectOutcome.NotFound, (await new PhoneFinder(new FakeAdb()).ConnectAsync(null, Short)).Outcome);
        Assert.Equal(ConnectOutcome.CouldNotConnect,
            (await new PhoneFinder(new FakeAdb { Services = Announcement }).ConnectAsync(null, Short)).Outcome);
        Assert.Equal(ConnectOutcome.NotApproved,
            (await new PhoneFinder(new FakeAdb { Devices = "TEST123 unauthorized\n" }).ConnectAsync(null, Short)).Outcome);
    }

    [Fact]
    public async Task Does_not_connect_to_a_different_phone()
    {
        var adb = new FakeAdb { Devices = "OTHER99 device\n" };
        Assert.Equal(ConnectOutcome.NotFound, (await new PhoneFinder(adb).ConnectAsync("TEST123", Short)).Outcome);
    }
}
