using Serilog;
using VeilScout.Network.Manager;
using VeilScout.Network.Operations.Request;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class PartyLeaveRequestHandler(TrackingController trackingController) : RequestPacketHandler<PartyLeaveRequest>((int) OperationCodes.PartyLeave)
{
    protected override async Task OnActionAsync(PartyLeaveRequest value)
    {
        Log.Debug("[party] PartyLeave request sent, resetting local party view");
        await trackingController.EntityController.ResetPartyMemberAsync();
        await trackingController.EntityController.AddLocalEntityToPartyAsync();
    }
}
