using VeilScout.Network.Manager;
using VeilScout.Network.Operations;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class FishingCancelRequestHandler(TrackingController trackingController) : RequestPacketHandler<FishingCancelRequest>((int) OperationCodes.FishingCancel)
{
    protected override async Task OnActionAsync(FishingCancelRequest value)
    {
        await trackingController.GatheringController.FishingFinishedAsync();
    }
}