using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace VeilScout.Localization;

internal class Localization
{
    [JsonPropertyName("translations")]
    public List<Translation> Translations { get; set; }
}