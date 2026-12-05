using System.Security.Cryptography;
using System.Text.Json;
using MN9ModLoader.Models;

namespace MN9ModLoader.Services;

public sealed class ModService
{
    private readonly string _modsRoot;
    private readonly string _backupRoot;
    private readonly string _statePath;
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private readonly List<InstalledMod> _mods = [];

    public IReadOnlyList<InstalledMod> Mods => _mods;
    public string GameRoot { get; }

    public ModService(string gameRoot)
    {
        GameRoot = Path.GetFullPath(gameRoot);
        _modsRoot = Path.Combine(GameRoot, "MN9ModLoader", "Mods");
        _backupRoot = Path.Combine(GameRoot, "MN9ModLoader", "Backups");
        _statePath = Path.Combine(GameRoot, "MN9ModLoader", "installed.json");
        Directory.CreateDirectory(_modsRoot);
        Directory.CreateDirectory(_backupRoot);
        LoadState();
    }

    private void LoadState()
    {
        _mods.Clear();
        if (!File.Exists(_statePath)) return;
        var loaded = JsonSerializer.Deserialize<List<InstalledMod>>(File.ReadAllText(_statePath), _json) ?? [];
        foreach (var mod in loaded)
        {
            if (Directory.Exists(mod.PackageDirectory) &&
                File.Exists(Path.Combine(mod.PackageDirectory, "mn9mod.json")))
                _mods.Add(mod);
        }
    }

