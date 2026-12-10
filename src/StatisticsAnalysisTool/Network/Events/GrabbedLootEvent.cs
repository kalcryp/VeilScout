using Serilog;
using StatisticsAnalysisTool.Common;
using StatisticsAnalysisTool.Enumerations;
using StatisticsAnalysisTool.Localization;
using StatisticsAnalysisTool.Models.NetworkModel;
using System;
using System.Collections.Generic;
using System.Reflection;
using StatisticsAnalysisTool.Diagnostics;

namespace StatisticsAnalysisTool.Network.Events;

public class GrabbedLootEvent
{
    public readonly Loot Loot;

    private readonly string _lootedFromName;
    private readonly string _looterByName;
    private readonly bool _isSilver;
    private readonly int _itemIndex;
    private readonly int _quantity;
    private long? _serverTimestampInternal;

    public GrabbedLootEvent(Dictionary<byte, object> parameters)
    {
        try
        {
            // Timestamp del servidor: lo detecta ServerTimestampDetector por rango.
            // Es un tick monotono, NO un epoch unix: sirve para ORDENAR, no para construir una DateTime.
            var (serverTimestamp, serverTimestampKey) = ServerTimestampDetector.Detect(parameters);
            _serverTimestampInternal = serverTimestamp;
            if (serverTimestamp.HasValue)
            {
                Log.Debug("[loot] OtherGrabbedLoot con timestamp de servidor {Timestamp} en la clave {Key}", serverTimestamp, serverTimestampKey);
            }

            if (parameters.ContainsKey(1))
            {
                var lootedFromRaw = parameters[1]?.ToString();
                _lootedFromName = MobController.IsMob(lootedFromRaw ?? string.Empty)
                    ? LocalizationController.Translation("MOB")
                    : lootedFromRaw ?? string.Empty;
            }

            if (parameters.ContainsKey(2))
            {
                _looterByName = parameters[2].ToString();
            }

            if (parameters.ContainsKey(3))
            {
                _isSilver = parameters[3].ObjectToBool();
            }

            if (parameters.ContainsKey(4))
            {
                _itemIndex = parameters[4].ObjectToInt();
            }

            if (parameters.ContainsKey(5))
            {
                _quantity = parameters[5].ObjectToInt();
            }

            Loot = new Loot()
            {
                LootedFromName = _lootedFromName,
                IsTrash = ItemController.IsTrash(_itemIndex) && !_isSilver,
                ItemIndex = _itemIndex,
                LootedByName = _looterByName,
                IsSilver = _isSilver,
                Quantity = _quantity,
                ServerTimestampInternal = _serverTimestampInternal,
                TimestampSource = _serverTimestampInternal.HasValue ? LootTimestampSource.ServerEvent : LootTimestampSource.ParseTime
            };
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
        }
    }
}