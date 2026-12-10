using System.Text.Json.Serialization;

namespace VeilScout.Dungeon.Models;

public class MistsJsonRootObject
{
    [JsonPropertyName("mists")]
    public Mists Mists { get; set; }
}