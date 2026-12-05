namespace MN9ModLoader.Models;

public sealed class InstalledMod
{
    public ModManifest Manifest { get; set; } = new();
    public string PackageDirectory { get; set; } = "";
    public bool Enabled { get; set; }
    public string DisplayName => $"{Manifest.Name}  ({Manifest.Version})";
}
