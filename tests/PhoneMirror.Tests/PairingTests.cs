using PhoneMirror.Core;

namespace PhoneMirror.Tests;

public class PairingTests
{
    private sealed class PairAdb(string services, AdbResult pairResult) : IAdb
    {
        public Task<AdbResult> PullAsync(string serial, string remotePath, string localPath, CancellationToken cancel) => throw new NotSupportedException();

        public List<string> PairCalls = [];

        public Task<AdbResult> RunAsync(TimeSpan timeout, params string[] arguments)
        {
            if (arguments[0] != "pair") return Task.FromResult(new AdbResult(0, services));
            PairCalls.Add(string.Join(' ', arguments));
            return Task.FromResult(pairResult);
        }
    }

    private static readonly PairingOffer Offer = new("phonemirror-Abc", "Secret123");

    [Fact]
    public void Offers_are_unique_and_safe_inside_a_qr_code()
    {
        var offers = Enumerable.Range(0, 200).Select(_ => PairingOffer.Create()).ToList();
        Assert.Equal(200, offers.Select(o => o.Password).Distinct().Count());
        Assert.All(offers, o => Assert.Matches("^WIFI:T:ADB;S:phonemirror-[A-Za-z0-9]{8};P:[A-Za-z0-9]{12};;$", o.QrText));
    }

    [Fact]
    public async Task Pairs_only_with_the_phone_that_scanned_our_code()
    {
        var adb = new PairAdb(
            "adb-OTHER99-zzZZ99\t_adb-tls-pairing._tcp\t192.0.2.9:1111\n" +
            "phonemirror-Abc\t_adb-tls-connect._tcp\t192.0.2.5:2222\n" +
            "phonemirror-Abc\t_adb-tls-pairing._tcp\t192.0.2.5:3333\n",
            new AdbResult(0, "Successfully paired to 192.0.2.5:3333 [guid=adb-TEST123-abCD12]\r\n"));
        var result = await new Pairer(adb).PairAsync(Offer, CancellationToken.None);
        Assert.True(result.Paired);
        Assert.Equal("TEST123", result.PhoneId);
        Assert.Equal(["pair 192.0.2.5:3333 Secret123"], adb.PairCalls);
    }

    [Theory]
    [InlineData(1, "error: protocol fault")]
    [InlineData(0, "Failed: Wrong password or connection was dropped.")]
    public async Task Reports_failure(int exitCode, string output)
    {
        var adb = new PairAdb("phonemirror-Abc\t_adb-tls-pairing._tcp\t192.0.2.5:3333\n", new AdbResult(exitCode, output));
        var result = await new Pairer(adb).PairAsync(Offer, CancellationToken.None);
        Assert.False(result.Paired);
        Assert.Null(result.PhoneId);
    }

    [Fact]
    public async Task Stops_waiting_when_cancelled()
    {
        var adb = new PairAdb("", new AdbResult(0, ""));
        using var cancel = new CancellationTokenSource(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new Pairer(adb).PairAsync(Offer, cancel.Token));
        Assert.Empty(adb.PairCalls);
    }
}
