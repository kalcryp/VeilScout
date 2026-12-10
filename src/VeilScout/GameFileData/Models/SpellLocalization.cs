using System.Collections.Generic;

namespace VeilScout.GameFileData.Models;

public class SpellLocalization
{
    public string NameLocatag { get; init; }
    public Dictionary<string, string> LocalizedNames { get; init; }
    public Dictionary<string, string> LocalizedDescriptions { get; init; }
}