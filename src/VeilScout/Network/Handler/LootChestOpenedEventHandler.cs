using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class LootChestOpenedEventHandler : EventPacketHandler<LootChestOpenedEvent>
{
    private readonly TrackingController _trackingController;

    public LootChestOpenedEventHandler(TrackingController trackingController) : base((int) EventCodes.LootChestOpened)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(LootChestOpenedEvent value)
    {
        await Task.CompletedTask;
    }
}