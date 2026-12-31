using System.Diagnostics;
using PhoneMirror.Core;

namespace PhoneMirror.App;

internal sealed class TrayContext : ApplicationContext
{
    private static readonly TimeSpan SearchTime = TimeSpan.FromSeconds(20);

    private readonly SettingsStore _store;
    private readonly Settings _settings;
    private readonly SynchronizationContext _ui;
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu = new();
    private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 4000 };
    private readonly Dictionary<string, MirrorSession> _sessions = [];
    private readonly HashSet<string> _busy = [];
    private readonly Dictionary<string, FilesForm> _fileForms = [];
    private readonly string? _scrcpy;
    private readonly AdbClient? _adb;
    private readonly PhoneFinder? _finder;
    private IReadOnlyList<Phone> _phones = [];
    private SettingsForm? _settingsForm;
    private SetupWizard? _wizard;
    private bool _scanning;

    public TrayContext(SettingsStore store)
    {
        _store = store;
        _settings = store.Load();
        _ = _menu.Handle;   // installs the Windows Forms synchronization context
        _ui = SynchronizationContext.Current!;
        _scrcpy = Scrcpy.Find(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        if (_scrcpy is not null)
        {
            _adb = new AdbClient(Scrcpy.AdbBeside(_scrcpy));
            _finder = new PhoneFinder(_adb);
        }

        _menu.Opening += (_, e) => { BuildMenu(); e.Cancel = false; };
        _icon = new NotifyIcon { Icon = new Icon(typeof(TrayContext).Assembly.GetManifestResourceStream("PhoneMirror.ico")!, SystemInformation.SmallIconSize), Text = "PhoneMirror", ContextMenuStrip = _menu, Visible = true };
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) ConnectDefault(); };
        _refresh.Tick += async (_, _) => await RefreshPhonesAsync();
        _refresh.Start();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        await RefreshPhonesAsync();
        if (_settings.Phones.Count == 0 && !_phones.Any(p => p.State == PhoneState.Ready)) ShowWizard();
    }

    private void BuildMenu()
    {
        _menu.Items.Clear();
        _menu.Items.Add(new ToolStripMenuItem($"PhoneMirror {Application.ProductVersion}") { Enabled = false });
        _menu.Items.Add(new ToolStripSeparator());

        var ids = _settings.Phones.Select(p => p.Id).Union(_phones.Select(p => p.Id)).ToList();
        foreach (var id in ids)
        {
            var open = _sessions.ContainsKey(id);
            var item = new ToolStripMenuItem($"{(open ? "Disconnect" : "Connect")} {Escape(NameOf(id))}  ({Describe(id)})")
            {
                Checked = open,
                Enabled = !_busy.Contains(id),
            };
            item.Click += (_, _) => { if (open) Disconnect(id); else Connect(id); };
            _menu.Items.Add(item);
        }
        if (ids.Count == 1)
            _menu.Items.Add(new ToolStripMenuItem("Get files from phone...", null, (_, _) => GetFiles(ids[0])) { Enabled = !_busy.Contains(ids[0]) });
        else if (ids.Count > 1)
            _menu.Items.Add(new ToolStripMenuItem("Get files from phone", null,
                [.. ids.Select(id => new ToolStripMenuItem(Escape(NameOf(id)), null, (_, _) => GetFiles(id)) { Enabled = !_busy.Contains(id) })]));
        _menu.Items.Add("Add a phone...", null, (_, _) => ShowWizard());

        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Settings...", null, (_, _) => ShowSettings());
        _menu.Items.Add("User guide", null, (_, _) => ShowGuide());
        _menu.Items.Add("Exit", null, (_, _) => ExitThread());
    }

    private string Describe(string id)
    {
        if (_sessions.ContainsKey(id)) return "open";
        if (_busy.Contains(id)) return "connecting";
        var phone = _phones.FirstOrDefault(p => p.Id == id);
        return phone?.State switch
        {
            PhoneState.Ready when phone.IsUsb => "ready, USB cable",
            PhoneState.Ready or PhoneState.Announced => "ready",
            PhoneState.NotApproved => "needs approval on the phone",
            _ => "not found",
        };
    }

    private string NameOf(string id) =>
        _settings.NameOf(id) ?? _phones.FirstOrDefault(p => p.Id == id)?.Model ?? "phone";

    private void ConnectDefault()
    {
        if (_settings.LastPhoneId is { } last) Connect(last);
        else if (_phones.Count > 0 || _settings.Phones.Count > 0) Connect(null);
        else ShowWizard();
    }

    private async Task RefreshPhonesAsync()
    {
        if (_finder is null || _scanning) return;
        _scanning = true;
        try { _phones = await _finder.ScanAsync(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { _phones = []; }
        finally { _scanning = false; }
    }

    private async void Connect(string? id)
    {
        if (_finder is null || _scrcpy is null) { ScrcpyMissing(); return; }
        var key = id ?? "";
        if ((id is not null && _sessions.ContainsKey(id)) || !_busy.Add(key)) return;
        _icon.Text = "PhoneMirror - connecting";
        try
        {
            var result = await _finder.ConnectAsync(id, SearchTime);
            if (result.Outcome != ConnectOutcome.Ready)
            {
                _busy.Remove(key);
                var (title, text) = Explain(result.Outcome);
                Problem(title, text, () => Connect(id));
                return;
            }
            var phone = result.Phone!;
            if (_sessions.ContainsKey(phone.Id)) return;
            _settings.Remember(phone.Id, await _finder.GetNameAsync(phone) ?? _settings.NameOf(phone.Id) ?? phone.Model ?? "Phone");
            _store.Save(_settings);
            Open(phone);
        }
        catch (Exception e)
        {
            _busy.Remove(key);
            Problem("Something went wrong", e.Message, () => Connect(id));
        }
        finally
        {
            _busy.Remove(key);
            _icon.Text = "PhoneMirror";
        }
    }

    private async void GetFiles(string id)
    {
        if (_finder is null || _adb is null) { ScrcpyMissing(); return; }
        if (_fileForms.TryGetValue(id, out var open)) { open.Activate(); return; }
        if (!_busy.Add(id)) return;
        _icon.Text = "PhoneMirror - connecting";
        try
        {
            var result = await _finder.ConnectAsync(id, SearchTime);
            if (result.Outcome != ConnectOutcome.Ready)
            {
                _busy.Remove(id);
                var (title, text) = Explain(result.Outcome);
                Problem(title, text, () => GetFiles(id));
                return;
            }
            var form = new FilesForm(new PhoneFiles(_adb, result.Phone!.Target), NameOf(id)) { Icon = _icon.Icon };
            form.FormClosed += (_, _) => _fileForms.Remove(id);
            _fileForms[id] = form;
            form.Show();
            form.Activate();
        }
        catch (Exception e)
        {
            _busy.Remove(id);
            Problem("Something went wrong", e.Message, () => GetFiles(id));
        }
        finally
        {
            _busy.Remove(id);
            _icon.Text = "PhoneMirror";
        }
    }

    private void Open(Phone phone)
    {
        var name = NameOf(phone.Id);
        var session = new MirrorSession(_scrcpy!, Scrcpy.BuildArguments(_settings, phone.Target, name));
        session.Ended += (code, output, closing) => _ui.Post(_ =>
        {
            _sessions.Remove(phone.Id);
            session.Dispose();
            if (code == 0 || closing) return;
            if (code == Scrcpy.DeviceDisconnected)
                Problem($"{name} disconnected", "The connection to the phone was lost. Check that it is on Wi-Fi and that Wireless debugging is on, or plug it in with a USB cable.", () => Connect(phone.Id));
            else
                Problem($"Could not show {name}", output, () => Connect(phone.Id));
        }, null);
        session.Start();
        _sessions[phone.Id] = session;
    }

    private void Disconnect(string id)
    {
        if (_sessions.TryGetValue(id, out var session)) session.Close();
    }

    private static (string Title, string Text) Explain(ConnectOutcome outcome) => outcome switch
    {
        ConnectOutcome.NotApproved => ("The phone has not approved this PC",
            "Unlock the phone and tap Allow on the debugging message, then choose Retry."),
        ConnectOutcome.CouldNotConnect => ("Found the phone, but could not connect",
            "This PC may need to be paired again. Right-click the PhoneMirror icon and choose Add a phone.\n\n" +
            "If USB debugging is on, you can also plug the phone in with a cable and choose Retry."),
        _ => ("Could not find the phone",
            "1. Check that the phone is on the same Wi-Fi network as this PC.\n" +
            "2. On the phone, open Developer options and turn on Wireless debugging.\n" +
            "3. If it is already on, turn it off and on again.\n\n" +
            "Or, if USB debugging is on, plug the phone in with a cable.\n\nThen choose Retry."),
    };

    private static void Problem(string title, string text, Action? retry)
    {
        var retryButton = TaskDialogButton.Retry;
        var page = new TaskDialogPage
        {
            Caption = "PhoneMirror",
            Heading = title,
            Text = text,
            Icon = TaskDialogIcon.Warning,
            AllowCancel = true,
        };
        if (retry is not null) page.Buttons.Add(retryButton);
        page.Buttons.Add(TaskDialogButton.Close);
        if (TaskDialog.ShowDialog(page) == retryButton) retry!();
    }

    private static void ScrcpyMissing() => Problem("scrcpy is not installed",
        "PhoneMirror needs scrcpy to show your phone. Exit PhoneMirror, then run its installer again to download it.", null);

    private void ShowWizard()
    {
        if (_adb is null || _finder is null) { ScrcpyMissing(); return; }
        if (_wizard is { IsDisposed: false }) { _wizard.Activate(); return; }
        _wizard = new SetupWizard(_adb, _finder) { Icon = _icon.Icon };
        _wizard.PhoneAdded += (phone, name) =>
        {
            _settings.Remember(phone.Id, name);
            _store.Save(_settings);
        };
        _wizard.ConnectRequested += id => Connect(id);
        _wizard.Show();
        _wizard.Activate();
    }

    private static void ShowGuide()
    {
        try { Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "UserGuide.html")) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception e) { Problem("Could not open the user guide", e.Message, null); }
    }

    private void ShowSettings()
    {
        if (_settingsForm is { IsDisposed: false }) { _settingsForm.Activate(); return; }
        _settingsForm = new SettingsForm(_settings, () => _store.Save(_settings)) { Icon = _icon.Icon };
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    protected override void ExitThreadCore()
    {
        _refresh.Stop();
        _wizard?.Close();
        foreach (var form in _fileForms.Values.ToList()) form.Close();
        foreach (var session in _sessions.Values.ToList()) session.Close();
        _icon.Visible = false;
        _icon.Dispose();
        base.ExitThreadCore();
    }

    private static string Escape(string text) => text.Replace("&", "&&");
}
