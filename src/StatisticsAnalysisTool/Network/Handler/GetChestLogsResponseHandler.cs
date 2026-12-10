using Serilog;
using StatisticsAnalysisTool.Common;
using StatisticsAnalysisTool.EventLogging;
using StatisticsAnalysisTool.Network.Manager;
using StatisticsAnalysisTool.Network.Operations.Responses;
using StatisticsAnalysisTool.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StatisticsAnalysisTool.Network.Handler;

public class GetChestLogsResponseHandler : ResponsePacketHandler<GetChestLogsResponse>
{
    private readonly TrackingController _trackingController;

    public GetChestLogsResponseHandler(TrackingController trackingController) : base((int) OperationCodes.GetChestLogs)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(GetChestLogsResponse value)
    {
        try
        {
            var count = Math.Min(value.Timestamps.Count,
                Math.Min(value.PlayerNames.Count, Math.Min(value.ItemIds.Count, value.Quantities.Count)));

            if (count <= 0)
            {
                Log.Information("[chest-log] GetChestLogs recibido pero sin filas parseables");
                return;
            }

            var items = new List<VaultContainerLogItem>(count);
            for (var i = 0; i < count; i++)
            {
                var quantity = value.Quantities[i];
                if (quantity <= 0) continue; // solo depositos

                var item = ItemController.GetItemByIndex(value.ItemIds[i]);
                var itemName = item?.UniqueName;
                if (string.IsNullOrWhiteSpace(itemName))
                {
                    continue;
                }

                DateTime ts;
                try
                {
                    ts = new DateTime(value.Timestamps[i]);
                }
                catch
                {
                    continue;
                }

                items.Add(new VaultContainerLogItem
                {
                    Timestamp = ts.Kind == DateTimeKind.Utc ? ts : DateTime.SpecifyKind(ts, DateTimeKind.Utc),
                    PlayerName = value.PlayerNames[i] ?? string.Empty,
                    LocalizedName = itemName,
                    Enchantment = i < value.Enchantments.Count ? value.Enchantments[i] : 0,
                    Quality = i < value.Qualities.Count ? value.Qualities[i] : 0,
                    Quantity = quantity
                });
            }

            if (items.Count == 0)
            {
                Log.Information("[chest-log] GetChestLogs parseado sin deposits válidos (count={Count})", count);
                return;
            }

            var mainWindowViewModel = ServiceLocator.Resolve<MainWindowViewModel>();
            var added = mainWindowViewModel?.LoggingBindings?.AddVaultLogItemsFromNetwork(items) ?? 0;
            Log.Information("[chest-log] GetChestLogs auto-importado: rows={Rows} added={Added}", items.Count, added);
        }
        catch (Exception e)
        {
            Log.Error(e, "[chest-log] Error procesando GetChestLogs");
        }

        await Task.CompletedTask;
    }
}
