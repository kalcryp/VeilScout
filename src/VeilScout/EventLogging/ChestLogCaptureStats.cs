using System;
using System.Reflection;
using VeilScout.Integration;

namespace VeilScout.EventLogging;

public sealed class ChestLogCaptureStats
{
    private readonly object _sync = new();
    private int _responses;
    private int _emptyResponses;
    private int _rawRows;
    private int _depositsBuilt;
    private int _withdrawals;
    private int _unknownItems;
    private int _badTimestamps;
    private int _added;
    private int _duplicates;
    private int _handlerErrors;

    public void RecordResponse(int rawRows, int depositsBuilt, int withdrawals, int unknownItems, int badTimestamps, int added, int duplicates)
    {
        lock (_sync)
        {
            _responses++;
            if (rawRows <= 0)
            {
                _emptyResponses++;
            }
            _rawRows += Math.Max(0, rawRows);
            _depositsBuilt += Math.Max(0, depositsBuilt);
            _withdrawals += Math.Max(0, withdrawals);
            _unknownItems += Math.Max(0, unknownItems);
            _badTimestamps += Math.Max(0, badTimestamps);
            _added += Math.Max(0, added);
            _duplicates += Math.Max(0, duplicates);
        }
    }

    public void RecordError()
    {
        lock (_sync)
        {
            _handlerErrors++;
        }
    }

    public CaptureDiagnosticsDto Snapshot(int lootEntries, int participants, int clientDeposits)
    {
        lock (_sync)
        {
            return new CaptureDiagnosticsDto
            {
                AppVersion = GetAppVersion(),
                Responses = _responses,
                EmptyResponses = _emptyResponses,
                RawRows = _rawRows,
                DepositsBuilt = _depositsBuilt,
                Withdrawals = _withdrawals,
                UnknownItems = _unknownItems,
                BadTimestamps = _badTimestamps,
                Added = _added,
                Duplicates = _duplicates,
                HandlerErrors = _handlerErrors,
                LootEntries = lootEntries,
                Participants = participants,
                ClientDeposits = clientDeposits
            };
        }
    }

    private static string GetAppVersion()
    {
        var raw = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
        }

        var plus = raw.IndexOf('+');
        return plus >= 0 ? raw.Substring(0, plus) : raw;
    }
}
