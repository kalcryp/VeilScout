using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class SocketPreset
{
    [JsonPropertyName("@name")]
    public string Name { get; set; }
}