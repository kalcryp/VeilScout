using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public sealed class PlayerTradeUpdateEventHandler(TrackingController trackingController) : EventPacketHandler<PlayerTradeUpdateEvent>((int) EventCodes.PlayerTradeUpdate)
{
    protected override async Task OnActionAsync(PlayerTradeUpdateEvent value)
    {
        trackingController.TradeController.UpdatePlayerTrade(value.Update);
        await Task.CompletedTask;
    }
}