using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class MountSpellList
{
    [JsonPropertyName("mountspell")]
    public object MountSpell { get; set; }
}