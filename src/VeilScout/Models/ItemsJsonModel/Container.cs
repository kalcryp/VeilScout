using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class Container
{
    [JsonPropertyName("@capacity")]
    public string Capacity { get; set; }

    [JsonPropertyName("@weightlimit")]
    public string WeightLimit { get; set; }
}