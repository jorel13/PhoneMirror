using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace PhoneMirror.Core;

public sealed record AdbDevice(string Serial, string State, string? Model);

public sealed record AdbService(string Name, string Address);

public static partial class AdbParser
{
    [GeneratedRegex(@"^(?<serial>.+?)\s+(?<state>device|offline|unauthorized|authorizing|connecting|no permissions|recovery|sideload)\b(?<rest>.*)$")]
    private static partial Regex DeviceLine();

    [GeneratedRegex(@"^(?<name>.+?)\s+_adb-tls-(?<kind>connect|pairing)\._tcp\.?\s+(?<address>\S+:\d+)\s*$")]
    private static partial Regex ServiceLine();

    [GeneratedRegex(@"\bmodel:(?<model>\S+)")]
    private static partial Regex ModelField();

    // Wireless names look like adb-<hardware serial>-<6 random characters>, sometimes followed by " (2)".
    [GeneratedRegex(@"^adb-(?<serial>.+)-[A-Za-z0-9]{6}(\s\(\d+\))?(\._adb-tls-connect\._tcp\.?)?$")]
    private static partial Regex WirelessName();

    public static IReadOnlyList<AdbDevice> ParseDevices(string output) =>
        [.. Lines(output)
            .Where(l => !l.StartsWith("List of devices", StringComparison.Ordinal) && !l.StartsWith('*'))
            .Select(l => DeviceLine().Match(l))
            .Where(m => m.Success)
            .Select(m =>
            {
                var model = ModelField().Match(m.Groups["rest"].Value);
                return new AdbDevice(m.Groups["serial"].Value, m.Groups["state"].Value,
                    model.Success ? model.Groups["model"].Value.Replace('_', ' ') : null);
            })];

    public static IReadOnlyList<AdbService> ParseConnectServices(string output) => ParseServices(output, "connect");

    public static IReadOnlyList<AdbService> ParsePairingServices(string output) => ParseServices(output, "pairing");

    private static IReadOnlyList<AdbService> ParseServices(string output, string kind) =>
        [.. Lines(output)
            .Select(l => ServiceLine().Match(l))
            .Where(m => m.Success && m.Groups["kind"].Value == kind)
            .Select(m => new AdbService(m.Groups["name"].Value, m.Groups["address"].Value))];

    /// <summary>The hardware serial inside a wireless name, or null if it is not one.</summary>
    public static string? SerialFromWirelessName(string name)
    {
        var match = WirelessName().Match(name);
        return match.Success ? match.Groups["serial"].Value : null;
    }

    private static IEnumerable<string> Lines(string output) =>
        output.Split('\n').Select(l => l.TrimEnd('\r', ' ')).Where(l => l.Length > 0);
}

public sealed record AdbResult(int ExitCode, string Output);

public interface IAdb
{
    Task<AdbResult> RunAsync(TimeSpan timeout, params string[] arguments);

    /// <summary>Copies one file from the phone. Cancelling stops it and throws.</summary>
    Task<AdbResult> PullAsync(string serial, string remotePath, string localPath, CancellationToken cancel);
}

/// <summary>Runs adb commands. The adb server is shared with other tools, so this never stops it.</summary>
public sealed class AdbClient(string adbPath) : IAdb
{
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private bool _serverStarted;

    public async Task<AdbResult> RunAsync(TimeSpan timeout, params string[] arguments)
    {
        using var cancel = new CancellationTokenSource(timeout);
        try { return await RunAsync(arguments, cancel).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            _serverStarted = false;
            return new AdbResult(-1, "adb did not answer in time");
        }
    }

    public async Task<AdbResult> PullAsync(string serial, string remotePath, string localPath, CancellationToken cancel)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        return await RunAsync(["-s", serial, "pull", remotePath, localPath], stop).ConfigureAwait(false);
    }

    private async Task<AdbResult> RunAsync(string[] arguments, CancellationTokenSource cancel)
    {
        await EnsureServerAsync().ConfigureAwait(false);
        using var process = new Process { StartInfo = NewStartInfo(arguments) };
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.StandardOutputEncoding = process.StartInfo.StandardErrorEncoding = Encoding.UTF8;
        cancel.Token.ThrowIfCancellationRequested();
        process.Start();
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancel.Token);
            var error = process.StandardError.ReadToEndAsync(cancel.Token);
            await process.WaitForExitAsync(cancel.Token).ConfigureAwait(false);
            return new AdbResult(process.ExitCode, await output.ConfigureAwait(false) + await error.ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(); } catch (InvalidOperationException) { }
            process.WaitForExit(2000);   // so it lets go of the file it was writing
            throw;
        }
    }

    // Started without redirected output: a new server would inherit the pipes and keep them open forever.
    private async Task EnsureServerAsync()
    {
        if (_serverStarted) return;
        await _startLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_serverStarted) return;
            using var process = Process.Start(NewStartInfo(["start-server"]))!;
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try
            {
                await process.WaitForExitAsync(cancel.Token).ConfigureAwait(false);
                _serverStarted = process.ExitCode == 0;
            }
            catch (OperationCanceledException) { process.Kill(); }
        }
        finally { _startLock.Release(); }
    }

    private ProcessStartInfo NewStartInfo(IEnumerable<string> arguments) =>
        new(adbPath, arguments) { UseShellExecute = false, CreateNoWindow = true };
}
