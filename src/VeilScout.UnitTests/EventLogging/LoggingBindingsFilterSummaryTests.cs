using FluentAssertions;
using NUnit.Framework;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using VeilScout.EventLogging;

namespace VeilScout.UnitTests.EventLogging;

[TestFixture]
public class LoggingBindingsFilterSummaryTests
{
    [Test]
    public void AddingFilter_RaisesNotificationFilterSummaryChanged()
    {
        var bindings = new LoggingBindings();
        var raisedProperties = new List<string?>();
        bindings.PropertyChanged += (_, args) => raisedProperties.Add(args.PropertyName);

        bindings.Filters.Add(new LoggingFilterObject(LoggingFilterType.SimpleLoot)
        {
            IsSelected = true,
            Name = "Simple"
        });

        raisedProperties.Should().Contain(nameof(LoggingBindings.NotificationFilterSummary));
    }

    [Test]
    public void NotificationFilterSummary_ChangesWhenFiltersArePopulatedAfterInitialRead()
    {
        var bindings = new LoggingBindings();

        // Simula el primer render: la vista lee el resumen con la colección vacía.
        var before = bindings.NotificationFilterSummary;

        bindings.Filters.Add(new LoggingFilterObject(LoggingFilterType.SimpleLoot) { IsSelected = true });

        bindings.NotificationFilterSummary.Should().NotBe(before);
    }

    [Test]
    public void ReplacingFilters_RaisesSummaryAndSubscribesNewCollection()
    {
        var bindings = new LoggingBindings();
        var summaryNotifications = 0;
        bindings.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(LoggingBindings.NotificationFilterSummary))
            {
                summaryNotifications++;
            }
        };

        var replacement = new ObservableCollection<LoggingFilterObject>();
        bindings.Filters = replacement;
        var afterAssignment = summaryNotifications;

        replacement.Add(new LoggingFilterObject(LoggingFilterType.Kill) { IsSelected = true });

        summaryNotifications.Should().BeGreaterThan(afterAssignment);
    }
}
