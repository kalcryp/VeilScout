using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;
using VeilScout.Cluster;

namespace VeilScout.Network.Handler;

public class NewRandomDungeonExitEventHandler(TrackingController trackingController) : EventPacketHandler<NewRandomDungeonExitEvent>((int) EventCodes.NewRandomDungeonExit)
{
    protected override Task OnActionAsync(NewRandomDungeonExitEvent value)
    {
        trackingController.DungeonController.AddRandomDungeonExit(value.ToRandomDungeonExitInfo(ClusterController.CurrentCluster.Index));
        return Task.CompletedTask;
    }
}