using System.Text.Json.Serialization;

namespace VeilScout.Models.ItemsJsonModel;

public class AcceptedFood
{
    [JsonPropertyName("@foodcategory")]
    public string FoodCategory { get; set; }
}