using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class HarvestFinishedEventHandler(TrackingController trackingController) : EventPacketHandler<HarvestFinishedEvent>((int) EventCodes.HarvestFinished)
{
    protected override Task OnActionAsync(HarvestFinishedEvent value)
    {
        return trackingController.GatheringController.AddOrUpdateAsync(value.HarvestFinishedObject);
    }
}