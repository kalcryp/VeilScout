using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class UpgradeRequirements
{
    [JsonPropertyName("upgraderesource")]
    public UpgradeResource UpgradeResource { get; set; }
}