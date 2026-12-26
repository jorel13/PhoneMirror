using PhoneMirror.Core;

namespace PhoneMirror.Tests;

internal sealed class FakeAdb : IAdb
{
    public string Devices = "";
    public string Services = "";
    public Action<string>? OnConnect;
    public List<string> Calls = [];

    public Task<AdbResult> RunAsync(TimeSpan timeout, params string[] arguments)
    {
        var call = string.Join(' ', arguments);
        lock (Calls) Calls.Add(call);
        if (arguments[0] == "connect") OnConnect?.Invoke(arguments[1]);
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
