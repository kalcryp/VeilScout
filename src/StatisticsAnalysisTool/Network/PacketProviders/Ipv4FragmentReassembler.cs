#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace StatisticsAnalysisTool.Network.PacketProviders;

/// <summary>
/// Reensamblado de fragmentos IPv4 para datagramas UDP.
/// </summary>
public sealed class Ipv4FragmentReassembler
{
    private const int MaxIPv4PayloadLength = 65535;

    private readonly int _maxPendingPackages;
    private readonly TimeSpan _timeout;
    private readonly Lock _sync = new();
    private readonly Dictionary<FragmentKey, FragmentBuffer> _pending = [];

    public Ipv4FragmentReassembler(int maxPendingPackages = 256, TimeSpan? timeout = null)
    {
        _maxPendingPackages = maxPendingPackages > 0 ? maxPendingPackages : 1;
        _timeout = timeout ?? TimeSpan.FromSeconds(15);
    }

    public int PendingCount
    {
        get
        {
            lock (_sync)
            {
                return _pending.Count;
            }
        }
    }

    public byte[]? AddFragment(
        string sourceIp,
        string destinationIp,
        ushort identification,
        byte protocol,
        int fragmentOffset,
        bool hasMoreFragments,
        ReadOnlySpan<byte> payload)
    {
        if (fragmentOffset < 0 || payload.Length <= 0 || payload.Length > MaxIPv4PayloadLength - fragmentOffset)
        {
            return null;
        }

        lock (_sync)
        {
            RemoveExpired();

            var key = new FragmentKey(sourceIp, destinationIp, identification, protocol);
            if (!_pending.TryGetValue(key, out var buffer))
            {
                buffer = new FragmentBuffer();
                _pending[key] = buffer;
            }

            buffer.LastSeenUtc = DateTime.UtcNow;

            if (!hasMoreFragments)
            {
                buffer.TotalLength = fragmentOffset + payload.Length;
            }

            payload.CopyTo(buffer.Payload.AsSpan(fragmentOffset));

            var fragmentEnd = fragmentOffset + payload.Length;
            for (var index = fragmentOffset; index < fragmentEnd; index++)
            {
                if (buffer.ReceivedBytes[index])
                {
                    continue;
                }

                buffer.ReceivedBytes[index] = true;
                buffer.ReceivedBytesCount++;
            }

            if (buffer.TotalLength is not { } totalLength || buffer.ReceivedBytesCount < totalLength)
            {
                Trim();
                return null;
            }

            _pending.Remove(key);
            return buffer.Payload.AsSpan(0, totalLength).ToArray();
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _pending.Clear();
        }
    }

    private void RemoveExpired()
    {
        var expirationUtc = DateTime.UtcNow - _timeout;
        var expiredKeys = _pending.Where(x => x.Value.LastSeenUtc < expirationUtc).Select(x => x.Key).ToList();
        foreach (var expiredKey in expiredKeys)
        {
            _pending.Remove(expiredKey);
        }
    }

    private void Trim()
    {
        if (_pending.Count <= _maxPendingPackages)
        {
            return;
        }

        var keysToRemove = _pending
            .OrderBy(x => x.Value.LastSeenUtc)
            .Take(_pending.Count - _maxPendingPackages)
            .Select(x => x.Key)
            .ToList();

        foreach (var key in keysToRemove)
        {
            _pending.Remove(key);
        }
    }

    private readonly record struct FragmentKey(string SourceIp, string DestinationIp, ushort Identification, byte Protocol);

    private sealed class FragmentBuffer
    {
        public byte[] Payload { get; } = new byte[MaxIPv4PayloadLength];
        public bool[] ReceivedBytes { get; } = new bool[MaxIPv4PayloadLength];
        public int ReceivedBytesCount { get; set; }
        public int? TotalLength { get; set; }
        public DateTime LastSeenUtc { get; set; }
    }
}
