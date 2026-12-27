using PhoneMirror.Core;

namespace PhoneMirror.Tests;

/// <summary>Runs only when PHONEMIRROR_REAL_PHONE=1 and a paired phone is on the network.</summary>
public class RealPhoneTests
{
    [Fact]
    public async Task Finds_and_names_a_real_phone()
    {
        if (Environment.GetEnvironmentVariable("PHONEMIRROR_REAL_PHONE") != "1") return;
        var scrcpy = Scrcpy.Find(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        Assert.NotNull(scrcpy);
        var finder = new PhoneFinder(new AdbClient(Scrcpy.AdbBeside(scrcpy)));
        var result = await finder.ConnectAsync(null, TimeSpan.FromSeconds(20));
        Assert.Equal(ConnectOutcome.Ready, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(await finder.GetNameAsync(result.Phone!)));
    }
}
