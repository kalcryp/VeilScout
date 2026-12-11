using Serilog;
using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class OtherGrabbedLootEventHandler(TrackingController trackingController) : EventPacketHandler<GrabbedLootEvent>((int) EventCodes.OtherGrabbedLoot)
{
    private int _receivedCount;

    protected override async Task OnActionAsync(GrabbedLootEvent value)
    {
        // Log de llegada del evento (throttled): sin esto no se puede distinguir
        // "no llegaron paquetes de loot" de "el loot se descartó más abajo".
        var count = Interlocked.Increment(ref _receivedCount);
        if (count <= 3 || count % 50 == 0)
        {
            Log.Information("[loot] OtherGrabbedLoot recibidos={Count} (from={LootedFrom} by={Looter} item={ItemIndex} qty={Quantity} silver={IsSilver})",
                count, value?.Loot?.LootedFromName, value?.Loot?.LootedByName, value?.Loot?.ItemIndex, value?.Loot?.Quantity, value?.Loot?.IsSilver);
        }

        await trackingController.LootController.AddLootedItemAsync(value.Loot);
        await trackingController.LootController.AddLootAsync(value.Loot);
    }
}
