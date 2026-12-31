using System.Diagnostics;
using System.Runtime.InteropServices;
using PhoneMirror.Core;

namespace PhoneMirror.App;

/// <summary>Lists files on one phone and copies the ticked ones to this PC.</summary>
internal sealed partial class FilesForm : Form
{
    private readonly PhoneFiles _files;
    private readonly string _destination;
    private readonly FileList _list = new();
    private readonly Label _where = new() { AutoSize = true, Anchor = AnchorStyles.Left, UseMnemonic = false, Margin = new Padding(8, 0, 0, 0) };
    private readonly Label _status = new() { Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ProgressBar _bar = new() { Dock = DockStyle.Fill, Maximum = 1000, Visible = false };
    private readonly Button _recent = new() { Text = "Newest files", AutoSize = true };
    private readonly Button _browse = new() { Text = "Browse phone", AutoSize = true };
    private readonly Button _up = new() { Text = "Up", AutoSize = true };
    private readonly Button _refresh = new() { Text = "Refresh", AutoSize = true };
    private readonly Button _all = new() { Text = "Tick all", AutoSize = true };
    private readonly Button _copy = new() { Text = "Copy to this PC", AutoSize = true };
    private readonly Button _close = new() { Text = "Close", AutoSize = true };
    private string? _folder;   // null while showing the newest files
    private int _load;
    private bool _loading;
    private CancellationTokenSource? _cancel;
    private Task<CopyResult>? _copying;

    public FilesForm(PhoneFiles files, string phoneName, string? destination = null)
    {
        _files = files;
        _destination = destination ?? Path.Combine(DownloadsFolder(), "PhoneMirror");

        SuspendLayout();
        Text = $"PhoneMirror - Files on {phoneName}";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = SystemFonts.MessageBoxFont!;
        ClientSize = new Size(720, 520);
        MinimumSize = new Size(560, 360);
        StartPosition = FormStartPosition.CenterScreen;

        _list.Columns.Add("Name", 390);
        _list.Columns.Add("Date", 160);
        _list.Columns.Add("Size", 100, HorizontalAlignment.Right);

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        top.Controls.AddRange([_recent, _browse, _up, _refresh, _where]);
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4 };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(_all, 0, 0);
        bottom.Controls.Add(_bar, 1, 0);
        bottom.Controls.Add(_copy, 2, 0);
        bottom.Controls.Add(_close, 3, 0);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(top);
        layout.Controls.Add(_list);
        layout.Controls.Add(_status);
        layout.Controls.Add(bottom);
        Controls.Add(layout);
        ResumeLayout(true);

        _recent.Click += (_, _) => _ = LoadAsync(null);
        _browse.Click += (_, _) => _ = LoadAsync(PhoneFiles.Root);
        _up.Click += (_, _) => _ = LoadAsync(_folder![.._folder!.LastIndexOf('/')]);
        _refresh.Click += (_, _) => _ = LoadAsync(_folder);
        _all.Click += (_, _) => TickAll();
        _copy.Click += (_, _) => _ = CopyAsync();
        _close.Click += (_, _) => { if (_cancel is null) Close(); else _cancel.Cancel(); };
        _list.OpenItem += item => { if (item.Tag is PhoneFile { IsFolder: true } folder) _ = LoadAsync(folder.Path); };
        _list.ItemChecked += (_, _) => { if (!_loading) ShowSelection(); };
        Shown += (_, _) => _ = LoadAsync(null);
        FormClosing += (_, _) => StopCopying();
    }

    private async Task LoadAsync(string? folder)
    {
        var load = ++_load;   // a newer request replaces this one
        _folder = folder;
        _where.Text = folder is null ? "Newest photos, screenshots and downloads"
            : folder == PhoneFiles.Root ? "Phone storage" : "Phone storage" + folder[PhoneFiles.Root.Length..].Replace("/", " > ");
        _list.Items.Clear();
        UpdateButtons();
        _status.Text = "Reading the phone...";
        IReadOnlyList<PhoneFile> items;
        try { items = folder is null ? await _files.ListRecentAsync() : await _files.ListFolderAsync(folder); }
        catch (Exception e)
        {
            if (load == _load && !IsDisposed) _status.Text = e.Message;
            return;
        }
        if (load != _load || IsDisposed) return;

        _loading = true;
        _list.BeginUpdate();
        _list.Items.AddRange([.. items.Select(f => new ListViewItem(
            [f.IsFolder ? $"[{f.Name}]" : f.Name, f.ModifiedUtc.ToLocalTime().ToString("g"), f.IsFolder ? "" : PhoneFiles.FormatSize(f.Size)]) { Tag = f })]);
        _list.EndUpdate();
        _loading = false;
        ShowSelection();
    }

    private void TickAll()
    {
        var tick = _list.CheckedItems.Count < _list.Items.Count;
        _loading = true;
        _list.BeginUpdate();
        foreach (ListViewItem item in _list.Items) item.Checked = tick;
        _list.EndUpdate();
        _loading = false;
        ShowSelection();
    }

