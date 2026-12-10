using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using System.Linq;
using System.Threading.Tasks;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class DiscoveredLootStoreTests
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
    public void TryAdd_NewObjectId_StoresAndReturnsTrue()
    {
        var store = new DiscoveredLootStore();

        store.TryAdd(Mk(437, 1521)).Should().BeTrue();
        store.Count.Should().Be(1);
        store.Find(437).ItemIndex.Should().Be(1521);
    }

    [Test]
    public void TryAdd_RecycledObjectId_ReplacesTheOldEntry()
    {
        var store = new DiscoveredLootStore();
        store.TryAdd(Mk(437, 1521));

        store.TryAdd(Mk(437, 9999)).Should().BeFalse("el ObjectId fue reciclado: la entrada nueva reemplaza a la vieja");

        store.Count.Should().Be(1);
        store.Find(437).ItemIndex.Should().Be(9999, "la entrada nueva debe ganar, si no el pickup se resuelve contra el item viejo");
    }

    [Test]
    public void Find_UnknownObjectId_ReturnsNull()
    {
        var store = new DiscoveredLootStore();

        store.Find(123).Should().BeNull();
    }

    [Test]
    public void TryAdd_OverCapacity_EvictsTheOldestEntry()
    {
        var store = new DiscoveredLootStore(capacity: 4);

        for (var i = 1; i <= 6; i++)
        {
            store.TryAdd(Mk(i, 1000 + i));
        }

        store.Count.Should().BeLessThanOrEqualTo(4);
        store.Find(1).Should().BeNull("la entrada mas vieja se expulsa");
        store.Find(6).Should().NotBeNull();
    }

    [Test]
    public void Clear_EmptiesTheStore()
    {
        var store = new DiscoveredLootStore();
        store.TryAdd(Mk(1, 1000));

        store.Clear();

        store.Count.Should().Be(0);
    }

    [Test]
    public async Task TryAdd_ConcurrentCalls_KeepTheStoreConsistent()
    {
        var store = new DiscoveredLootStore();
        const int count = 500;

        await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(() => store.TryAdd(Mk(i + 1, 1000 + i)))));

        store.Count.Should().Be(count);
        store.Find(1).Should().NotBeNull();
        store.Find(count).Should().NotBeNull();
    }
}
