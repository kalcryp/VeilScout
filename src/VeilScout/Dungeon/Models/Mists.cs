using System.Text.Json.Serialization;

namespace VeilScout.Dungeon.Models;

public class Mists
{
    [JsonPropertyName("mistsmaps")]
    public MistsMaps MistsMaps { get; set; }
}