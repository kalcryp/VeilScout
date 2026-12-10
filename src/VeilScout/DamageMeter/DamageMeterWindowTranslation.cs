using VeilScout.Localization;

namespace VeilScout.DamageMeter;

public sealed class DamageMeterWindowTranslation
{
    public string Title => $"{LocalizationController.Translation("DAMAGE_METER")}";
}