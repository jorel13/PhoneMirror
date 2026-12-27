using System.Diagnostics;
using PhoneMirror.Core;

namespace PhoneMirror.App;

/// <summary>One scrcpy window that this app opened.</summary>
internal sealed class MirrorSession : IDisposable
{
    private readonly Process _process;
    private readonly Queue<string> _lastLines = new();
    private bool _closing;

    /// <summary>Raised on a background thread: exit code, last output, and whether we asked it to close.</summary>
    public event Action<int, string, bool>? Ended;

    public MirrorSession(string scrcpyPath, IEnumerable<string> arguments)
    {
        _process = new Process
        {
            EnableRaisingEvents = true,
            StartInfo = new ProcessStartInfo(scrcpyPath, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        _process.OutputDataReceived += (_, e) => Keep(e.Data);
        _process.ErrorDataReceived += (_, e) => Keep(e.Data);
        _process.Exited += (_, _) =>
        {
            string output;
            lock (_lastLines) output = string.Join(Environment.NewLine, _lastLines);
            Ended?.Invoke(_process.ExitCode, output, _closing);
        };
    }

    public void Start()
    {
        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>Asks the window to close, so scrcpy can turn the phone's screen settings back.</summary>
    public void Close()
    {
        _closing = true;
        if (_process.HasExited) return;
        if (!_process.CloseMainWindow() || !_process.WaitForExit(3000)) _process.Kill();
    }

    public void Dispose() => _process.Dispose();

    private void Keep(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        lock (_lastLines)
        {
            _lastLines.Enqueue(line);
            if (_lastLines.Count > 8) _lastLines.Dequeue();
        }
    }
}
