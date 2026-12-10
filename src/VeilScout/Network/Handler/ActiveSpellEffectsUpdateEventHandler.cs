using VeilScout.Common;
using VeilScout.Models;
using VeilScout.Network.Events;
using VeilScout.Network.Manager;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class ActiveSpellEffectsUpdateEventHandler : EventPacketHandler<ActiveSpellEffectsUpdateEvent>
{
    private readonly TrackingController _trackingController;

    public ActiveSpellEffectsUpdateEventHandler(TrackingController trackingController) : base((int) EventCodes.ActiveSpellEffectsUpdate)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(ActiveSpellEffectsUpdateEvent value)
    {
        if (value.CauserId != null)
        {
            var spellEffect = new SpellEffect
            {
                CauserId = value.CauserId.ObjectToLong() ?? 0,
                SpellIndex = value.SpellIndex
            };

            _trackingController.EntityController.AddSpellEffect(spellEffect);
        }

        await Task.CompletedTask;
    }
}