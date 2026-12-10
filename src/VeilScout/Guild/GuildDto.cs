using System.Collections.Generic;

namespace VeilScout.Guild;

public class GuildDto
{
    public List<SiphonedEnergyItemDto> SiphonedEnergies { get; set; } = new ();
}