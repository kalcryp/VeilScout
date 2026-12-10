using VeilScout.EstimatedMarketValue;
using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class NewKillTrophyItemHandler(TrackingController trackingController) : EventPacketHandler<NewKillTrophyItemEvent>((int) EventCodes.NewKillTrophyItem)
{
    protected override async Task OnActionAsync(NewKillTrophyItemEvent value)
    {


        if (trackingController.IsTrackingAllowedByMainCharacter())
        {
            trackingController.VaultController.AddDiscoveredItem(value.Item);
        }

        EstimatedMarketValueController.Add(value.Item.ItemIndex, value.Item.EstimatedMarketValueInternal, value.Item.Quality);
        trackingController.LootController.AddDiscoveredItem(value.Item);
        trackingController.DungeonController.AddDiscoveredItem(value.Item);
        await Task.CompletedTask;
    }
}