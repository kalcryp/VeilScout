using FluentAssertions;
using NUnit.Framework;
using VeilScout.Enumerations;
using VeilScout.Network.Events;

namespace VeilScout.UnitTests.Network.Events;

[TestFixture]
public class UpdateCurrencyEventTests
{
    [Test]
    public void Constructor_WithIntCityFactionParameter_SetsFortSterlingFaction()
    {
        var parameters = new Dictionary<byte, object>
        {
            { 2, 3 }
        };

        var result = new UpdateCurrencyEvent(parameters);

        result.CityFaction.Should().Be(CityFaction.FortSterling);
    }
}