    private void ShowSelection()
    {
        var ticked = Ticked();
        var size = PhoneFiles.FormatSize(ticked.Where(f => !f.IsFolder).Sum(f => f.Size));
        var folders = ticked.Count(f => f.IsFolder);
        var files = ticked.Count - folders;
        _status.Text = _list.Items.Count == 0 ? (_folder is null ? "No photos, screenshots or downloads found. Try Browse phone." : "This folder is empty.")
            : ticked.Count == 0 ? (_folder is null ? "Tick the files you want." : "Tick the files or folders you want. Double-click a folder to open it.")
            : folders == 0 ? $"{Count(files, "file")} ticked, {size}"
            : files == 0 ? $"{Count(folders, "folder")} ticked"
            : $"{Count(folders, "folder")} and {Count(files, "file")} ({size}) ticked";
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var idle = _cancel is null;
        _recent.Enabled = _browse.Enabled = _refresh.Enabled = _list.Enabled = idle;
        _up.Enabled = idle && _folder is not null && _folder != PhoneFiles.Root;
        _all.Enabled = idle && _list.Items.Count > 0;
        _all.Text = _list.Items.Count > 0 && _list.CheckedItems.Count == _list.Items.Count ? "Untick all" : "Tick all";
        _copy.Enabled = idle && _list.CheckedItems.Count > 0;
        _close.Text = idle ? "Close" : "Cancel";
        _bar.Visible = !idle;
    }

    private async Task CopyAsync()
    {
        using var cancel = new CancellationTokenSource();
        _cancel = cancel;
        _bar.Value = 0;
        UpdateButtons();
        _status.Text = "Preparing...";
        var message = "";
        var openFolder = false;
        try
        {
            var progress = new Progress<CopyProgress>(p =>
            {
                if (_cancel != cancel || cancel.IsCancellationRequested) return;
                _bar.Value = p.BytesTotal == 0 ? 0 : (int)(p.BytesDone * 1000 / p.BytesTotal);
                _status.Text = $"Copying {p.FilesDone + 1} of {p.FilesTotal}: {p.Name}\n{PhoneFiles.FormatSize(p.BytesDone)} of {PhoneFiles.FormatSize(p.BytesTotal)}";
            });
            var ticked = Ticked();
            _copying = Task.Run(() => _files.CopyAsync(ticked, _destination, progress, cancel.Token));
            var result = await _copying;
            openFolder = result.Copied > 0;
            message = $"Copied {Count(result.Copied, "file")} to {_destination}.";
            if (result.PhoneLost) message = $"The phone disconnected. {message}";
            else if (result.Failures.Count > 0)
                message += $"\n{Count(result.Failures.Count, "file")} could not be copied. {result.Failures[0].Name}: {result.Failures[0].Reason}";
        }
        catch (OperationCanceledException) { message = "Cancelled. Files that had already finished were kept."; }
        catch (Exception e) { message = e.Message; }
        finally { _cancel = null; _copying = null; }
        if (IsDisposed) return;
        UpdateButtons();
        _status.Text = message;
        if (openFolder) OpenDestination();
    }

    /// <summary>Stops a running copy and waits briefly, so no half-copied file is left behind.</summary>
    private void StopCopying()
    {
        if (_cancel is null) return;
        _cancel.Cancel();
        try { _copying?.Wait(TimeSpan.FromSeconds(5)); } catch (AggregateException) { }
    }

    private void OpenDestination()
    {
        try { Process.Start(new ProcessStartInfo(_destination) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { }   // the message already says where the files are
    }

    private List<PhoneFile> Ticked() => [.. _list.CheckedItems.Cast<ListViewItem>().Select(i => (PhoneFile)i.Tag!)];

    private static string Count(int number, string noun) => number == 1 ? $"1 {noun}" : $"{number:N0} {noun}s";

    private static string DownloadsFolder()
    {
        try { return SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, 0); }
        catch (Exception e) when (e is COMException or IOException)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    private static extern string SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, nint token);

    /// <summary>A ticked list where double-click opens an item instead of changing its tick.</summary>
    private sealed class FileList : ListView
    {
        private const int DoubleClickMessage = 0x0203;

        public event Action<ListViewItem>? OpenItem;

        public FileList()
        {
            Dock = DockStyle.Fill;
            View = View.Details;
            CheckBoxes = true;
            FullRowSelect = true;
            ShowItemToolTips = true;
            HideSelection = false;
            AccessibleName = "Files on the phone";
            DoubleBuffered = true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == DoubleClickMessage)
            {
                var hit = HitTest(PointToClient(MousePosition));
                if (hit.Item is not null && hit.Location != ListViewHitTestLocations.StateImage) { OpenItem?.Invoke(hit.Item); return; }
            }
            base.WndProc(ref m);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && FocusedItem is not null) { OpenItem?.Invoke(FocusedItem); e.Handled = true; }
            base.OnKeyDown(e);
        }
    }
}
