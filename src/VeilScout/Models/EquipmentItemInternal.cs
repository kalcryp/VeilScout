using System;
using System.Collections.Generic;

namespace VeilScout.Models;

public class EquipmentItemInternal
{
    public EquipmentItemInternal()
    {
        TimeStamp = DateTime.UtcNow;
    }

    public DateTime TimeStamp { get; }
    public int ItemIndex { get; set; }
    public Dictionary<int, int> SpellDictionary { get; set; }
}