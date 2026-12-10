using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using System;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class LootDeduplicationWindowTests
{
    private static readonly DateTime T0 = new(2026, 5, 20, 12, 0, 0, DateTimeKind.Utc);

    private static Loot Mk(int itemIndex, int quantity, string lootedFrom, string lootedBy, DateTime utc)
    {
        return new Loot
        {
            ItemIndex = itemIndex,
            Quantity = quantity,
            LootedFromName = lootedFrom,
            LootedByName = lootedBy,
            UtcPickupTime = utc
        };
    }

    [Test]
    public void IsDuplicate_SameItemSameSourceSamePlayerWithinTolerance_ReturnsTrue()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddMilliseconds(400)))
            .Should().BeTrue();
    }

    [Test]
    public void IsDuplicate_SameItemSameSourceSamePlayerOutsideTolerance_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddSeconds(5)))
            .Should().BeFalse();
    }

    [Test]
    public void IsDuplicate_SameItemSameSourceDifferentPlayer_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerTwo", T0.AddSeconds(1)))
            .Should().BeFalse("dos jugadores distintos generan dos entradas distintas del registro");
    }

    [Test]
    public void IsDuplicate_DuplicateNotImmediatelyPreceding_ReturnsTrue()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));
        window.Record(Mk(9999, 1, "Direboar@MOB", "PlayerTwo", T0.AddMilliseconds(500)));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0))
            .Should().BeTrue("la ventana mira toda su ventana temporal, no solo la ultima entrada");
    }

    [Test]
    public void IsDuplicate_DifferentQuantity_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 7, "Direboar@MOB", "PlayerOne", T0.AddMilliseconds(500)))
            .Should().BeFalse();
    }

    [Test]
    public void IsDuplicate_OutOfOrderArrivalOutsideTolerance_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddSeconds(-30)))
            .Should().BeFalse();
    }

    [Test]
    public void Record_EntriesOlderThanTolerance_AreEvicted()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddSeconds(60)));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0))
            .Should().BeFalse("las entradas vencidas se expulsan de la ventana");
    }

    [Test]
    public void Clear_RemovesEveryEntry()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));
        window.Clear();

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0))
            .Should().BeFalse();
    }
}
