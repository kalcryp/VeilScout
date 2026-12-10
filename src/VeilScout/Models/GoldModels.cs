using System;
using System.Text.Json.Serialization;

namespace VeilScout.Models;

public class GoldResponseModel
{
    [JsonPropertyName("price")]
    public int Price { get; set; }
        
    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; }
}