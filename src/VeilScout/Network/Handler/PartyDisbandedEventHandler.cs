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
        // Wire 232 can carry a single party member in current protocol.
        // The same shape is used for joins and departures, so use the current
        // party state to decide which one it is.
        if (value.LooksLikePlayerJoined)
        {
            var entityController = _trackingController?.EntityController;
            var localEntityGuid = entityController?.GetLocalEntity()?.Value?.UserGuid;

            if (entityController is not null && localEntityGuid == value.UserGuid)
            {
                Log.Debug("[party] PartyDisbanded-slot event is local player leaving: {Name}", value.Username);
                await entityController.ResetPartyMemberAsync();
                await entityController.AddLocalEntityToPartyAsync();
                return;
            }

            if (entityController is not null && entityController.IsEntityInParty(value.UserGuid))
            {
                Log.Debug("[party] PartyDisbanded-slot event is member leaving: {Name}", value.Username);
                await entityController.RemoveFromPartyAsync(value.UserGuid);
                return;
            }

            Log.Debug("[party] PartyDisbanded-slot event treated as member join: {Name}", value.Username);
            entityController?.AddEntity(new Entity
            {
                UserGuid = value.UserGuid,
                Name = value.Username,
                ObjectType = GameObjectType.Player,
                ObjectSubType = GameObjectSubType.Mob
            });
            await entityController?.AddToPartyAsync(value.UserGuid)!;
            return;
        }

        await _trackingController.EntityController.ResetPartyMemberAsync();
        await _trackingController.EntityController.AddLocalEntityToPartyAsync();
    }
}