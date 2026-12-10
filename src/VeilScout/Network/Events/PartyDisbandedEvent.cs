using System;
using System.Collections.Generic;
using VeilScout.Common;

namespace VeilScout.Network.Events;

public class PartyDisbandedEvent
{
    public Guid UserGuid { get; }
    public string Username { get; }
    public bool LooksLikePlayerJoined { get; }

    public PartyDisbandedEvent(Dictionary<byte, object> parameters)
    {
        // Protocol drift: wire code mapped as PartyDisbanded may carry a player-joined payload.
        if (parameters != null && parameters.TryGetValue(1, out var guidObj) && parameters.TryGetValue(2, out var nameObj))
        {
            UserGuid = guidObj.ObjectToGuid() ?? Guid.Empty;
            Username = nameObj as string ?? string.Empty;
            LooksLikePlayerJoined = UserGuid != Guid.Empty && !string.IsNullOrWhiteSpace(Username);
        }
    }
}