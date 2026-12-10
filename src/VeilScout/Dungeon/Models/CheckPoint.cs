using VeilScout.Enumerations;
using VeilScout.Localization;
using VeilScout.ViewModels;

namespace VeilScout.Dungeon.Models;

public class CheckPoint : BaseViewModel
{
    private CheckPointStatus _status;
    public int Id { get; set; }

    public CheckPointStatus Status
    {
        get => _status;
        set
        {
            _status = value;
            OnPropertyChanged();
        }
    }

    public static string TranslationCheckPoint => LocalizationController.Translation("CHECKPOINT");
}