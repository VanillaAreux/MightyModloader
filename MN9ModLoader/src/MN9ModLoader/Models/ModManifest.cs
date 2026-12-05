using System.Text.Json.Serialization;

namespace MN9ModLoader.Models;

public sealed class ModManifest
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("version")] public string Version { get; set; } = "1.0.0";
    [JsonPropertyName("author")] public string Author { get; set; } = "Unknown";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    // Paths are relative to the game root. Package files live below the "files/" directory.
    [JsonPropertyName("files")] public List<string> Files { get; set; } = [];
}
