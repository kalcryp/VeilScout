using VeilScout.Network.Manager;
using VeilScout.Network.Operations;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class LogoutCancelRequestHandler(TrackingController trackingController) : RequestPacketHandler<LogoutCancelRequest>((int) OperationCodes.LogoutCancel)
{
    protected override Task OnActionAsync(LogoutCancelRequest value)
    {
        trackingController.CancelLogoutDetection();
        return Task.CompletedTask;
    }
}