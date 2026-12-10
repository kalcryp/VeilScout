using VeilScout.Network.Manager;
using VeilScout.Network.Operations.Responses;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class UseShrineRequestHandler : RequestPacketHandler<UseShrineRequest>
{
    private readonly TrackingController _trackingController;

    public UseShrineRequestHandler(TrackingController trackingController) : base((int) OperationCodes.UseShrine)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(UseShrineRequest value)
    {
        await Task.CompletedTask;
    }
}