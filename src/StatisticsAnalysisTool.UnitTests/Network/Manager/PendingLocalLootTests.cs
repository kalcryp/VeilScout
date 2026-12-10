using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using System;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class PendingLocalLootTests
{
    private static DiscoveredItem Mk(long objectId, int itemIndex)
    {
        return new DiscoveredItem
        {
            ObjectId = objectId,
            ItemIndex = itemIndex,
            Quantity = 1
        };
    }

    [Test]
    public void Drain_BodyWithoutPendingLoot_ReturnsEmpty()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));

        queue.Drain(999).Should().BeEmpty();
    }

    [Test]
    public void Drain_BodyWithPendingLoot_ReturnsThePendingItem()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));
        queue.Enqueue(437, Mk(437, 1521), DateTime.UtcNow);

        var drained = queue.Drain(437);

        drained.Should().HaveCount(1);
        drained[0].Item.ItemIndex.Should().Be(1521);
    }

    [Test]
    public void Drain_OnlyReturnsTheRequestedBody()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));
        queue.Enqueue(437, Mk(437, 1521), DateTime.UtcNow);
        queue.Enqueue(438, Mk(438, 1522), DateTime.UtcNow);

        queue.Drain(437).Should().HaveCount(1);
        queue.Drain(438).Should().HaveCount(1);
        queue.Drain(439).Should().BeEmpty();
    }

    [Test]
    public void Enqueue_ExpiredEntry_IsNotDrained()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));
        queue.Enqueue(437, Mk(437, 1521), DateTime.UtcNow.AddSeconds(-60));

        queue.Drain(437).Should().BeEmpty();
    }
}
