using VeilScout.Network.Manager;
using VeilScout.Network.Operations;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class LogoutStartRequestHandler(TrackingController trackingController) : RequestPacketHandler<LogoutStartRequest>((int) OperationCodes.LogoutStart)
{
    protected override Task OnActionAsync(LogoutStartRequest value)
    {
        trackingController.BeginLogoutDetection();
        return Task.CompletedTask;
    }
}