    public InstalledMod ImportZip(string zipPath)
    {
        using var archive = System.IO.Compression.ZipFile.OpenRead(zipPath);
        var manifestEntry = archive.GetEntry("mn9mod.json")
            ?? throw new InvalidDataException("The ZIP must contain mn9mod.json at its root.");
        ModManifest manifest;
        using (var stream = manifestEntry.Open())
            manifest = JsonSerializer.Deserialize<ModManifest>(stream, _json)
                ?? throw new InvalidDataException("Could not read mn9mod.json.");

        ValidateManifest(manifest);
        if (archive.Entries.Count > 20000)
            throw new InvalidDataException("The ZIP contains too many entries (maximum 20,000).");
        long expandedBytes = 0;
        foreach (var entry in archive.Entries)
        {
            expandedBytes = checked(expandedBytes + entry.Length);
            if (expandedBytes > 2L * 1024 * 1024 * 1024)
                throw new InvalidDataException("The expanded mod package is larger than the 2 GB safety limit.");
        }
        if (_mods.Any(m => m.Manifest.Id.Equals(manifest.Id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"A mod with ID '{manifest.Id}' is already imported.");

        var packageDir = Path.Combine(_modsRoot, manifest.Id);
        if (Directory.Exists(packageDir)) Directory.Delete(packageDir, true);
        Directory.CreateDirectory(packageDir);

        try
        {
            foreach (var entry in archive.Entries)
            {
                if (entry.FullName.Equals("mn9mod.json", StringComparison.OrdinalIgnoreCase)) continue;
                var normalized = entry.FullName.Replace('\\', '/');
                if (normalized.StartsWith('/') || normalized.Split('/').Any(p => p == ".."))
                    throw new InvalidDataException("The ZIP contains an unsafe path.");
                var target = Path.GetFullPath(Path.Combine(packageDir, normalized.Replace('/', Path.DirectorySeparatorChar)));
                EnsureInside(packageDir, target);
                if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var input = entry.Open();
                using var output = File.Create(target);
                input.CopyTo(output);
            }
            foreach (var relative in manifest.Files)
            {
                var safe = NormalizeGamePath(relative);
                var source = Path.Combine(packageDir, "files", safe);
                if (!File.Exists(source))
                    throw new InvalidDataException($"Manifest file is missing: files/{safe}");
            }
        }
        catch
        {
            if (Directory.Exists(packageDir)) Directory.Delete(packageDir, true);
            throw;
        }

        var installed = new InstalledMod { Manifest = manifest, PackageDirectory = packageDir, Enabled = false };
        _mods.Add(installed);
        SaveState();
        return installed;
    }

    public void Enable(InstalledMod mod)
    {
        if (mod.Enabled) return;
        var conflicts = _mods.Where(m => m.Enabled && m != mod)
            .SelectMany(m => m.Manifest.Files.Select(NormalizeGamePath))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets = mod.Manifest.Files.Select(NormalizeGamePath).ToList();
        var conflict = targets.FirstOrDefault(conflicts.Contains);
        if (conflict != null)
            throw new InvalidOperationException($"Another enabled mod already owns '{conflict}'. Disable it first.");

        var modBackup = Path.Combine(_backupRoot, mod.Manifest.Id);
        // Backups describe the exact pre-install state of this activation, not an older activation.
        if (Directory.Exists(modBackup)) Directory.Delete(modBackup, true);
        Directory.CreateDirectory(modBackup);
        var created = new List<string>();
        try
        {
            foreach (var relative in targets)
            {
                var destination = SafeGamePath(relative);
                var source = Path.Combine(mod.PackageDirectory, "files", relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                var backup = Path.Combine(modBackup, relative);
                if (File.Exists(destination))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                    File.Copy(destination, backup, true);
                }
                else created.Add(relative);
                File.Copy(source, destination, true);
            }
            mod.Enabled = true;
            SaveState();
        }
        catch
        {
            mod.Enabled = false;
            foreach (var relative in targets)
            {
                var destination = SafeGamePath(relative);
                var backup = Path.Combine(modBackup, relative);
                if (File.Exists(backup)) File.Copy(backup, destination, true);
                else if (created.Contains(relative) && File.Exists(destination)) File.Delete(destination);
            }
            throw;
        }
    }

    public void Disable(InstalledMod mod)
    {
        if (!mod.Enabled) return;
        var modBackup = Path.Combine(_backupRoot, mod.Manifest.Id);
        var targets = mod.Manifest.Files.Select(NormalizeGamePath).ToList();
        // Preflight every target first so a conflict cannot leave a half-restored mod.
        foreach (var relative in targets)
        {
            var destination = SafeGamePath(relative);
            var installedSource = Path.Combine(mod.PackageDirectory, "files", relative);
            if (File.Exists(destination) && File.Exists(installedSource) &&
                HashFile(destination) != HashFile(installedSource))
                throw new IOException($"'{relative}' changed after installation. No files were restored; resolve the conflict manually.");
        }
        foreach (var relative in targets)
        {
            var destination = SafeGamePath(relative);
            var backup = Path.Combine(modBackup, relative);
            if (File.Exists(backup))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(backup, destination, true);
            }
            else if (File.Exists(destination))
            {
                File.Delete(destination);
            }
        }
        mod.Enabled = false;
        SaveState();
    }

    public void Remove(InstalledMod mod)
    {
        if (mod.Enabled) Disable(mod);
        _mods.Remove(mod);
        if (Directory.Exists(mod.PackageDirectory)) Directory.Delete(mod.PackageDirectory, true);
        var backup = Path.Combine(_backupRoot, mod.Manifest.Id);
        if (Directory.Exists(backup)) Directory.Delete(backup, true);
        SaveState();
    }

    public List<string> VerifyEnabledMods()
    {
        var issues = new List<string>();
        foreach (var mod in _mods.Where(m => m.Enabled))
        {
            foreach (var relative in mod.Manifest.Files.Select(NormalizeGamePath))
            {
                var destination = SafeGamePath(relative);
                var source = Path.Combine(mod.PackageDirectory, "files", relative);
                if (!File.Exists(source))
                    issues.Add($"{mod.Manifest.Name}: packaged file is missing ({relative}).");
                else if (!File.Exists(destination))
                    issues.Add($"{mod.Manifest.Name}: installed game file is missing ({relative}).");
                else if (HashFile(source) != HashFile(destination))
                    issues.Add($"{mod.Manifest.Name}: installed file differs from the mod package ({relative}).");
            }
        }
        return issues;
    }

    private void SaveState()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
        var temp = _statePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_mods, _json));
        File.Move(temp, _statePath, true);
    }
    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    private string SafeGamePath(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(GameRoot, relative));
        EnsureInside(GameRoot, full);
        return full;
    }
    private static string NormalizeGamePath(string path)
    {
        var value = path.Replace('\\', '/').Trim();
        if (string.IsNullOrWhiteSpace(value) || Path.IsPathRooted(value) ||
            value.Split('/').Any(p => p == ".." || p == ".") ||
            value.Contains(':') || value.StartsWith('/'))
            throw new InvalidDataException($"Unsafe game-relative path: {path}");
        return value.Replace('/', Path.DirectorySeparatorChar);
    }
    private static void EnsureInside(string root, string path)
    {
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("An archive path escaped its destination folder.");
    }
    private static void ValidateManifest(ModManifest m)
    {
        if (m == null || m.Files == null)
            throw new InvalidDataException("The mod manifest is missing required fields.");
        m.Version = string.IsNullOrWhiteSpace(m.Version) ? "1.0.0" : m.Version;
        m.Author = string.IsNullOrWhiteSpace(m.Author) ? "Unknown" : m.Author;
        m.Description ??= "";
        if (string.IsNullOrWhiteSpace(m.Id) || m.Id.Length > 64 ||
            m.Id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new InvalidDataException("Mod ID must contain only letters, numbers, '-' or '_'.");
        if (string.IsNullOrWhiteSpace(m.Name)) throw new InvalidDataException("Mod name is required.");
        if (m.Name.Length > 120 || m.Version.Length > 40 || m.Author.Length > 120 || m.Description.Length > 2000)
            throw new InvalidDataException("A mod manifest field is too long.");
        if (m.Files.Count == 0) throw new InvalidDataException("The manifest must list at least one file.");
        if (m.Files.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("The manifest contains an empty file path.");
        var normalized = m.Files.Select(NormalizeGamePath).ToList();
        if (normalized.Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Count)
            throw new InvalidDataException("The manifest lists the same target file more than once.");
    }
}
