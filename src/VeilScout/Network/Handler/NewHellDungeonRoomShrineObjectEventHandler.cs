using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class NewHellDungeonRoomShrineObjectEventHandler(TrackingController trackingController) : EventPacketHandler<NewHellDungeonRoomShrineObjectEvent>((int) EventCodes.NewHellDungeonRoomShrineObject)
{
    protected override async Task OnActionAsync(NewHellDungeonRoomShrineObjectEvent value)
    {


        await trackingController.DungeonController?.SetDungeonEventInformationAsync(value.Id, value.ObjectName)!;
        await Task.CompletedTask;
    }
}