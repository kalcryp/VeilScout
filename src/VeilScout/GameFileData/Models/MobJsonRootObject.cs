using System.Text.Json.Serialization;

namespace VeilScout.GameFileData.Models;

public class MobJsonRootObject
{
    [JsonPropertyName("Mobs")]
    public MobObjects Mobs { get; set; }
}