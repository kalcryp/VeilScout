using System;
using System.Text.Json.Serialization;
using VeilScout.Common;

namespace VeilScout.EstimatedMarketValue;

public class EstQualityValueDto
{
    [JsonPropertyName("TS")]
    public long Ticks { get; set; }
    [JsonPropertyName("MV")]
    public long MarketValueInternal { get; set; }
    [JsonPropertyName("Q")]
    public ItemQuality Quality { get; set; }
}