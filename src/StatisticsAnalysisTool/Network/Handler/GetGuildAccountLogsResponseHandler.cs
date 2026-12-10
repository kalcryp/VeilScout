using Serilog;
using StatisticsAnalysisTool.Integration;
using StatisticsAnalysisTool.Network.Manager;
using StatisticsAnalysisTool.Network.Operations.Responses;
using System;
using System.Threading.Tasks;

namespace StatisticsAnalysisTool.Network.Handler;

public class GetGuildAccountLogsResponseHandler : ResponsePacketHandler<GetGuildAccountLogsResponse>
{
    // Tab 2 = Siphoned Energy, confirmado en GuildController.AddSiphonedEnergyEntries
    // ("// Siphoned Energy tab is 2") de la herramienta original. El TabId de la
    // plata/donaciones del banco de gremio no está confirmado - hay que verlo
    // empíricamente (pedir el log de esa pestaña en el juego y anotar qué TabId
    // llega acá). Hasta entonces, cualquier tab que no sea 2 se manda como "unknown"
    // y se puede reclasificar después directamente en MongoDB si hace falta.
    private const int SiphonedEnergyTabId = 2;

    private readonly TrackingController _trackingController;

    public GetGuildAccountLogsResponseHandler(TrackingController trackingController) : base((int) OperationCodes.GetGuildAccountLogs)
    {
        _trackingController = trackingController;
    }

    protected override async Task OnActionAsync(GetGuildAccountLogsResponse value)
    {
        _trackingController.GuildController.AddSiphonedEnergyEntries(value.Usernames, value.Quantities, value.Timestamps);
        SendGuildAccountLogsToWbLootApi(value);
        await Task.CompletedTask;
    }

    private void SendGuildAccountLogsToWbLootApi(GetGuildAccountLogsResponse value)
    {
        try
        {
            var tabId = _trackingController.GuildController.CurrentTabId;
            var logType = tabId == SiphonedEnergyTabId ? "energy" : "unknown";

            var count = Math.Min(value.Usernames.Count, Math.Min(value.Quantities.Count, value.Timestamps.Count));
            for (var i = 0; i < count; i++)
            {
                WbLootApiClient.Instance.PostFireAndForget("api/ingest/guild-account-log", new GuildAccountLogIngestDto
                {
                    PlayerName = value.Usernames[i],
                    Quantity = value.Quantities[i].IntegerValue,
                    LogType = logType,
                    Timestamp = new DateTime(value.Timestamps[i]).ToString("O")
                });
            }
        }
        catch (Exception e)
        {
            Log.Error(e, "[wb-loot-api] Error armando el payload de guild account log");
        }
    }
}