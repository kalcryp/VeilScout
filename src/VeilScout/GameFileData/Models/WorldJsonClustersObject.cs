using System.Text.Json.Serialization;

namespace VeilScout.GameFileData.Models;

public class WorldJsonClustersObject
{
    [JsonPropertyName("clusters")]
    public WorldJsonClusterObject Clusters { get; set; }
}