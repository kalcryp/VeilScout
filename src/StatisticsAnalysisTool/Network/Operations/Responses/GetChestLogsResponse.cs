using Serilog;
using StatisticsAnalysisTool.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace StatisticsAnalysisTool.Network.Operations.Responses;

public class GetChestLogsResponse
{
    public readonly List<long> Timestamps = new();
    public readonly List<string> PlayerNames = new();
    public readonly List<int> ItemIds = new();
    public readonly List<int> Quantities = new();
    public readonly List<int> Enchantments = new();
    public readonly List<int> Qualities = new();

    public GetChestLogsResponse(Dictionary<byte, object> parameters)
    {
        try
        {
            foreach (var kv in parameters ?? new Dictionary<byte, object>())
            {
                var typeName = kv.Value?.GetType().Name ?? "null";
                var len = kv.Value is Array arr ? arr.Length : -1;
                Log.Debug("[chest-log] param key={Key} type={Type} len={Len}", kv.Key, typeName, len);
            }

            // Layout observado (GetChestLogs):
            // 0=playerNames(string[]), 1=itemIds(int16[]), 2=quality/stack?(byte[]),
            // 3=quantities(int16[], signed; negativo=retiro), 4=timestamps(int64[] ticks), 5=(vacio)
            // Fallback: si 0 no parece string[], probar layout antiguo.
            var key0IsStrings = parameters.TryGetValue(0, out var k0) && (k0 is string[] || k0 is IEnumerable<string>);
            var key1IsStrings = parameters.TryGetValue(1, out var k1) && (k1 is string[] || k1 is IEnumerable<string>);

            if (key0IsStrings)
            {
                ReadStrings(k0, PlayerNames);
                if (parameters.TryGetValue(1, out object itemIds)) ReadInts(itemIds, ItemIds);
                if (parameters.TryGetValue(2, out object q2)) ReadInts(q2, Qualities);
                if (parameters.TryGetValue(3, out object quantities)) ReadInts(quantities, Quantities);
                if (parameters.TryGetValue(4, out object ts)) ReadLongs(ts, Timestamps);
                if (parameters.TryGetValue(5, out object ench)) ReadInts(ench, Enchantments);
            }
            else if (key1IsStrings)
            {
                // Legacy fallback: 0=timestamps,1=names,2=itemIds,3=quantities,4=ench,5=quality
                if (parameters.TryGetValue(0, out object ts)) ReadLongs(ts, Timestamps);
                ReadStrings(k1, PlayerNames);
                if (parameters.TryGetValue(2, out object itemIds)) ReadInts(itemIds, ItemIds);
                if (parameters.TryGetValue(3, out object quantities)) ReadInts(quantities, Quantities);
                if (parameters.TryGetValue(4, out object ench)) ReadInts(ench, Enchantments);
                if (parameters.TryGetValue(5, out object qual)) ReadInts(qual, Qualities);
            }
            else
            {
                // Unknown shape: try best-effort by types.
                if (parameters.TryGetValue(0, out object ts)) ReadLongs(ts, Timestamps);
                if (parameters.TryGetValue(1, out object names)) ReadStrings(names, PlayerNames);
                if (parameters.TryGetValue(2, out object itemIds)) ReadInts(itemIds, ItemIds);
                if (parameters.TryGetValue(3, out object quantities)) ReadInts(quantities, Quantities);
                if (parameters.TryGetValue(4, out object ts2) && Timestamps.Count == 0) ReadLongs(ts2, Timestamps);
                if (parameters.TryGetValue(5, out object qual)) ReadInts(qual, Qualities);
            }

            // Some variants put enchant/quality in different slots; keep arrays safe.
            NormalizeLengths();
        }
        catch (Exception e)
        {
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
        }
    }

    private void NormalizeLengths()
    {
        var count = new[] { Timestamps.Count, PlayerNames.Count, ItemIds.Count, Quantities.Count }.Where(x => x > 0).DefaultIfEmpty(0).Min();
        if (count <= 0) return;
        TrimTo(Timestamps, count);
        TrimTo(PlayerNames, count);
        TrimTo(ItemIds, count);
        TrimTo(Quantities, count);
        EnsureSize(Enchantments, count);
        EnsureSize(Qualities, count);
    }

    private static void TrimTo<T>(List<T> list, int count)
    {
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
    }

    private static void EnsureSize(List<int> list, int count)
    {
        while (list.Count < count) list.Add(0);
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
    }

    private static void ReadStrings(object value, List<string> target)
    {
        if (value is IEnumerable<string> strings)
        {
            target.AddRange(strings.Select(x => x ?? string.Empty));
            return;
        }
        if (value is object[] objs)
        {
            foreach (var o in objs) target.Add(o?.ToString() ?? string.Empty);
        }
    }

    private static void ReadLongs(object value, List<long> target)
    {
        switch (value)
        {
            case long[] a: target.AddRange(a); break;
            case int[] a: target.AddRange(a.Select(x => (long)x)); break;
            case short[] a: target.AddRange(a.Select(x => (long)x)); break;
            case byte[] a: target.AddRange(a.Select(x => (long)x)); break;
            case IEnumerable<long> a: target.AddRange(a); break;
            case object[] a: foreach (var o in a) target.Add(o.ObjectToLong() ?? 0); break;
        }
    }

    private static void ReadInts(object value, List<int> target)
    {
        switch (value)
        {
            case int[] a: target.AddRange(a); break;
            case short[] a: target.AddRange(a.Select(x => (int)x)); break;
            case byte[] a: target.AddRange(a.Select(x => (int)x)); break;
            case long[] a: target.AddRange(a.Select(x => (int)x)); break;
            case IEnumerable<int> a: target.AddRange(a); break;
            case object[] a: foreach (var o in a) target.Add(o.ObjectToInt()); break;
        }
    }
}
