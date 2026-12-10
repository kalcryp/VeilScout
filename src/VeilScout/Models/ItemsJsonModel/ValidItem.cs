using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class ValidItem
{
    [JsonPropertyName("@id")]
    public string Id { get; set; }
}