namespace PhoneMirror.Core;

public enum PhoneState { Ready, Announced, Offline, NotApproved }

/// <param name="Id">Hardware serial. Stays the same when the address or port changes.</param>
/// <param name="Target">What to pass to adb or scrcpy: a serial when ready, an address when only announced.</param>
public sealed record Phone(string Id, string? Model, PhoneState State, string Target);

public enum ConnectOutcome { Ready, NotFound, NotApproved, CouldNotConnect }

public sealed record ConnectResult(ConnectOutcome Outcome, Phone? Phone = null);

public sealed class PhoneFinder(IAdb adb)
{
    private static readonly TimeSpan Quick = TimeSpan.FromSeconds(5);
    private readonly Dictionary<string, string> _idByAddress = [];

    public async Task<IReadOnlyList<Phone>> ScanAsync()
    {
        var devices = AdbParser.ParseDevices((await adb.RunAsync(Quick, "devices", "-l").ConfigureAwait(false)).Output);
        var services = AdbParser.ParseConnectServices((await adb.RunAsync(Quick, "mdns", "services").ConfigureAwait(false)).Output);

        var found = new List<Phone>();
        foreach (var device in devices)
        {
            var id = await IdentifyAsync(device).ConfigureAwait(false);
            if (id is null) continue;   // an old address that no longer answers
            var state = device.State switch
            {
                "device" => PhoneState.Ready,
                "unauthorized" or "authorizing" => PhoneState.NotApproved,
                _ => PhoneState.Offline,
            };
            found.Add(new Phone(id, device.Model, state, device.Serial));
        }
        foreach (var service in services)
            found.Add(new Phone(AdbParser.SerialFromWirelessName(service.Name) ?? service.Name, null, PhoneState.Announced, service.Address));

        // One entry per phone. Prefer a working connection, and the wireless name because it follows port changes.
        return [.. found.GroupBy(p => p.Id).Select(g =>
        {
            var best = g.OrderBy(p => p.State).ThenBy(p => AdbParser.SerialFromWirelessName(p.Target) is null).First();
            return best with { Model = best.Model ?? g.Select(p => p.Model).FirstOrDefault(m => m is not null) };
        })];
    }

    /// <summary>Waits for a phone. Pass null to accept any phone.</summary>
    public async Task<ConnectResult> ConnectAsync(string? id, TimeSpan timeout, CancellationToken cancel = default)
    {
        var deadline = DateTime.UtcNow + timeout;
        var tried = new HashSet<string>();
        Phone? last = null;
        while (true)
        {
            var phones = (await ScanAsync().ConfigureAwait(false)).Where(p => id is null || p.Id == id).OrderBy(p => p.State).ToList();
            last = phones.FirstOrDefault() ?? last;
            if (last is { State: PhoneState.Ready } && phones.Count > 0) return new ConnectResult(ConnectOutcome.Ready, last);

            // adb normally connects to announced phones by itself. Ask once per address in case it does not.
            var announced = phones.FirstOrDefault(p => p.State == PhoneState.Announced);
            if (announced is not null && tried.Add(announced.Target))
            {
                await adb.RunAsync(TimeSpan.FromSeconds(8), "connect", announced.Target).ConfigureAwait(false);
                continue;
            }
            if (DateTime.UtcNow >= deadline) break;
            await Task.Delay(500, cancel).ConfigureAwait(false);
        }
        return last?.State switch
        {
            PhoneState.NotApproved => new ConnectResult(ConnectOutcome.NotApproved, last),
            PhoneState.Announced => new ConnectResult(ConnectOutcome.CouldNotConnect, last),
            _ => new ConnectResult(ConnectOutcome.NotFound, last),
        };
    }

    /// <summary>The name the owner gave the phone, such as "Sam's phone".</summary>
    public async Task<string?> GetNameAsync(Phone phone)
    {
        var result = await adb.RunAsync(Quick, "-s", phone.Target, "shell", "settings", "get", "global", "device_name").ConfigureAwait(false);
        var name = result.Output.Trim();
        return result.ExitCode == 0 && name.Length is > 0 and < 100 && name != "null" && !name.Contains('\n') ? name : null;
    }

    private async Task<string?> IdentifyAsync(AdbDevice device)
    {
        if (AdbParser.SerialFromWirelessName(device.Serial) is { } wireless) return wireless;
        if (!device.Serial.Contains(':')) return device.Serial;   // USB
        if (_idByAddress.TryGetValue(device.Serial, out var known)) return known;
        if (device.State != "device") return null;
        var result = await adb.RunAsync(Quick, "-s", device.Serial, "shell", "getprop", "ro.serialno").ConfigureAwait(false);
        var id = result.Output.Trim();
        if (result.ExitCode != 0 || id.Length == 0 || id.Contains('\n')) return null;
        return _idByAddress[device.Serial] = id;
    }
}
