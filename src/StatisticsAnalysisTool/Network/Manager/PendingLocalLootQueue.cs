using StatisticsAnalysisTool.Models.NetworkModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StatisticsAnalysisTool.Network.Manager;

/// <summary>
/// Pickups del jugador local que llegaron antes de que se identificara el cuerpo.
/// </summary>
public sealed class PendingLocalLootQueue
{
    private readonly TimeSpan _expiration;
    private readonly List<(long BodyObjectId, DiscoveredItem Item, DateTime EnqueuedUtc)> _pending = [];

    public PendingLocalLootQueue(TimeSpan expiration)
    {
        _expiration = expiration;
    }

    public int Count => _pending.Count;
    public int ExpiredCount { get; private set; }

    public void Enqueue(long bodyObjectId, DiscoveredItem item, DateTime enqueuedUtc)
    {
        if (item is null) return;
        _pending.Add((bodyObjectId, item, enqueuedUtc));
        RemoveExpired(enqueuedUtc);
    }

    public IReadOnlyList<(long BodyObjectId, DiscoveredItem Item)> Drain(long bodyObjectId)
    {
        RemoveExpired(DateTime.UtcNow);
        var matching = _pending.Where(x => x.BodyObjectId == bodyObjectId).ToList();
        _pending.RemoveAll(x => x.BodyObjectId == bodyObjectId);
        return matching.Select(x => (x.BodyObjectId, x.Item)).ToList();
    }

    public void Clear() => _pending.Clear();

    private void RemoveExpired(DateTime referenceUtc)
    {
        var cutoff = referenceUtc - _expiration;
        var expiredCount = _pending.RemoveAll(x => x.EnqueuedUtc < cutoff);
        if (expiredCount > 0) ExpiredCount += expiredCount;
    }
}
