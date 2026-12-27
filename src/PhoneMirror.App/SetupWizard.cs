using PhoneMirror.Core;
using QRCoder;

namespace PhoneMirror.App;

/// <summary>Walks someone through preparing and pairing a phone, once per phone.</summary>
internal sealed class SetupWizard : Form
{
    private const int ScanPage = 2;
    private const int CablePage = 3;
    private const int DonePage = 4;

    private static readonly TimeSpan CableHintAfter = TimeSpan.FromSeconds(30);

    private static readonly (string Heading, string Body)[] Pages =
    [
        ("Get your phone ready",
            "You only need to do this once for each phone.\n\n" +
            "1.  Connect the phone to the same Wi-Fi network as this PC.\n\n" +
            "2.  On the phone, open Settings > About phone > Software information.\n" +
            "     On some phones, skip Software information.\n\n" +
            "3.  Tap Build number 7 times, until the phone says developer mode is on.\n\n" +
            "If developer mode is already on, choose Next."),
        ("Turn on Wireless debugging",
            "1.  Samsung phones only: open Settings > Security and privacy > Auto Blocker and turn it off. " +
            "It can block this connection. While it is off, only install apps from places you trust.\n\n" +
            "2.  Open Settings > Developer options, near the bottom of Settings.\n\n" +
            "3.  Turn on Wireless debugging. If the phone asks about this network, choose Allow. " +
            "Only do this on Wi-Fi you trust, such as at home.\n\n" +
            "4.  Tap the words Wireless debugging to open its page."),
        ("Scan this code with your phone",
            "On the Wireless debugging page, tap Pair device with QR code and point the phone at this code. " +
            "The normal camera app will not work."),
        ("Connect with a USB cable",
            "1.  Samsung phones only: open Settings > Security and privacy > Auto Blocker and turn it off. " +
            "It can block this connection. While it is off, only install apps from places you trust.\n\n" +
            "2.  Open Settings > Developer options and turn on USB debugging.\n\n" +
            "3.  Unlock the phone and plug it into this PC. Some cables only charge, so use one that can also transfer files.\n\n" +
            "4.  When the phone asks to allow USB debugging, tick Always allow from this computer and tap Allow."),
        ("Your phone is ready", ""),
    ];

    private readonly PhoneFinder _finder;
    private readonly Pairer _pairer;
    private readonly Label _heading = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
    private readonly Label _body = new() { AutoSize = true };
    private readonly PictureBox _qr = new() { SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.None, AccessibleName = "Pairing QR code" };
    private readonly Label _status = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
    private readonly LinkLabel _useCable = new() { Text = "Use a USB cable instead", AutoSize = true, Margin = new Padding(0, 14, 0, 0) };
    private readonly Button _back = new() { Text = "Back", AutoSize = true };
    private readonly Button _next = new() { Text = "Next", AutoSize = true };
    private readonly Button _close = new() { Text = "Cancel", AutoSize = true };
    private CancellationTokenSource? _pairing;
    private Phone? _phone;
    private int _page;

    public event Action<Phone, string>? PhoneAdded;
    public event Action<string>? ConnectRequested;

