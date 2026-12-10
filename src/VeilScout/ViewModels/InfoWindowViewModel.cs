using VeilScout.Common.UserSettings;
using VeilScout.Models.TranslationModel;
using VeilScout.Properties;

namespace VeilScout.ViewModels;

internal class InfoWindowViewModel : BaseViewModel
{
    private bool _showNotAgainChecked;
    private InfoWindowTranslation _translation;

    public InfoWindowViewModel()
    {
        Init();
    }

    private void Init()
    {
        Translation = new InfoWindowTranslation();
    }

    #region Bindings

    public InfoWindowTranslation Translation
    {
        get => _translation;
        set
        {
            _translation = value;
            OnPropertyChanged();
        }
    }

    public bool ShowNotAgainChecked
    {
        get => _showNotAgainChecked;
        set
        {
            _showNotAgainChecked = value;
            SettingsController.CurrentSettings.IsInfoWindowShownOnStart = !_showNotAgainChecked;
            OnPropertyChanged();
        }
    }
    #endregion Bindings
}