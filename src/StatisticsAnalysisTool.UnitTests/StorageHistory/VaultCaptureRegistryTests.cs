using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.StorageHistory;
using System;
using System.Linq;

namespace StatisticsAnalysisTool.UnitTests.StorageHistory;

[TestFixture]
public class VaultCaptureRegistryTests
{
    [Test]
    public void CountInWindow_WithNoCaptures_ReturnsZero()
    {
        var registry = new VaultCaptureRegistry();

        registry.CountInWindow(DateTime.UtcNow.AddHours(-1), DateTime.UtcNow)
            .Should().Be(0);
    }

    [Test]
    public void CountInWindow_CountsCapturesInsideWindowOnly()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.Zero);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        registry.Register(now.AddMinutes(-30));
        registry.Register(now.AddMinutes(-10));
        registry.Register(now.AddMinutes(-5));

        registry.CountInWindow(now.AddMinutes(-20), now).Should().Be(2);
        registry.CountInWindow(now.AddMinutes(-40), now.AddMinutes(-20)).Should().Be(1);
        registry.CountInWindow(now.AddMinutes(1), now.AddMinutes(2)).Should().Be(0);
    }

    [Test]
    public void CountInWindow_WithInvertedWindow_ReturnsZero()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.Zero);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        registry.Register(now);

        registry.CountInWindow(now, now.AddMinutes(-1)).Should().Be(0);
    }

    [Test]
    public void Register_WithinDedupeWindow_DoesNotCountTwice()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.FromSeconds(5));
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        registry.Register(now);
        registry.Register(now.AddSeconds(2));

        registry.CountInWindow(now.AddMinutes(-1), now.AddMinutes(1)).Should().Be(1);
    }

    [Test]
    public void Register_AfterDedupeWindow_CountsAgain()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.FromSeconds(5));
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        registry.Register(now);
        registry.Register(now.AddSeconds(30));

        registry.CountInWindow(now.AddMinutes(-1), now.AddMinutes(1)).Should().Be(2);
    }

    [Test]
    public void Register_KeepsOnlyMostRecentEntries()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.Zero);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        for (var i = 0; i < 300; i++)
        {
            registry.Register(now.AddSeconds(i));
        }

        registry.CountInWindow(now.AddMinutes(-1), now.AddMinutes(10)).Should().Be(256);
    }

    [Test]
    public void Register_ReturnsTrueWhenAddedAndFalseWhenDeduped()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.FromSeconds(5));
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        registry.Register(now).Should().BeTrue();
        registry.Register(now.AddSeconds(2)).Should().BeFalse();
        registry.Register(now.AddSeconds(30)).Should().BeTrue();
    }

    [Test]
    public void Seed_LoadsPersistedCapturesIntoWindow()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.Zero);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        registry.Seed(new[] { now.AddMinutes(-30), now.AddMinutes(-5) });

        registry.CountInWindow(now.AddMinutes(-10), now).Should().Be(1);
        registry.CountInWindow(now.AddMinutes(-60), now).Should().Be(2);
    }

    [Test]
    public void Seed_NormalizesUnspecifiedKindToUtc()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.Zero);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        var unspecified = new DateTime(2026, 12, 6, 11, 55, 0, DateTimeKind.Unspecified);

        registry.Seed(new[] { unspecified });

        registry.GetSnapshot().Single().Kind.Should().Be(DateTimeKind.Utc);
        registry.CountInWindow(now.AddMinutes(-10), now).Should().Be(1);
    }

    [Test]
    public void Seed_TrimsToMaxEntries()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.Zero);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        var captures = new System.Collections.Generic.List<DateTime>();

        for (var i = 0; i < 300; i++)
        {
            captures.Add(now.AddSeconds(i));
        }

        registry.Seed(captures);

        registry.CountInWindow(now.AddMinutes(-1), now.AddMinutes(10)).Should().Be(256);
    }

    [Test]
    public void GetSnapshot_ReturnsRegisteredCapturesInOrder()
    {
        var registry = new VaultCaptureRegistry(TimeSpan.Zero);
        var first = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        var second = first.AddMinutes(1);

        registry.Register(first);
        registry.Register(second);

        var snapshot = registry.GetSnapshot();

        snapshot.Should().HaveCount(2);
        snapshot[0].Should().Be(first);
        snapshot[1].Should().Be(second);
    }
}
