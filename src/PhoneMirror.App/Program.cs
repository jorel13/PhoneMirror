using PhoneMirror.Core;

namespace PhoneMirror.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var single = new Mutex(true, @"Local\PhoneMirror", out var first);
        if (!first)
        {
            MessageBox.Show("PhoneMirror is already running. Look for its icon near the clock.", "PhoneMirror");
            return;
        }
        Application.Run(new TrayContext(new SettingsStore(SettingsStore.DefaultPath)));
    }
}
