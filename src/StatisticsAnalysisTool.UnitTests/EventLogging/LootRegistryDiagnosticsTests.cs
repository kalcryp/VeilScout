using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Diagnostics;

namespace StatisticsAnalysisTool.UnitTests.EventLogging;

[TestFixture]
public class LootRegistryDiagnosticsTests
{
    [SetUp]
    public void SetUp()
    {
        LootRegistryDiagnostics.Reset();
    }

    [Test]
    public void Increment_IncreasesCounter()
    {
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);

        LootRegistryDiagnostics.Get(LootRegistryCounter.LootEventsReceived).Should().Be(2);
    }

    [Test]
    public void Snapshot_ContainsAllCounters()
    {
        var snapshot = LootRegistryDiagnostics.Snapshot();

        snapshot.Counters.Should().ContainKey(LootRegistryCounter.LootEventsReceived);
        snapshot.Counters.Should().ContainKey(LootRegistryCounter.LootEventsRecorded);
        snapshot.Counters.Should().ContainKey(LootRegistryCounter.LootDroppedByGuildRestriction);
    }

    [Test]
    public void ToJson_IsNotEmpty()
    {
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsRecorded);
        var json = LootRegistryDiagnostics.ToJson();

        json.Should().Contain("LootEventsRecorded");
        json.Should().Contain("captured_at_utc");
    }
}
