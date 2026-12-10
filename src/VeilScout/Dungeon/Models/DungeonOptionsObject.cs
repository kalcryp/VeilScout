using VeilScout.Common.UserSettings;
using VeilScout.Localization;
using VeilScout.ViewModels;

namespace VeilScout.Dungeon.Models;

public class DungeonOptionsObject : BaseViewModel
{
    private bool _isDungeonClosedSoundActive;

    public DungeonOptionsObject()
    {
        IsDungeonClosedSoundActive = SettingsController.CurrentSettings.IsDungeonClosedSoundActive;
    }

    public bool IsDungeonClosedSoundActive
    {
        get => _isDungeonClosedSoundActive;
        set
        {
            _isDungeonClosedSoundActive = value;
            SettingsController.CurrentSettings.IsDungeonClosedSoundActive = _isDungeonClosedSoundActive;
            OnPropertyChanged();
        }
    }

    public static string TranslationSettings => LocalizationController.Translation("SETTINGS");
    public static string TranslationDungeonClosedSoundActive => LocalizationController.Translation("DUNGEON_CLOSED_SOUND_ACTIVE");
}