using Serilog;
using VeilScout.Common;
using VeilScout.Enumerations;
using VeilScout.EventValidations;
using VeilScout.Network.Time;
using System;
using System.Collections.Generic;
using System.Reflection;
using VeilScout.Diagnostics;

namespace VeilScout.Network.Events;

public class HealthUpdateEvent
{
    public long CauserId;
    public int CausingSpellIndex;
    public EffectOrigin EffectOrigin;
    public EffectType EffectType;
    public double HealthChange;
    public double NewHealthValue;
    public bool HasNewHealthValue;

    public long AffectedObjectId;
    public GameTimeStamp TimeStamp;

    public HealthUpdateEvent(Dictionary<byte, object> parameters)
    {
        EventValidator.IsEventValid(EventCodes.HealthUpdate, parameters);

        try
        {
            if (parameters.TryGetValue(0, out object affectedObjectId))
            {
                AffectedObjectId = affectedObjectId.ObjectToLong() ?? throw new ArgumentNullException();
            }

            if (parameters.TryGetValue(1, out object timestamp))
            {
                TimeStamp = new GameTimeStamp(timestamp.ObjectToLong() ?? 0);
            }

            if (parameters.TryGetValue(2, out object healthChange))
            {
                HealthChange = healthChange.ObjectToDouble();
            }

            if (parameters.TryGetValue(3, out object newHealthValue))
            {
                NewHealthValue = newHealthValue.ObjectToDouble();
                HasNewHealthValue = true;
            }

            if (parameters.TryGetValue(4, out object effectType))
            {
                EffectType = (EffectType) (effectType as byte? ?? 0);
            }

            if (parameters.TryGetValue(5, out object effectOrigin))
            {
                EffectOrigin = (EffectOrigin) (effectOrigin as byte? ?? 9);
            }

            if (parameters.TryGetValue(6, out object causerId))
            {
                CauserId = causerId.ObjectToLong() ?? throw new ArgumentNullException();
            }

            if (parameters.TryGetValue(7, out object causingSpellType))
            {
                CausingSpellIndex = causingSpellType.ObjectToShort();
            }
        }
        catch (ArgumentNullException ex)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, ex);
            Log.Error(ex, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
        }
    }
}