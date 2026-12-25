using Serilog;
using VeilScout.Common;
using VeilScout.EventLogging;
using VeilScout.Network.Manager;
using VeilScout.Network.Operations.Responses;
using VeilScout.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace VeilScout.Network.Handler;

public class GetChestLogsResponseHandler : ResponsePacketHandler<GetChestLogsResponse>
{
    private readonly TrackingController _trackingController;

    public GetChestLogsResponseHandler(TrackingController trackingController) : base((int) OperationCodes.GetChestLogs)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(GetChestLogsResponse value)
    {
        ChestLogCaptureStats stats = null;
        try
        {
            stats = ServiceLocator.Resolve<MainWindowViewModel>()?.LoggingBindings?.ChestLogCaptureStats;
            var count = Math.Min(value.Timestamps.Count,
                Math.Min(value.PlayerNames.Count, Math.Min(value.ItemIds.Count, value.Quantities.Count)));

            if (count <= 0)
            {
                stats?.RecordResponse(0, 0, 0, 0, 0, 0, 0);
                Log.Warning("[chest-log] GetChestLogs recibido pero sin filas parseables (ts={Ts} names={Names} items={Items} qty={Qty})",
                    value.Timestamps.Count, value.PlayerNames.Count, value.ItemIds.Count, value.Quantities.Count);
                return;
            }

            var items = new List<VaultContainerLogItem>(count);
            var skippedWithdrawals = 0;
            var skippedUnknownItems = 0;
            var skippedBadTimestamp = 0;
            for (var i = 0; i < count; i++)
            {
                var quantity = value.Quantities[i];
                if (quantity <= 0)
                {
                    skippedWithdrawals++;
                    continue; // solo depositos
                }

                var item = ItemController.GetItemByIndex(value.ItemIds[i]);
                var itemName = item?.UniqueName;
                if (string.IsNullOrWhiteSpace(itemName))
                {
                    skippedUnknownItems++;
                    continue;
                }

                DateTime ts;
                try
                {
                    ts = new DateTime(value.Timestamps[i]);
                }
                catch
                {
                    skippedBadTimestamp++;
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
                stats?.RecordResponse(count, 0, skippedWithdrawals, skippedUnknownItems, skippedBadTimestamp, 0, 0);
                Log.Warning("[chest-log] GetChestLogs parseado sin deposits válidos (count={Count} withdrawals={Withdrawals} unknownItems={Unknown} badTs={BadTs})",
                    count, skippedWithdrawals, skippedUnknownItems, skippedBadTimestamp);
                return;
            }

            var mainWindowViewModel = ServiceLocator.Resolve<MainWindowViewModel>();
            var added = mainWindowViewModel?.LoggingBindings?.AddVaultLogItemsFromNetwork(items) ?? 0;
            stats?.RecordResponse(count, items.Count, skippedWithdrawals, skippedUnknownItems, skippedBadTimestamp,
                added, Math.Max(0, items.Count - added));
            Log.Information("[chest-log] GetChestLogs auto-importado: rows={Rows} added={Added} withdrawals={Withdrawals} unknownItems={Unknown} badTs={BadTs}",
                items.Count, added, skippedWithdrawals, skippedUnknownItems, skippedBadTimestamp);

            if (skippedUnknownItems > 0 || skippedBadTimestamp > 0)
            {
                Log.Warning("[chest-log] Captura de cofre parcial: unknownItems={Unknown} badTs={BadTs} (comparación puede quedar incompleta)",
                    skippedUnknownItems, skippedBadTimestamp);
            }
        }
        catch (Exception e)
        {
            stats?.RecordError();
            Log.Error(e, "[chest-log] Error procesando GetChestLogs");
        }

        await Task.CompletedTask;
    }
}
