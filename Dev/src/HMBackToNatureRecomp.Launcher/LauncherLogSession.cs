// @module: HMBackToNatureRecomp.Launcher.LauncherLogSession
// @purpose: Standard 15 runtime logger and ring buffer for the MeadowValley BackToEarth (SlateOne) 04 Recomp launcher.
// @depends-on: System, System.IO, System.Text, reEngine.Core.Bootstrap
// @exports: LauncherLogSession

using System.Text;
using reEngine.Core.Bootstrap;

namespace HMBackToNatureRecomp.Launcher;

internal sealed class LauncherLogSession : IDisposable
{
    private readonly StreamWriter? _writer;
    private readonly List<string> _recent = new(32);

    internal LauncherLogSession(string logDir, bool enabled)
    {
        if (!enabled) return;
        Directory.CreateDirectory(logDir);
        string path = Path.Combine(logDir, $"{LauncherCliAndContainment.AppId}-launcher-{DateTime.UtcNow:yyyyMMdd}.log");
        _writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)) { AutoFlush = true };
    }

    internal void Info(string category, string message) => Write("INFO", category, message);
    internal void Warn(string category, string message) => Write("WARN", category, message);
    internal void Error(string category, string message) => Write("ERROR", category, message);
    internal IReadOnlyList<string> RecentLines => _recent;

    private void Write(string level, string category, string message)
    {
        string line = ReEngineTelemetryFormatter.FormatLogLine(level, $"[{category}] {message}");
        _recent.Add(line);
        if (_recent.Count > 40) _recent.RemoveAt(0);
        _writer?.WriteLine(line);
    }

    public void Dispose() => _writer?.Dispose();
}
