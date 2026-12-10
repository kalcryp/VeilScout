using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Integration;
using StatisticsAnalysisTool.Models;
using System;
using System.Linq;
using System.Text.Json;

namespace StatisticsAnalysisTool.UnitTests.Integration;

[TestFixture]
public class WbReviewPayloadBuilderTests
{
    private static LootLoggerObject Loot(string item, DateTime utc, int quantity = 1, string player = "P1") =>
        new() { UniqueItemName = item, UtcPickupTime = utc, Quantity = quantity, LootedByName = player };

    [Test]
    public void BuildLootEntries_OnlyIncludesItemsInsideWindow()
    {
        var from = new DateTime(2026, 8, 13, 20, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 8, 13, 21, 0, 0, DateTimeKind.Utc);
        var entries = new[]
        {
            Loot("T4_BAG", from.AddMinutes(1)),
            Loot("T4_BAG", to),
            Loot("T4_BAG", from.AddMinutes(-1)),
            Loot("T4_BAG", to.AddSeconds(1))
        };

        var result = WbReviewPayloadBuilder.BuildLootEntries(entries, from, to);

        result.Should().HaveCount(2);
        result.Select(x => x.ItemName).Should().OnlyContain(x => x == "T4_BAG");
    }

    [Test]
    public void BuildLootEntries_IgnoresKillEntriesAndNonPositiveQuantities()
    {
        var from = new DateTime(2026, 8, 13, 20, 0, 0, DateTimeKind.Utc);
        var to = from.AddHours(1);
        var kill = new LootLoggerObject { Died = "Someone", KilledBy = "Other", UtcPickupTime = from.AddMinutes(5) };
        var zero = Loot("T4_BAG", from.AddMinutes(6), 0);

        var result = WbReviewPayloadBuilder.BuildLootEntries(new[] { kill, zero }, from, to);

        result.Should().BeEmpty();
    }

    [Test]
    public void BuildLootEntries_MapsServerContract()
    {
        var from = new DateTime(2026, 8, 13, 20, 0, 0, DateTimeKind.Utc);
        var entry = Loot("T5_SWORD@1", from.AddMinutes(10), 3, "Alice");

        var result = WbReviewPayloadBuilder.BuildLootEntries(new[] { entry }, from, from.AddHours(1));

        result.Should().ContainSingle();
        result[0].EntryType.Should().Be("item");
        result[0].ItemName.Should().Be("T5_SWORD@1");
        result[0].Quantity.Should().Be(3);
        result[0].LootedByName.Should().Be("Alice");
        result[0].IsTrash.Should().BeFalse();
        result[0].UtcPickupTime.Should().Be("2026-08-13T20:10:00.0000000Z");
    }

    [Test]
    public void BuildLootEntries_ExcludesUnresolvedUnknownItems()
    {
        var from = new DateTime(2026, 8, 13, 20, 0, 0, DateTimeKind.Utc);
        var unknown = Loot("UNKNOWN_ITEM_123", from.AddMinutes(1));

        var result = WbReviewPayloadBuilder.BuildLootEntries(new[] { unknown }, from, from.AddHours(1));

        result.Should().BeEmpty();
    }

    [Test]
    public void BuildParticipants_TrimsDedupesAndAddsLocalPlayer()
    {
        var result = WbReviewPayloadBuilder.BuildParticipants(
            new[] { " Alice ", "alice", "", "Bob", null },
            "Carol");

        result.Should().Equal("Alice", "Bob", "Carol");
    }

    [Test]
    public void BuildParticipants_DoesNotDuplicateLocalPlayerIgnoringCase()
    {
        var result = WbReviewPayloadBuilder.BuildParticipants(new[] { "Alice" }, "alice");

        result.Should().Equal("Alice");
    }

    [Test]
    public void CloseSessionRequestDto_SerializesTheFieldNamesSessionsJsReads()
    {
        var request = new CloseSessionRequestDto
        {
            SendReview = true,
            Participants = { "Alice" },
            LootEntries =
            {
                new ReviewLootEntryDto
                {
                    ItemName = "T4_BAG",
                    Quantity = 1,
                    LootedByName = "Alice",
                    UtcPickupTime = "2026-08-13T20:10:00.0000000Z"
                }
            }
        };

        var json = JsonSerializer.Serialize(request);

        json.Should().Contain("\"sendReview\":true");
        json.Should().Contain("\"participants\":[\"Alice\"]");
        json.Should().Contain("\"lootEntries\":[");
        json.Should().Contain("\"entryType\":\"item\"");
        json.Should().Contain("\"itemName\":\"T4_BAG\"");
        json.Should().Contain("\"quantity\":1");
        json.Should().Contain("\"lootedByName\":\"Alice\"");
        json.Should().Contain("\"isTrash\":false");
        json.Should().Contain("\"utcPickupTime\":\"2026-08-13T20:10:00.0000000Z\"");
    }

    [Test]
    public void CloseSessionRequestDto_SerializesDepositsFieldForLocalFirstComparison()
    {
        var request = new CloseSessionRequestDto
        {
            SendReview = true,
            Participants = { "Alice" },
            Deposits =
            {
                new ReviewDepositEntryDto
                {
                    PlayerName = "Alice",
                    ItemName = "T4_BAG",
                    Quantity = 1,
                    UtcPickupTime = "2026-08-13T20:10:00.0000000Z"
                }
            }
        };

        var json = JsonSerializer.Serialize(request);

        json.Should().Contain("\"deposits\":[");
        json.Should().Contain("\"playerName\":\"Alice\"");
        json.Should().Contain("\"itemName\":\"T4_BAG\"");
        json.Should().Contain("\"quantity\":1");
        json.Should().Contain("\"utcPickupTime\":\"2026-08-13T20:10:00.0000000Z\"");
    }
}
