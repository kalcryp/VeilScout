using System.Text.Json;
using FluentAssertions;
using NUnit.Framework;
using VeilScout.EventLogging;
using VeilScout.Integration;

namespace VeilScout.UnitTests.Integration;

[TestFixture]
public class ChestLogCaptureDiagnosticsTests
{
    [Test]
    public void ChestLogCaptureStats_CountsResponsesSkipsAndDedupe()
    {
        var stats = new ChestLogCaptureStats();

        stats.RecordResponse(0, 0, 0, 0, 0, 0, 0);
        stats.RecordResponse(10, 6, 3, 1, 0, 5, 1);
        stats.RecordError();

        var diag = stats.Snapshot(7, 4, 5);

        diag.AppVersion.Should().NotBeNullOrWhiteSpace();
        diag.Responses.Should().Be(2);
        diag.EmptyResponses.Should().Be(1);
        diag.RawRows.Should().Be(10);
        diag.DepositsBuilt.Should().Be(6);
        diag.Withdrawals.Should().Be(3);
        diag.UnknownItems.Should().Be(1);
        diag.Added.Should().Be(5);
        diag.Duplicates.Should().Be(1);
        diag.HandlerErrors.Should().Be(1);
        diag.LootEntries.Should().Be(7);
        diag.Participants.Should().Be(4);
        diag.ClientDeposits.Should().Be(5);
    }

    [Test]
    public void CloseSessionRequestDto_SerializesCaptureDiagForHiddenDiscordReport()
    {
        var request = new CloseSessionRequestDto
        {
            SendReview = true,
            CaptureDiag = new CaptureDiagnosticsDto
            {
                AppVersion = "9.7.21",
                Responses = 3,
                EmptyResponses = 1,
                UnknownItems = 2,
                HandlerErrors = 0
            }
        };

        var json = JsonSerializer.Serialize(request);

        json.Should().Contain("\"captureDiag\":{");
        json.Should().Contain("\"v\":\"9.7.21\"");
        json.Should().Contain("\"r\":3");
        json.Should().Contain("\"e\":1");
        json.Should().Contain("\"unk\":2");
        json.Should().Contain("\"err\":0");
    }

    [Test]
    public void LoggingBindings_BuildCaptureDiagnosticsUsesOwnStats()
    {
        var bindings = new LoggingBindings();
        bindings.ChestLogCaptureStats.RecordResponse(4, 2, 1, 1, 0, 2, 0);

        var diag = bindings.BuildCaptureDiagnostics(3, 2, 2);

        diag.Responses.Should().Be(1);
        diag.UnknownItems.Should().Be(1);
        diag.LootEntries.Should().Be(3);
        diag.ClientDeposits.Should().Be(2);
    }
}
