using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class AudioInfo
{
    [JsonPropertyName("@name")]
    public string Name { get; set; }
}