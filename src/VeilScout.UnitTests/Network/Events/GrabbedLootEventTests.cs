using FluentAssertions;
using NUnit.Framework;
using VeilScout.Network.Events;

namespace VeilScout.UnitTests.Network.Events;

[TestFixture]
public class GrabbedLootEventTests
{
    // Parametros reales del evento OtherGrabbedLoot (Albion 10.x):
    // 0: ObjectId, 1: LootedBody (nombre del jugador o MOB), 2: Looter,
    // 3: IsSilver, 4: ItemId, 5: Quantity.
    private const byte LootedBodyKey = 1;
    private const byte LooterKey = 2;
    private const byte IsSilverKey = 3;
    private const byte ItemIndexKey = 4;
    private const byte QuantityKey = 5;

    [Test]
    public void Constructor_WithItemLootParameters_ParsesLootedByAndFrom()
    {
        var parameters = new Dictionary<byte, object>
        {
            { 0, 424L },
            { LootedBodyKey, "Bruno313" },
            { LooterKey, "Triky313" },
            { ItemIndexKey, 1841 },
            { QuantityKey, 1 }
        };

        var grabbedLootEvent = new GrabbedLootEvent(parameters);

        grabbedLootEvent.Loot.Should().NotBeNull();
        grabbedLootEvent.Loot.LootedFromName.Should().Be("Bruno313");
        grabbedLootEvent.Loot.LootedByName.Should().Be("Triky313");
        grabbedLootEvent.Loot.ItemIndex.Should().Be(1841);
        grabbedLootEvent.Loot.Quantity.Should().Be(1);
        grabbedLootEvent.Loot.IsSilver.Should().BeFalse();
    }

    [Test]
    public void Constructor_WithSilverLootParameters_FlagsSilverAndKeepsQuantity()
    {
        var parameters = new Dictionary<byte, object>
        {
            { 0, 6436L },
            { LooterKey, "Triky313" },
            { IsSilverKey, true },
            { QuantityKey, 1550115L }
        };

        var grabbedLootEvent = new GrabbedLootEvent(parameters);

        grabbedLootEvent.Loot.Should().NotBeNull();
        grabbedLootEvent.Loot.LootedByName.Should().Be("Triky313");
        grabbedLootEvent.Loot.LootedFromName.Should().BeNullOrEmpty();
        grabbedLootEvent.Loot.IsSilver.Should().BeTrue();
        grabbedLootEvent.Loot.Quantity.Should().Be(1550115);
    }

    [Test]
    public void Constructor_WithPartyMemberAsLooter_PreservesLooterNameForPartyFilter()
    {
        var parameters = new Dictionary<byte, object>
        {
            { LootedBodyKey, "MORNTEX" },
            { LooterKey, "DeathreachPriory" },
            { ItemIndexKey, 5564 },
            { QuantityKey, 2 }
        };

        var grabbedLootEvent = new GrabbedLootEvent(parameters);

        grabbedLootEvent.Loot.LootedByName.Should().Be("DeathreachPriory");
        grabbedLootEvent.Loot.LootedFromName.Should().Be("MORNTEX");
        grabbedLootEvent.Loot.Quantity.Should().Be(2);
    }
}
