using System.Diagnostics;
using System.Text;

namespace MN9ModLoader.Services;

/// <summary>Writes launch and application diagnostics without injecting into or changing the game process.</summary>
public sealed class CrashGuardService
{
    private readonly string _logRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MightyModloader", "Logs");

    public CrashGuardService() => Directory.CreateDirectory(_logRoot);

    public void WriteActivity(string message)
    {
        try { File.AppendAllText(Path.Combine(_logRoot, "activity.log"), $"[{DateTime.Now:O}] {message}{Environment.NewLine}"); }
        catch { /* Diagnostics must never crash the manager. */ }
    }

    public void WriteApplicationError(Exception exception)
    {
        try
        {
            File.AppendAllText(Path.Combine(_logRoot, "application-errors.log"),
                $"[{DateTime.Now:O}]{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 70)}{Environment.NewLine}");
        }
        catch { }
    }

    public void Track(Process process, string gameRoot, bool safeMode)
    {
        var pid = process.Id;
        var logPath = Path.Combine(_logRoot, $"game-session-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        File.WriteAllText(logPath,
            $"Mighty No. 9 session{Environment.NewLine}Started: {DateTime.Now:O}{Environment.NewLine}PID: {pid}{Environment.NewLine}Executable: {process.StartInfo.FileName}{Environment.NewLine}Game folder: {gameRoot}{Environment.NewLine}Safe mode: {safeMode}{Environment.NewLine}{Environment.NewLine}");
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) =>
        {
            try
            {
                process.Refresh();
                var exit = process.ExitCode;
                File.AppendAllText(logPath, $"Exited: {DateTime.Now:O}{Environment.NewLine}Exit code: {exit}{Environment.NewLine}Interpretation: {(exit == 0 ? "The process exited normally." : "The process returned a non-zero exit code. This may indicate a crash; check the game logs as well.")}{Environment.NewLine}");
                WriteActivity($"Game process {pid} exited with code {exit}.");
                AppendRecentGameLogs(logPath);
            }
            catch (Exception ex) { WriteApplicationError(ex); }
        };
    }

    private static void AppendRecentGameLogs(string sessionLog)
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var candidates = new[]
        {
            Path.Combine(documents, "My Games", "Mighty No. 9"),
            Path.Combine(documents, "My Games", "MN9Game"),
            Path.Combine(documents, "My Games", "MightyNo9")
        };
        var recent = candidates.Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.log", SearchOption.AllDirectories))
            .Select(f => new FileInfo(f)).OrderByDescending(f => f.LastWriteTimeUtc).Take(3);
        using var writer = File.AppendText(sessionLog);
        writer.WriteLine();
        writer.WriteLine("Recent game log files (paths only):");
        foreach (var file in recent) writer.WriteLine($"{file.LastWriteTime:O}  {file.FullName}");
    }
}
