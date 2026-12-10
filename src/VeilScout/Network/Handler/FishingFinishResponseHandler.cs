using VeilScout.Network.Manager;
using VeilScout.Network.Operations;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class FishingFinishResponseHandler : ResponsePacketHandler<FishingFinishResponse>
{
    public FishingFinishResponseHandler() : base((int) OperationCodes.FishingFinish)
    {
    }

    protected override Task OnActionAsync(FishingFinishResponse value)
    {
        return Task.CompletedTask;
    }
}