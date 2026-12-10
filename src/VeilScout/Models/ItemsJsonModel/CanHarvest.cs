using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class CanHarvest
{
    [JsonPropertyName("@resourcetype")]
    public string ResourceType { get; set; }
}