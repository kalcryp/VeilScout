using VeilScout.EstimatedMarketValue;
using VeilScout.Models;
using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class NewEquipmentItemEventHandler(TrackingController trackingController) : EventPacketHandler<NewEquipmentItemEvent>((int) EventCodes.NewEquipmentItem)
{
    protected override async Task OnActionAsync(NewEquipmentItemEvent value)
    {
        if (trackingController.IsTrackingAllowedByMainCharacter())
        {
            trackingController.VaultController.AddDiscoveredItem(value.Item);
        }

        trackingController.EntityController.AddEquipmentItem(new EquipmentItemInternal
        {
            ItemIndex = value.Item.ItemIndex,
            SpellDictionary = value.Item.SpellDictionary
        });

        EstimatedMarketValueController.Add(value.Item.ItemIndex, value.Item.EstimatedMarketValueInternal, value.Item.Quality);

        trackingController.LootController.AddDiscoveredItem(value.Item);
        trackingController.DungeonController.AddDiscoveredItem(value.Item);
        trackingController.GatheringController.AddFishedItem(value.Item);

        await Task.CompletedTask;
    }
}