using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class NewLootEventHandler(TrackingController trackingController) : EventPacketHandler<NewLootEvent>((int) EventCodes.NewLoot)
{
    protected override async Task OnActionAsync(NewLootEvent value)
    {
        if (value?.ObjectId != null)
        {
            trackingController.LootController.SetIdentifiedBody((long) value.ObjectId, value.LootBody);
        }

        await Task.CompletedTask;
    }
}