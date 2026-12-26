using System.Drawing.Drawing2D;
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
    private readonly string? _scrcpy;
    private readonly PhoneFinder? _finder;
    private IReadOnlyList<Phone> _phones = [];
    private SettingsForm? _settingsForm;
    private bool _scanning;

    public TrayContext(SettingsStore store)
    {
        _store = store;
        _settings = store.Load();
        _ = _menu.Handle;   // installs the Windows Forms synchronization context
        _ui = SynchronizationContext.Current!;
        _scrcpy = Scrcpy.Find(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        if (_scrcpy is not null) _finder = new PhoneFinder(new AdbClient(Scrcpy.AdbBeside(_scrcpy)));

        _menu.Opening += (_, e) => { BuildMenu(); e.Cancel = false; };
        _icon = new NotifyIcon { Icon = DrawIcon(), Text = "PhoneMirror", ContextMenuStrip = _menu, Visible = true };
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) Connect(DefaultPhoneId()); };
        _refresh.Tick += async (_, _) => await RefreshPhonesAsync();
        _refresh.Start();
        _ = RefreshPhonesAsync();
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
        if (ids.Count == 0) _menu.Items.Add("Find my phone", null, (_, _) => Connect(null));

        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Settings...", null, (_, _) => ShowSettings());
        _menu.Items.Add("Exit", null, (_, _) => ExitThread());
    }

    private string Describe(string id)
    {
        if (_sessions.ContainsKey(id)) return "open";
        if (_busy.Contains(id)) return "connecting";
        return _phones.FirstOrDefault(p => p.Id == id)?.State switch
        {
            PhoneState.Ready or PhoneState.Announced => "ready",
            PhoneState.NotApproved => "needs approval on the phone",
            _ => "not found",
        };
    }

    private string NameOf(string id) =>
        _settings.NameOf(id) ?? _phones.FirstOrDefault(p => p.Id == id)?.Model ?? "phone";

    private string? DefaultPhoneId()
    {
        if (_settings.LastPhoneId is { } last) return last;
        return _phones.Count == 1 ? _phones[0].Id : null;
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
        if (_finder is null || _scrcpy is null)
        {
            Problem("scrcpy is not installed", "PhoneMirror needs scrcpy to show your phone. Install it, then start PhoneMirror again.\n\nwinget install --id Genymobile.scrcpy --exact", null);
            return;
        }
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
                Problem($"{name} disconnected", "The connection to the phone was lost. Check that it is on Wi-Fi and that Wireless debugging is on.", () => Connect(phone.Id));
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
            "Unlock the phone and accept the \"Allow debugging\" message, then choose Retry."),
        ConnectOutcome.CouldNotConnect => ("Found the phone, but could not connect",
            "This PC may need to be paired again. On the phone, open Developer options > Wireless debugging and check Paired devices."),
        _ => ("Could not find the phone",
            "1. Check that the phone is on the same Wi-Fi network as this PC.\n" +
            "2. On the phone, open Developer options and turn on Wireless debugging.\n" +
            "3. If it is already on, turn it off and on again.\n\nThen choose Retry."),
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
        foreach (var session in _sessions.Values.ToList()) session.Close();
        _icon.Visible = false;
        _icon.Dispose();
        base.ExitThreadCore();
    }

    private static string Escape(string text) => text.Replace("&", "&&");

    private static Icon DrawIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        using (var body = new GraphicsPath())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            body.AddArc(7, 1, 6, 6, 180, 90);
            body.AddArc(19, 1, 6, 6, 270, 90);
            body.AddArc(19, 25, 6, 6, 0, 90);
            body.AddArc(7, 25, 6, 6, 90, 90);
            body.CloseFigure();
            g.FillPath(Brushes.White, body);
            using var screen = new SolidBrush(Color.FromArgb(0, 120, 212));
            g.FillRectangle(screen, 9, 5, 14, 20);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }
}