    public SetupWizard(IAdb adb, PhoneFinder finder)
    {
        _finder = finder;
        _pairer = new Pairer(adb);

        SuspendLayout();
        Text = "PhoneMirror - Add a phone";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = SystemFonts.MessageBoxFont!;
        ClientSize = new Size(500, 500);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        _heading.Font = new Font(Font.FontFamily, Font.Size * 1.5f);
        _qr.Size = new Size(280, 280);

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(20, 16, 20, 0) };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (Control control in new Control[] { _heading, _body, _qr, _status, _useCable })
        {
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.Controls.Add(control);
        }
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.Controls.Add(new Panel { Height = 0, Margin = Padding.Empty });

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(14, 8, 14, 12),
        };
        buttons.Controls.AddRange([_close, _next, _back]);
        Controls.Add(content);
        Controls.Add(buttons);
        AcceptButton = _next;
        CancelButton = _close;
        ResumeLayout(true);

        _back.Click += (_, _) => ShowPage(_page == CablePage ? 1 : _page - 1);
        _useCable.LinkClicked += (_, _) => ShowPage(CablePage);
        _next.Click += (_, _) => Next();
        _close.Click += (_, _) => Close();
        FormClosed += (_, _) => StopPairing();
        ShowPage(0);
    }

    private void Next()
    {
        if (_page < DonePage) { ShowPage(_page + 1); return; }
        var id = _phone!.Id;
        Close();
        ConnectRequested?.Invoke(id);
    }

    private void ShowPage(int page)
    {
        StopPairing();
        _page = page;
        (_heading.Text, _body.Text) = Pages[page];
        _qr.Visible = page == ScanPage;
        _status.Text = "";
        _back.Visible = page is > 0 and < DonePage;
        _next.Visible = page is not (ScanPage or CablePage);
        _useCable.Visible = page is 1 or ScanPage;
        _next.Text = page == DonePage ? "Show my phone" : "Next";
        _close.Text = page == DonePage ? "Close" : "Cancel";
        if (page == ScanPage) _ = PairAsync();
        else if (page == CablePage) _ = WaitForCableAsync();
        else ActiveControl = _next;
    }

    private void StopPairing()
    {
        _pairing?.Cancel();
        _pairing = null;
    }

    private async Task PairAsync()
    {
        using var source = new CancellationTokenSource();
        _pairing = source;
        var cancel = source.Token;
        try
        {
            var note = "";
            while (true)
            {
                var offer = PairingOffer.Create();   // a fresh code for every attempt
                ShowQr(offer.QrText);
                _status.Text = note + "Waiting for the phone...";
                var result = await _pairer.PairAsync(offer, cancel);
                cancel.ThrowIfCancellationRequested();
                if (result.Paired) { await FinishAsync(result.PhoneId, cancel); return; }
                note = "That did not work. Here is a new code: tap Pair device with QR code again.\n";
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            if (!cancel.IsCancellationRequested) _status.Text = $"Something went wrong: {e.Message}\nChoose Back, then Next to try again.";
        }
        finally { if (_pairing == source) _pairing = null; }
    }

    private async Task FinishAsync(string? id, CancellationToken cancel)
    {
        _qr.Visible = false;
        _body.Text = "The phone has accepted this PC.";
        _status.Text = "Connecting...";
        while (true)
        {
            var result = await _finder.ConnectAsync(id, TimeSpan.FromSeconds(15), cancel);
            cancel.ThrowIfCancellationRequested();
            if (result.Outcome == ConnectOutcome.Ready)
            {
                var name = await AddAsync(result.Phone!, cancel);
                _body.Text = $"{name} is paired with this PC. You will not need to scan a code again unless the pairing is removed.\n\n" +
                    "To connect later, double-click the PhoneMirror icon near the clock.\n\n" +
                    "To remove this PC's access, open Developer options > Wireless debugging on the phone, " +
                    "tap this PC under Paired devices, and choose Forget.";
                return;
            }
            _status.Text = "Pairing worked, but the phone has not connected yet.\n" +
                "On the phone, turn Wireless debugging off and on again. Still looking...";
        }
    }

    private async Task<string> AddAsync(Phone phone, CancellationToken cancel)
    {
        var name = await _finder.GetNameAsync(phone) ?? phone.Model ?? "Phone";
        cancel.ThrowIfCancellationRequested();
        _phone = phone;
        PhoneAdded?.Invoke(phone, name);
        ShowPage(DonePage);
        return name;
    }

    private async Task WaitForCableAsync()
    {
        using var source = new CancellationTokenSource();
        _pairing = source;
        var cancel = source.Token;
        var started = DateTime.UtcNow;
        try
        {
            while (true)
            {
                var phone = (await _finder.ScanUsbAsync()).FirstOrDefault();
                cancel.ThrowIfCancellationRequested();
                if (phone is { State: PhoneState.Ready })
                {
                    var name = await AddAsync(phone, cancel);
                    _body.Text = $"{name} is connected by cable.\n\n" +
                        "To connect later, plug the phone in and double-click the PhoneMirror icon near the clock.\n\n" +
                        "To use Wi-Fi later, right-click the icon, choose Add a phone, and scan the code.\n\n" +
                        "To remove this PC's access, open Developer options on the phone and choose Revoke USB debugging authorizations.";
                    return;
                }
                _status.Text = phone is not null
                    ? "Found the phone. Unlock it and tap Allow."
                    : DateTime.UtcNow - started < CableHintAfter
                        ? "Looking for the phone..."
                        : "Still looking. Try another cable or USB port. If that does not help, see \"USB cable\" in the user guide.";
                await Task.Delay(1000, cancel);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            if (!cancel.IsCancellationRequested) _status.Text = $"Something went wrong: {e.Message}\nChoose Back, then try again.";
        }
        finally { if (_pairing == source) _pairing = null; }
    }

    private void ShowQr(string text)
    {
        using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.M);
        using var png = new MemoryStream(new PngByteQRCode(data).GetGraphic(12));
        using var image = Image.FromStream(png);
        var old = _qr.Image;
        _qr.Image = new Bitmap(image);   // a copy, because Image.FromStream needs its stream kept open
        old?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _qr.Image?.Dispose(); _heading.Font.Dispose(); }
        base.Dispose(disposing);
    }
}
