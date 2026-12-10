using VeilScout.Network.Manager;
using VeilScout.Network.Operations.Responses;
using System.Diagnostics;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class UseLootChestEventHandler
{
    private readonly TrackingController _trackingController;

    public UseLootChestEventHandler(TrackingController trackingController)
    {
        _trackingController = trackingController;
    }

    public async Task OnActionAsync(UseLootChestResponse value)
    {
        Debug.Print($"Loot: {value.Item.LooterName}");
        await Task.CompletedTask;
    }
}