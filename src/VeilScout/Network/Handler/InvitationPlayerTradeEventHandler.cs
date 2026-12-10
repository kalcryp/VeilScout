using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public sealed class InvitationPlayerTradeEventHandler(TrackingController trackingController) : EventPacketHandler<InvitationPlayerTradeEvent>((int) EventCodes.InvitationPlayerTrade)
{
    protected override async Task OnActionAsync(InvitationPlayerTradeEvent value)
    {
        trackingController.TradeController.RegisterPlayerTradeSession(value.TradeId, value.PartnerName);
        await Task.CompletedTask;
    }
}