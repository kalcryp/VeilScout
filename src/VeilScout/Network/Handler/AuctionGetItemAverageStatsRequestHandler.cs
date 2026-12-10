using VeilScout.Common;
using VeilScout.Common.UserSettings;
using VeilScout.Crafting;
using VeilScout.Network.Manager;
using VeilScout.Network.Operations.Responses;
using VeilScout.ViewModels;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public sealed class AuctionGetItemAverageStatsRequestHandler : RequestPacketHandler<AuctionGetItemAverageStatsRequest>
{
    public AuctionGetItemAverageStatsRequestHandler(TrackingController trackingController) : base((int) OperationCodes.AuctionGetItemAverageStats)
    {
        _ = trackingController;
    }

    protected override Task OnActionAsync(AuctionGetItemAverageStatsRequest value)
    {
        if (!SettingsController.CurrentSettings.Bm)
        {
            return Task.CompletedTask;
        }

        var item = ItemController.GetItemByIndex(value.ItemIndex);
        if (item == null)
        {
            return Task.CompletedTask;
        }

        var marketLocation = Cluster.ClusterController.CurrentCluster.SourceClusterIndex?.GetMarketLocationByLocationNameOrId()
                             ?? Cluster.ClusterController.CurrentCluster.Index?.GetMarketLocationByLocationNameOrId()
                             ?? MarketLocation.Unknown;

        var mainWindowViewModel = ServiceLocator.Resolve<MainWindowViewModel>();
        mainWindowViewModel?.CraftingBindings?.BlackMarket?.CacheAverageStatsRequest(new BlackMarketAverageStatsRequestContext
        {
            RequestId = value.RequestId,
            ItemUniqueName = item.UniqueName,
            ItemIndex = value.ItemIndex,
            QualityLevel = value.QualityLevel,
            TimeRange = value.TimeRange,
            MarketLocation = marketLocation
        });

        return Task.CompletedTask;
    }
}