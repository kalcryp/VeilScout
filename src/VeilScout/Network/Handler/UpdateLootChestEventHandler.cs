using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class UpdateLootChestEventHandler(TrackingController trackingController) : EventPacketHandler<UpdateLootChestEvent>((int) EventCodes.UpdateLootChest)
{
    protected override async Task OnActionAsync(UpdateLootChestEvent value)
    {
        trackingController.DungeonController?.SetDungeonChestOpen(value.ObjectId, value.PlayerGuid);
        trackingController?.TreasureController?.UpdateTreasure(value.ObjectId, value.PlayerGuid);
        await Task.CompletedTask;
    }
}