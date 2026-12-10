using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using Serilog;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class PartyJoinRequestEventHandler(TrackingController trackingController) : EventPacketHandler<PartyJoinRequestEvent>((int) EventCodes.PartyJoinRequest)
{
    protected override async Task OnActionAsync(PartyJoinRequestEvent value)
    {
        if (value.PartyUsers.Count == 0)
        {
            return;
        }

        Log.Debug("[party] PartyJoinRequest roster received with {Count} users", value.PartyUsers.Count);
        await trackingController.EntityController.SetPartyAsync(value.PartyUsers);
    }
}
