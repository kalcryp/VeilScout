using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class CharacterEquipmentChangedEventHandler(TrackingController trackingController) : EventPacketHandler<CharacterEquipmentChangedEvent>((int) EventCodes.CharacterEquipmentChanged)
{
    protected override async Task OnActionAsync(CharacterEquipmentChangedEvent value)
    {
        if (value.ObjectId != null)
        {
            await trackingController.EntityController.SetCharacterEquipmentAsync((long) value.ObjectId, value.CharacterEquipment);
        }
    }
}