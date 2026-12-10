using VeilScout.Common;
using VeilScout.Network.Manager;
using VeilScout.ViewModels;
using System.Collections.Generic;

namespace VeilScout.EventLogging;

public class LoggingFilterObject : BaseViewModel
{
    private bool? _isSelected;
    private string _name;

    public LoggingFilterObject(LoggingFilterType loggingFilterType)
    {
        LoggingFilterType = loggingFilterType;
    }

    public LoggingFilterType LoggingFilterType { get; }

    private void SetFilter()
    {
        try
        {
            var trackingController = ServiceLocator.Resolve<TrackingController>();

            trackingController?.UpdateFilterType(LoggingFilterType, IsSelected ?? false);
        }
        catch (KeyNotFoundException)
        {
            // ignored
        }
    }

    public bool? IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            SetFilter();
            OnPropertyChanged();
        }
    }

    public string Name
    {
        get => _name;
        set
        {
            _name = value;
            OnPropertyChanged();
        }
    }
}