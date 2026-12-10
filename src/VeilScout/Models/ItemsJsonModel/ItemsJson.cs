using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class ItemsJson
{
    [JsonPropertyName("items")]
    public Items Items { get; set; }
}