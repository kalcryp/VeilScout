using VeilScout.Enumerations;
using VeilScout.Models.NetworkModel;
using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using Serilog;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class PartyDisbandedEventHandler : EventPacketHandler<PartyDisbandedEvent>
{
    private readonly TrackingController _trackingController;

    public PartyDisbandedEventHandler(TrackingController trackingController) : base((int) EventCodes.PartyDisbanded)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(PartyDisbandedEvent value)
    {
        // Wire 232 can carry a player-joined payload in current protocol.
        if (value.LooksLikePlayerJoined)
        {
            Log.Debug("[party] PartyDisbanded-slot event treated as player join: {Name}", value.Username);
            _trackingController?.EntityController?.AddEntity(new Entity
            {
                UserGuid = value.UserGuid,
                Name = value.Username,
                ObjectType = GameObjectType.Player,
                ObjectSubType = GameObjectSubType.Mob
            });
            await _trackingController?.EntityController?.AddToPartyAsync(value.UserGuid)!;
            return;
        }

        await _trackingController.EntityController.ResetPartyMemberAsync();
        await _trackingController.EntityController.AddLocalEntityToPartyAsync();
    }
}