using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace VeilScout.GameFileData.Models;

public class MobObjects
{
    [JsonPropertyName("Mob")]
    public List<MobJsonObject> Mob { get; set; }
}