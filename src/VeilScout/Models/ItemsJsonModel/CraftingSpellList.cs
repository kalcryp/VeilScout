using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class CraftingSpellList
{
    [JsonPropertyName("craftspell")]
    public object CraftSpell { get; set; }
}