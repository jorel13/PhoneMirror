using Microsoft.Win32;
using PhoneMirror.Core;

namespace PhoneMirror.App;

internal sealed class SettingsForm : Form
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public SettingsForm(Settings settings, Action save)
    {
        Text = $"PhoneMirror {Application.ProductVersion} settings";
        Font = SystemFonts.MessageBoxFont!;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        var layout = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Padding = new Padding(16),
        };
        layout.Controls.Add(Check("Turn the phone's screen off while connected", settings.TurnPhoneScreenOff, v => { settings.TurnPhoneScreenOff = v; save(); }));
        layout.Controls.Add(Check("Play the phone's sound on this PC", settings.PlaySoundOnPc, v => { settings.PlaySoundOnPc = v; save(); }));
        layout.Controls.Add(Check("Start PhoneMirror when I sign in to Windows", StartsWithWindows(), SetStartWithWindows));
        layout.Controls.Add(new Label { Text = "Changes to screen and sound apply the next time you connect.", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 4, 3, 14) });

        var phones = new ListBox { Width = 380, Height = 90, AccessibleName = "Remembered phones" };
        var forget = new Button { Text = "Forget this phone", AutoSize = true, Enabled = false };
        void Fill()
        {
            phones.Items.Clear();
            foreach (var phone in settings.Phones) phones.Items.Add(phone.Name);
            forget.Enabled = false;
        }
        phones.SelectedIndexChanged += (_, _) => forget.Enabled = phones.SelectedIndex >= 0;
        forget.Click += (_, _) =>
        {
            settings.Forget(settings.Phones[phones.SelectedIndex].Id);
            save();
            Fill();
        };
        Fill();
        layout.Controls.Add(new Label { Text = "Remembered phones", AutoSize = true });
        layout.Controls.Add(phones);
        layout.Controls.Add(forget);
        Controls.Add(layout);
    }

    private static CheckBox Check(string text, bool value, Action<bool> changed)
    {
        var box = new CheckBox { Text = text, Checked = value, AutoSize = true };
        box.CheckedChanged += (_, _) => changed(box.Checked);
        return box;
    }

    private static bool StartsWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue("PhoneMirror") is not null;
    }

    private static void SetStartWithWindows(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) key.SetValue("PhoneMirror", $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue("PhoneMirror", throwOnMissingValue: false);
    }
}
