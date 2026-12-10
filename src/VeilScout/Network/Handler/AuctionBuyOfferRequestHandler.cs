using VeilScout.Network.Manager;
using VeilScout.Network.Operations.Responses;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class AuctionBuyOfferRequestHandler : RequestPacketHandler<AuctionBuyOfferRequest>
{
    private readonly TrackingController _trackingController;

    public AuctionBuyOfferRequestHandler(TrackingController trackingController) : base((int) OperationCodes.AuctionBuyOffer)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(AuctionBuyOfferRequest value)
    {
        await _trackingController.MarketController.AddBuyAsync(value.Purchase);
    }
}