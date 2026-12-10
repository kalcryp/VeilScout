using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class UpdateMoneyEventHandler : EventPacketHandler<UpdateMoneyEvent>
{
    private readonly LiveStatsTracker _liveStatsTracker;

    public UpdateMoneyEventHandler(TrackingController trackingController) : base((int) EventCodes.UpdateMoney)
    {
        _liveStatsTracker = trackingController?.LiveStatsTracker;
    }

    protected override async Task OnActionAsync(UpdateMoneyEvent value)
    {
        await Task.CompletedTask;
    }
}