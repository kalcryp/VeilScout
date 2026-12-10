using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class CraftSpell
{
    [JsonPropertyName("@uniquename")]
    public string UniqueName { get; set; }
}