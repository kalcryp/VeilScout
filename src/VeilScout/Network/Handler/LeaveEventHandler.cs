using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class LeaveEventHandler(TrackingController trackingController) : EventPacketHandler<LeaveEvent>((int) EventCodes.Leave)
{
    protected override Task OnActionAsync(LeaveEvent value)
    {
        if (value.ObjectId is { } objectId)
        {
            trackingController.CombatController.CombatEventTracker.RemoveKnownMob(objectId);
        }

        return Task.CompletedTask;
    }
}