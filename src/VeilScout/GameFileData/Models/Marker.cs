using System.Text.Json.Serialization;

namespace VeilScout.GameFileData.Models;

public class Marker
{
    [JsonPropertyName("@type")]
    public string Type { get; set; }
}