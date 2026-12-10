using VeilScout.Localization;

namespace VeilScout.ViewModels;

public class ToolLoadingWindowViewModel : BaseViewModel
{
    private double _progressBarValue;

    public double ProgressBarValue
    {
        get => _progressBarValue;
        set
        {
            _progressBarValue = value;
            OnPropertyChanged();
        }
    }

    public static string TranslationLoading => LocalizationController.Translation("LOADING");
}