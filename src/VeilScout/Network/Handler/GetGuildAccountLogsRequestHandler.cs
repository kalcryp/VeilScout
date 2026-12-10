using VeilScout.Network.Manager;
using VeilScout.Network.Operations;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class GetGuildAccountLogsRequestHandler : RequestPacketHandler<GetGuildAccountLogsRequest>
{
    private readonly TrackingController _trackingController;

    public GetGuildAccountLogsRequestHandler(TrackingController trackingController) : base((int) OperationCodes.GetGuildAccountLogs)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(GetGuildAccountLogsRequest value)
    {
        _trackingController.GuildController.SetTabId(value.TabId);
        await Task.CompletedTask;
    }
}