using Microsoft.Win32;

namespace MN9ModLoader.Services;

public static class GameLocator
{
    public static string? FindGameRoot()
    {
        var candidates = new List<string>();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var steam = key?.GetValue("SteamPath") as string;
            if (!string.IsNullOrWhiteSpace(steam))
            {
                candidates.Add(Path.Combine(steam, "steamapps", "common", "Mighty No. 9"));
                var libraryFile = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(libraryFile))
                {
                    foreach (var line in File.ReadLines(libraryFile))
                    {
                        var trimmed = line.Trim();
                        if (trimmed.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = trimmed.Split('"', StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 2)
                                candidates.Add(Path.Combine(parts[1].Replace(@"\\", @"\"), "steamapps", "common", "Mighty No. 9"));
                        }
                    }
                }
            }
        }
        catch { /* Manual folder selection remains available. */ }

        return candidates.FirstOrDefault(IsGameRoot);
    }

    public static string? FindGameExecutable(string path)
    {
        var candidates = new[]
        {
            Path.Combine(path, "Binaries", "Win32", "MN9Game.exe"),
            Path.Combine(path, "Binaries", "Win64", "MN9Game.exe"),
            Path.Combine(path, "MN9Game.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static bool IsGameRoot(string path) => FindGameExecutable(path) != null;
}
