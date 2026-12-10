using VeilScout.EventValidations;
using VeilScout.Localization;
using System.Windows.Data;

namespace VeilScout.ViewModels;

public class EventValidationViewModel : BaseViewModel
{
    private ListCollectionView _eventValidationCollectionView;

    public EventValidationViewModel()
    {
        Init();
    }

    private void Init()
    {
        EventValidator.Init();

        EventValidationCollectionView = CollectionViewSource.GetDefaultView(EventValidator.ValidatingEvents) as ListCollectionView;
        if (EventValidationCollectionView != null)
        {
            EventValidationCollectionView.IsLiveSorting = true;
            EventValidationCollectionView.IsLiveFiltering = true;
        }
    }

    public ListCollectionView EventValidationCollectionView
    {
        get => _eventValidationCollectionView;
        set
        {
            _eventValidationCollectionView = value;
            OnPropertyChanged();
        }
    }

    public static string TranslationReset => $"{LocalizationController.Translation("RESET")}";
    public static string TranslationTitle => $"{LocalizationController.Translation("EVENT_VALIDATION")}";
}