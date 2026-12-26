using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace PhoneMirror.Core;

/// <summary>A one-time name and password that the phone reads from a QR code.</summary>
public sealed record PairingOffer(string ServiceName, string Password)
{
    private const string Characters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    public string QrText => $"WIFI:T:ADB;S:{ServiceName};P:{Password};;";

    public static PairingOffer Create() =>
        new("phonemirror-" + RandomNumberGenerator.GetString(Characters, 8), RandomNumberGenerator.GetString(Characters, 12));
}

/// <param name="PhoneId">Hardware serial of the paired phone, when adb reports it.</param>
public sealed record PairResult(bool Paired, string? PhoneId, string Message);

public sealed partial class Pairer(IAdb adb)
{
    [GeneratedRegex(@"\[guid=(?<guid>[^\]]+)\]")]
    private static partial Regex Guid();

    /// <summary>Waits until a phone scans the offer's QR code, then pairs with it.</summary>
    public async Task<PairResult> PairAsync(PairingOffer offer, CancellationToken cancel)
    {
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            var output = (await adb.RunAsync(TimeSpan.FromSeconds(5), "mdns", "services").ConfigureAwait(false)).Output;
            // The phone announces the name from our QR code, so another phone that is pairing nearby is never picked.
            var service = AdbParser.ParsePairingServices(output)
                .FirstOrDefault(s => s.Name == offer.ServiceName || s.Name.StartsWith(offer.ServiceName + " (", StringComparison.Ordinal));
            if (service is not null)
            {
                cancel.ThrowIfCancellationRequested();
                var result = await adb.RunAsync(TimeSpan.FromSeconds(20), "pair", service.Address, offer.Password).ConfigureAwait(false);
                var paired = result.ExitCode == 0 && result.Output.Contains("Successfully paired", StringComparison.OrdinalIgnoreCase);
                var guid = Guid().Match(result.Output);
                var id = guid.Success ? AdbParser.SerialFromWirelessName(guid.Groups["guid"].Value) : null;
                return new PairResult(paired, paired ? id : null, result.Output.Trim());
            }
            await Task.Delay(500, cancel).ConfigureAwait(false);
        }
    }
}
