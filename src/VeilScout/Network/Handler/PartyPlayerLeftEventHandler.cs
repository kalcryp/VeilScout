using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class PartyPlayerLeftEventHandler : EventPacketHandler<PartyPlayerLeftEvent>
{
    private readonly TrackingController _trackingController;

    public PartyPlayerLeftEventHandler(TrackingController trackingController) : base((int) EventCodes.PartyPlayerLeft)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(PartyPlayerLeftEvent value)
    {
        await _trackingController.EntityController.RemoveFromPartyAsync(value.UserGuid);
    }
}