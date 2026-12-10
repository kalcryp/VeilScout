using VeilScout.GameFileData;
using VeilScout.GameFileData.Models;
using VeilScout.Network.Events;

namespace VeilScout.DamageMeter;

public sealed class MobDataResolver
{
    private static readonly MobJsonObject UnknownMobData = new()
    {
        UniqueName = "UNKNOWN_MOB"
    };

    public MobJsonObject Resolve(NewMobEvent newMobEvent)
    {
        if (newMobEvent == null)
        {
            return UnknownMobData;
        }

        var mobDataByIndex = MobsData.GetMobByIndexOrDefault(newMobEvent.MobIndex);
        return HasUniqueName(mobDataByIndex) ? mobDataByIndex : UnknownMobData;
    }

    private static bool HasUniqueName(MobJsonObject mobData)
    {
        return !string.IsNullOrWhiteSpace(mobData?.UniqueName);
    }
}