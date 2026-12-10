using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace StatisticsAnalysisTool.Diagnostics;

/// <summary>
/// Contadores de la salud del registro de loot.
/// </summary>
public static class LootRegistryDiagnostics
{
    private static readonly long[] Counters = new long[Enum.GetValues<LootRegistryCounter>().Length];

    public static void Increment(LootRegistryCounter counter)
    {
        var index = (int)counter;
        if (index < 0 || index >= Counters.Length) return;
        Interlocked.Increment(ref Counters[index]);
    }

    public static long Get(LootRegistryCounter counter)
    {
        var index = (int)counter;
        if (index < 0 || index >= Counters.Length) return 0;
        return Interlocked.Read(ref Counters[index]);
    }

    public static LootRegistryDiagnosticsSnapshot Snapshot()
    {
        var counters = Enum.GetValues<LootRegistryCounter>()
            .ToDictionary(counter => counter, Get);
        return new LootRegistryDiagnosticsSnapshot(counters, DateTime.UtcNow);
    }

    public static void Reset()
    {
        for (var index = 0; index < Counters.Length; index++)
        {
            Interlocked.Exchange(ref Counters[index], 0);
        }
    }

    public static string ToJson()
    {
        var snapshot = Snapshot();
        var payload = new Dictionary<string, long>();
        foreach (var (counter, value) in snapshot.Counters)
        {
            payload[counter.ToString()] = value;
        }

        return JsonSerializer.Serialize(new
        {
            captured_at_utc = snapshot.CapturedAtUtc,
            counters = payload
        }, new JsonSerializerOptions { WriteIndented = true });
    }
}

public sealed record LootRegistryDiagnosticsSnapshot(
    IReadOnlyDictionary<LootRegistryCounter, long> Counters,
    DateTime CapturedAtUtc);
