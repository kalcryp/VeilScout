using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class AssetVfxPreset
{
    [JsonPropertyName("@name")]
    public string Name { get; set; }
}