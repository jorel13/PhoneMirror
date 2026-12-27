using System.Collections.Concurrent;

namespace PhoneMirror.Core;

public enum PhoneState { Ready, Announced, Offline, NotApproved }

/// <param name="Id">Hardware serial. Stays the same when the address or port changes.</param>
/// <param name="Target">What to pass to adb or scrcpy: a serial when ready, an address when only announced.</param>
public sealed record Phone(string Id, string? Model, PhoneState State, string Target)
{
    /// <summary>USB phones are listed under their hardware serial; Wi-Fi ones under an address or a wireless name.</summary>
    public bool IsUsb => Target == Id && !Target.StartsWith("emulator-", StringComparison.Ordinal);
}

public enum ConnectOutcome { Ready, NotFound, NotApproved, CouldNotConnect }

public sealed record ConnectResult(ConnectOutcome Outcome, Phone? Phone = null);

public sealed class PhoneFinder(IAdb adb)
{
    private static readonly TimeSpan Quick = TimeSpan.FromSeconds(5);
    private readonly ConcurrentDictionary<string, string> _idByAddress = new();

    /// <summary>One entry per phone, using its best connection.</summary>
    public async Task<IReadOnlyList<Phone>> ScanAsync() =>
        [.. (await ScanConnectionsAsync().ConfigureAwait(false)).GroupBy(p => p.Id).Select(g =>
        {
            var best = ByPreference(g).First();
            return best with { Model = best.Model ?? g.Select(p => p.Model).FirstOrDefault(m => m is not null) };
        })];

    /// <summary>Phones plugged in by cable, including ones that have not approved this PC.</summary>
    public async Task<IReadOnlyList<Phone>> ScanUsbAsync() =>
        [.. (await ScanConnectionsAsync().ConfigureAwait(false)).Where(p => p.IsUsb).OrderBy(p => p.State)];

    // Prefer a working connection, then Wi-Fi so that unplugging a charging phone does not close its window.
    // The wireless name comes before a plain address because it follows port changes.
    private static IEnumerable<Phone> ByPreference(IEnumerable<Phone> connections) =>
        connections.OrderBy(p => p.State).ThenBy(p => p.IsUsb).ThenBy(p => AdbParser.SerialFromWirelessName(p.Target) is null);

    private async Task<List<Phone>> ScanConnectionsAsync()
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
        return found;
    }

    /// <summary>Waits for a phone. Pass null to accept any phone.</summary>
    public async Task<ConnectResult> ConnectAsync(string? id, TimeSpan timeout, CancellationToken cancel = default)
    {
        var deadline = DateTime.UtcNow + timeout;
        var tried = new HashSet<string>();
        List<Phone> last = [];
        while (true)
        {
            var seen = ByPreference((await ScanConnectionsAsync().ConfigureAwait(false)).Where(p => id is null || p.Id == id)).ToList();
            if (seen.Count > 0) last = seen;

            var ready = seen.Where(p => p.State == PhoneState.Ready).ToList();
            foreach (var phone in ready)
            {
                // adb can list Wi-Fi as working for a while after it drops, so check it when there is another way in.
                if (ready.Count > 1 && !await AnswersAsync(phone).ConfigureAwait(false)) continue;
                return new ConnectResult(ConnectOutcome.Ready, phone);
            }

            // adb normally connects to announced phones by itself. Ask once per address in case it does not.
            var announced = seen.FirstOrDefault(p => p.State == PhoneState.Announced && !tried.Contains(p.Target));
            if (announced is not null)
            {
                tried.Add(announced.Target);
                await adb.RunAsync(TimeSpan.FromSeconds(8), "connect", announced.Target).ConfigureAwait(false);
                continue;
            }
            if (DateTime.UtcNow >= deadline) break;
            await Task.Delay(500, cancel).ConfigureAwait(false);
        }
        // Waiting for approval comes first: it is the one problem a tap on the phone can fix.
        if (last.FirstOrDefault(p => p.State == PhoneState.NotApproved) is { } waiting)
            return new ConnectResult(ConnectOutcome.NotApproved, waiting);
        if (last.FirstOrDefault(p => p.State == PhoneState.Announced) is { } visible)
            return new ConnectResult(ConnectOutcome.CouldNotConnect, visible);
        return new ConnectResult(ConnectOutcome.NotFound, last.FirstOrDefault());
    }

    private async Task<bool> AnswersAsync(Phone phone) =>
        (await adb.RunAsync(TimeSpan.FromSeconds(3), "-s", phone.Target, "shell", "true").ConfigureAwait(false)).ExitCode == 0;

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
