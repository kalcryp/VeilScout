using VeilScout.Network.Manager;
using VeilScout.Network.Operations.Responses;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class AuctionGetOffersResponseHandler(TrackingController trackingController) : ResponsePacketHandler<AuctionGetOffersResponse>((int) OperationCodes.AuctionGetOffers)
{
    protected override async Task OnActionAsync(AuctionGetOffersResponse value)
    {
        trackingController.MarketController.AddOffers(value.AuctionEntries);
        trackingController.MarketController.UpdateSellOrderMarketData(value.AuctionEntries);
        await Task.CompletedTask;
    }
}