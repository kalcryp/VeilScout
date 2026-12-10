using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class LootList
{
    [JsonPropertyName("loot")]
    public object Loot { get; set; }
}