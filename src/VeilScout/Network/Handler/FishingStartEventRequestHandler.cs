using VeilScout.Network.Manager;
using VeilScout.Network.Operations;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class FishingStartEventRequestHandler : RequestPacketHandler<FishingStartRequest>
{
    private readonly TrackingController _trackingController;

    public FishingStartEventRequestHandler(TrackingController trackingController) : base((int) OperationCodes.FishingStart)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(FishingStartRequest value)
    {
        _trackingController.GatheringController.FishingIsStarted(value.EventId, value.ItemIndex);
        await Task.CompletedTask;
    }
}