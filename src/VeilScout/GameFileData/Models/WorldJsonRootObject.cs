using System.Text.Json.Serialization;

namespace VeilScout.GameFileData.Models;

public class WorldJsonRootObject
{
    [JsonPropertyName("world")]
    public WorldJsonClustersObject World { get; set; }
}