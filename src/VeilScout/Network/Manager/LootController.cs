using Serilog;
using VeilScout.Cluster;
using VeilScout.Common;
using VeilScout.Diagnostics;
using VeilScout.Enumerations;
using VeilScout.EventLogging;
using VeilScout.EventLogging.Notification;
using VeilScout.Integration;
using VeilScout.Localization;
using VeilScout.Models;
using VeilScout.Models.NetworkModel;
using VeilScout.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace VeilScout.Network.Manager;

public class LootController : ILootController
{
    private readonly TrackingController _trackingController;
    private readonly MainWindowViewModel _mainWindowViewModel;
    private readonly List<LootLoggerObject> _lootLoggerObjects = [];

    // Lista SIN lﾃｭmite, exclusiva para exportar CSV/JSON. La de arriba (_lootLoggerObjects)
    // se recorta a MaxLoot entradas para que la tabla en pantalla no se cuelgue en sesiones
    // largas de farmeo - pero esa misma lista era tambiﾃｩn la fuente de la exportaciﾃｳn, asﾃｭ
    // que despuﾃｩs de superar MaxLoot el CSV/JSON quedaba incompleto (perdﾃｭa las entradas mﾃ｡s
    // viejas de la sesiﾃｳn). Esta lista aparte se llena en paralelo y nunca se recorta.
    private readonly List<LootLoggerObject> _lootLoggerObjectsForExport = [];

    // La lista de export se llena desde el hilo de red y se lee desde la UI
    // (export CSV/JSON y ahora el cierre de sesiﾃｳn). Sin lock, un snapshot
    // podﾃｭa caer justo mientras se agregaba una entrada y tirar
    // "Collection was modified" o leer una lista a medio actualizar.
    private readonly object _exportLock = new();
    private ItemContainerObject _currentItemContainer;
    private readonly DiscoveredLootStore _discoveredLoot = new();
    private readonly PendingLocalLootQueue _pendingLocalLoot = new(TimeSpan.FromSeconds(30));
    private readonly LootDeduplicationWindow _lootDeduplicationWindow = new();
    private readonly LootDeduplicationWindow _groupedLootDeduplicationWindow = new();

    private const int MaxLoot = 5000;

    public LootController(TrackingController trackingController, MainWindowViewModel mainWindowViewModel)
    {
        _trackingController = trackingController;
        _mainWindowViewModel = mainWindowViewModel;

        // Debug loot injection disabled: it polluted real WB reports with fake DebugLooter* rows.
        // #if DEBUG
        // _ = AddTestLootNotificationsAsync(20);
        // #endif
    }

    public void RegisterEvents()
    {
        OnAddLoot += AddTopLooter;
    }

    public void UnregisterEvents()
    {
        OnAddLoot -= AddTopLooter;
    }

    public event Action<string, int> OnAddLoot;

    #region Loot comparator

    public async Task AddLootedItemAsync(Loot loot)
    {
        if (loot == null || loot.IsSilver)
        {
            return;
        }

        if (!IsTrackedGuildAllowedForWbLoot())
        {
            return;
        }

        if (_mainWindowViewModel.LoggingBindings.IsTrackingPartyLootOnly
            && _trackingController.EntityController.HasKnownPartyMembers()
            && !_trackingController.EntityController.IsEntityInParty(loot.LootedByName)
            && !_trackingController.EntityController.IsEntityInParty(loot.LootedFromName))
        {
            return;
        }

        if (!_mainWindowViewModel.LoggingBindings.IsTrackingMobLoot && loot.LootedFromName.ToUpper().Equals("MOB"))
        {
            return;
        }

        if (_groupedLootDeduplicationWindow.IsDuplicate(loot))
        {
            _groupedLootDeduplicationWindow.Record(loot);
            return;
        }

        _groupedLootDeduplicationWindow.Record(loot);

        var lootedByUser = _trackingController.EntityController.GetEntity(loot.LootedByName);
        var lootedFromUser = _trackingController.EntityController.GetEntity(loot.LootedFromName);

        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            var player =
                _mainWindowViewModel.LoggingBindings.LootingPlayers.FirstOrDefault(x =>
                    x.PlayerName == loot.LootedByName);
            if (player is not null)
            {
                UpdateLootingPlayerAffiliations(player, lootedByUser?.Value);
                player.AddLootedItem(new LootedItem()
                {
                    ItemIndex = loot.ItemIndex,
                    Quantity = loot.Quantity,
                    LootedByName = loot.LootedByName,
                    LootedFromName = loot.LootedFromName,
                    LootedFromGuild = lootedFromUser?.Value?.Guild,
                    IsTrash = loot.IsTrash
                });
            }
            else
            {
                _mainWindowViewModel.LoggingBindings.LootingPlayers.Add(new LootingPlayer()
                {
                    PlayerName = loot.LootedByName,
                    PlayerGuild = lootedByUser?.Value?.Guild,
                    PlayerAlliance = lootedByUser?.Value?.Alliance,
                    LootedItems = new ObservableCollection<LootedItem>()
                    {
                        new()
                        {
                            ItemIndex = loot.ItemIndex,
                            Quantity = loot.Quantity,
                            LootedByName = loot.LootedByName,
                            LootedFromName = loot.LootedFromName,
                            LootedFromGuild = lootedFromUser?.Value?.Guild,
                            IsTrash = loot.IsTrash
                        }
                    }
                });
            }

            _mainWindowViewModel.LoggingBindings.RefreshLootComparatorLogCounts();
        });
    }

    #endregion

    private string _lastWbGuildGateLog;
    private int _wbLootQueuedLogged;

    private bool IsTrackedGuildAllowedForWbLoot()
    {
        var guild = _trackingController?.EntityController?.LocalUserData?.GuildName;
        var guildText = string.IsNullOrWhiteSpace(guild) ? "<sin resolver>" : guild;
        var blocked = Integration.WbGuildRestriction.IsBlockedGuild(guild);

        // Se loguea solo cuando cambia el estado (no por cada loot): sirve para
        // distinguir "no llegaron eventos" de "el filtro de gremio los descartﾃｳ".
        var logKey = $"{guildText}|blocked={blocked}";
        if (logKey != _lastWbGuildGateLog)
        {
            _lastWbGuildGateLog = logKey;
            Log.Information("[loot] Gremio local para WB: '{Guild}' | bloqueado={Blocked} | gremio permitido='{AllowedGuild}'",
                guildText, blocked, Integration.WbGuildRestriction.AllowedGuildName);
        }

        return !blocked;
    }

    public async Task AddLootAsync(Loot loot)
    {
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);

        if (loot == null)
        {
            LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsNullItem);
            return;
        }

        // Registro de loot WB solo para el gremio permitido.
        if (!IsTrackedGuildAllowedForWbLoot())
        {
            LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedByGuildRestriction);
            return;
        }

        // Hook wb-loot-api: se manda TODO (incluida plata suelta e ﾃｭtems trash) antes
        // de cualquier filtro de la herramienta original. El filtro de negocio real
        // (entryType === "item" && isTrash === false) se aplica en wb-loot-api, no acﾃ｡,
        // para no duplicar reglas de negocio en dos lenguajes.
        SendLootToWbLootApi(loot);

        var queued = System.Threading.Interlocked.Increment(ref _wbLootQueuedLogged);
        if (queued <= 3 || queued % 100 == 0)
        {
            Log.Information("[loot] Enviado a wb-loot-api ({Count}): {Looter} <- {LootedFrom} item={ItemIndex} qty={Quantity} silver={IsSilver}",
                queued, loot.LootedByName, loot.LootedFromName, loot.ItemIndex, loot.Quantity, loot.IsSilver);
        }

        if (loot.IsSilver || loot.IsTrash)
        {
            LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsTrash);
            return;
        }

        if (_mainWindowViewModel.LoggingBindings.IsTrackingPartyLootOnly
            && _trackingController.EntityController.HasKnownPartyMembers()
            && !_trackingController.EntityController.IsEntityInParty(loot.LootedByName)
            && !_trackingController.EntityController.IsEntityInParty(loot.LootedFromName))
        {
            LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedByPartyFilter);
            return;
        }

        if (!_mainWindowViewModel.LoggingBindings.IsTrackingMobLoot && loot.LootedFromName.ToUpper().Equals("MOB"))
        {
            LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedByMobFilter);
            return;
        }

        if (_lootDeduplicationWindow.IsDuplicate(loot))
        {
            // La ventana ya vio esta entrada: no se agrega al registro.
            // Igual se registra el candidato para mantener la ventana completa.
            LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsDuplicate);
            _lootDeduplicationWindow.Record(loot);
            return;
        }

        _lootDeduplicationWindow.Record(loot);

        var item = ItemController.GetItemByIndex(loot.ItemIndex);
        if (item == null) { LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsUnknownItem); }
        var lootedByUser = _trackingController.EntityController.GetEntity(loot.LootedByName);
        var lootedFromUser = _trackingController.EntityController.GetEntity(loot.LootedFromName);
        var clusterName = ClusterController.GetCurrentClusterDisplayName();
        var uniqueItemName = item?.UniqueName ?? $"UNKNOWN_ITEM_{loot.ItemIndex}";

        var notification = SetNotificationAsync(loot.LootedByName, loot.LootedFromName, lootedByUser?.Value?.Guild, lootedFromUser?.Value?.Guild, item, loot.Quantity);
        notification.SetClusterName(clusterName);
        await _trackingController.AddNotificationAsync(notification);

        var lootLoggerObject = new LootLoggerObject
        {
            LootedFromName = loot.LootedFromName,
            LootedFromGuild = lootedFromUser?.Value?.Guild,
            LootedFromAlliance = lootedFromUser?.Value?.Alliance,
            LootedByName = loot.LootedByName,
            LootedByGuild = lootedByUser?.Value?.Guild,
            LootedByAlliance = lootedByUser?.Value?.Alliance,
            Quantity = loot.Quantity,
            ItemId = item?.Index ?? loot.ItemIndex,
            UniqueItemName = uniqueItemName,
            AverageEstMarketValue = item?.AverageEstMarketValue ?? 0,
            ClusterName = clusterName,
            ServerTimestampInternal = loot.ServerTimestampInternal
        };
        lock (_exportLock)
        {
            _lootLoggerObjects.Add(lootLoggerObject);
            _lootLoggerObjectsForExport.Add(lootLoggerObject);
        }

        _mainWindowViewModel.LoggingBindings.LootLoggerStats.RecordLoot(loot, item);

        OnAddLoot?.Invoke(loot.LootedByName, loot.Quantity);
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsRecorded);

        await RemoveLootIfMoreThanLimitAsync(MaxLoot);
    }

    private static void SendLootToWbLootApi(Loot loot)
    {
        try
        {
            var item = loot.IsSilver ? null : ItemController.GetItemByIndex(loot.ItemIndex);

            WbLootApiClient.Instance.PostFireAndForget("api/ingest/loot", new LootIngestDto
            {
                EntryType = loot.IsSilver ? "silver" : "item",
                ItemIndex = loot.IsSilver ? null : loot.ItemIndex,
                ItemName = item?.UniqueName,
                Quantity = loot.Quantity,
                LootedByName = loot.LootedByName,
                LootedFromName = loot.LootedFromName,
                // No resolvemos el gremio del origen acﾃ｡ a propﾃｳsito: implicarﾃｭa duplicar el
                // lookup de EntityController para trash/plata tambiﾃｩn, y el campo es solo
                // informativo (no lo usa el cﾃ｡lculo del split). Si hace falta mﾃ｡s adelante,
                // se puede mover este hook despuﾃｩs de la resoluciﾃｳn de entidades.
                LootedFromGuild = null,
                IsTrash = loot.IsTrash,
                UtcPickupTime = loot.UtcPickupTime.ToString("O")
            });
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(typeof(LootController), e);
            Log.Error(e, "[wb-loot-api] Error armando el payload de loot");
        }
    }

    private async Task RemoveLootIfMoreThanLimitAsync(int limit)
    {
        try
        {
            var numberOfItemsToBeDeleted = _lootLoggerObjects.Count - limit;
            if (numberOfItemsToBeDeleted <= 0)
            {
                return;
            }

            List<LootLoggerObject> itemsToBeRemoved;
            lock (_exportLock)
            {
                itemsToBeRemoved = _lootLoggerObjects.OrderBy(loot => loot?.UtcPickupTime).Take(numberOfItemsToBeDeleted).ToList();
            }

            foreach (var item in itemsToBeRemoved)
            {
                _lootLoggerObjects.Remove(item);
            }
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
        }
    }

    public void ClearLootLogger()
    {
        lock (_exportLock)
        {
            _lootLoggerObjects.Clear();
            _lootLoggerObjectsForExport.Clear();
        }

        _lootDeduplicationWindow.Clear();
        _groupedLootDeduplicationWindow.Clear();
        Application.Current.Dispatcher.Invoke(() =>
        {
            _mainWindowViewModel?.LoggingBindings?.TopLooters?.Clear();
            _mainWindowViewModel?.LoggingBindings?.LootLoggerStats?.Reset();
        });
    }

    public async Task AddKillDeathAsync(string died, string diedPlayerGuild, string killedBy, string killedByGuild, string clusterName)
    {
        var lootLoggerObject = new LootLoggerObject
        {
            Died = died,
            DiedPlayerGuild = diedPlayerGuild,
            KilledBy = killedBy,
            KilledByGuild = killedByGuild,
            ClusterName = clusterName
        };
        lock (_exportLock)
        {
            _lootLoggerObjects.Add(lootLoggerObject);
            _lootLoggerObjectsForExport.Add(lootLoggerObject);
        }

        _mainWindowViewModel.LoggingBindings.LootLoggerStats.RecordKillDeath(died, killedBy);

        await RemoveLootIfMoreThanLimitAsync(MaxLoot);
    }

    /// <summary>
    /// Copia segura de la lista de export, para leerla fuera del hilo de red
    /// (por ejemplo al cerrar la sesiﾃｳn y armar el review).
    /// </summary>
    public IReadOnlyList<LootLoggerObject> GetLootLoggerSnapshot()
    {
        lock (_exportLock)
        {
            return _lootLoggerObjectsForExport.ToArray();
        }
    }

    public string GetLootLoggerObjectsAsCsv()
    {
        try
        {
            const string csvHeader = "timestamp_utc;looted_by__alliance;looted_by__guild;looted_by__name;item_id;item_name;quantity;looted_from__alliance;looted_from__guild;looted_from__name;died;died_player_guild;killed_by;killed_by_guild;average_est_market_value;cluster\n";
            LootLoggerObject[] snapshot;
            lock (_exportLock)
            {
                snapshot = _lootLoggerObjectsForExport.ToArray();
            }

            return csvHeader + string.Join(Environment.NewLine, snapshot.Select(loot => loot.CsvOutput).ToArray());
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
            return string.Empty;
        }
    }

    public string GetLootLoggerObjectsAsJson()
    {
        try
        {
            LootLoggerObject[] snapshot;
            lock (_exportLock)
            {
                snapshot = _lootLoggerObjectsForExport.ToArray();
            }

            var export = new
            {
                schema_version = 3,
                exported_at_utc = DateTime.UtcNow,
                entries = snapshot.Select(loot => loot.JsonOutput).ToArray()
            };

            return JsonSerializer.Serialize(export, new JsonSerializerOptions
            {
                WriteIndented = true
            });
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
            return string.Empty;
        }
    }

    private static TrackingNotification SetNotificationAsync(string lootedByName, string lootedFromName, string lootedByGuild, string lootedFromGuild, Item item, int quantity)
    {
        return new TrackingNotification(DateTime.Now,
            new OtherGrabbedLootNotificationFragment(lootedByName, lootedFromName, lootedByGuild, lootedFromGuild, item, quantity), item.Index);
    }

    #region Loot tracking

    private readonly ObservableCollection<IdentifiedBody> _identifiedBodies = new();

    public struct IdentifiedBody
    {
        public long ObjectId { get; set; }
        public string Name { get; set; }
    }

    public void SetIdentifiedBody(long objectId, string lootBody)
    {
        if (!_identifiedBodies.Any(x => x.ObjectId == objectId))
        {
            _identifiedBodies.Add(new IdentifiedBody()
            {
                ObjectId = objectId,
                Name = lootBody
            });
        }

        var drained = _pendingLocalLoot.Drain(objectId);
        foreach (var pending in drained)
        {
            LootRegistryDiagnostics.Increment(LootRegistryCounter.PendingLootResolved);
            _ = AddLootAsync(new Loot
            {
                IsSilver = false,
                IsTrash = false,
                ItemIndex = pending.Item.ItemIndex,
                LootedByName = _trackingController?.EntityController?.LocalUserData?.Username,
                LootedFromName = MobController.IsMob(lootBody) ? LocalizationController.Translation("MOB") : lootBody,
                Quantity = pending.Item.Quantity
            });
        }
    }

    public void SetCurrentItemContainer(ItemContainerObject itemContainerObject)
    {
        _currentItemContainer = itemContainerObject;
    }

    public void AddDiscoveredItem(DiscoveredItem discoveredItem)
    {
        _discoveredLoot.TryAdd(discoveredItem);
    }

    public async Task AddNewLocalPlayerLootAsync(int containerSlot, Guid containerGuid, Guid userInteractGuid)
    {
        if (!TryGetLocalPlayerCurrentBodyLoot(containerGuid, userInteractGuid, out var identifiedBody))
        {
            // Todavia no se identifico el cuerpo: encolar pickup para no perderlo.
            var pendingObjectId = GetItemObjectIdFromContainer(containerSlot);
            if (pendingObjectId != 0 && _currentItemContainer?.ObjectId is { } bodyObjectId)
            {
                var pendingItem = _discoveredLoot.Find(pendingObjectId);
                if (pendingItem != null)
                {
                    _pendingLocalLoot.Enqueue(bodyObjectId, pendingItem, DateTime.UtcNow);
                    LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsUnresolvedBody);
                }
            }
            return;
        }

        if (string.IsNullOrEmpty(_trackingController?.EntityController?.LocalUserData?.Username) || string.IsNullOrEmpty(identifiedBody.Name))
        {
            return;
        }

        var itemObjectId = GetItemObjectIdFromContainer(containerSlot);
        var lootedItem = _discoveredLoot.Find(itemObjectId);

        if (lootedItem == null)
        {
            LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsUnknownItem);
            return;
        }

        await AddLootAsync(new Loot()
        {
            IsSilver = false,
            IsTrash = false,
            ItemIndex = lootedItem.ItemIndex,
            LootedByName = _trackingController?.EntityController?.LocalUserData?.Username,
            LootedFromName = MobController.IsMob(identifiedBody.Name) ? LocalizationController.Translation("MOB") : identifiedBody.Name,
            Quantity = lootedItem.Quantity,
        });
    }

    public async Task AddNewLocalPlayerLootAsync(IReadOnlyCollection<long> itemObjectIds, Guid containerGuid, Guid userInteractGuid)
    {
        if (itemObjectIds?.Count <= 0 || !TryGetLocalPlayerCurrentBodyLoot(containerGuid, userInteractGuid, out var identifiedBody))
        {
            return;
        }

        if (string.IsNullOrEmpty(_trackingController?.EntityController?.LocalUserData?.Username) || string.IsNullOrEmpty(identifiedBody.Name))
        {
            return;
        }

        var currentContainerItemIds = GetCurrentContainerItemObjectIds();
        foreach (var itemObjectId in itemObjectIds.Distinct())
        {
            if (!currentContainerItemIds.Contains(itemObjectId))
            {
                continue;
            }

            var lootedItem = _discoveredLoot.Find(itemObjectId);
            if (lootedItem == null)
            {
                continue;
            }

            await AddLootAsync(new Loot()
            {
                IsSilver = false,
                IsTrash = false,
                ItemIndex = lootedItem.ItemIndex,
                LootedByName = _trackingController?.EntityController?.LocalUserData?.Username,
                LootedFromName = MobController.IsMob(identifiedBody.Name) ? LocalizationController.Translation("MOB") : identifiedBody.Name,
                Quantity = lootedItem.Quantity,
            });
        }
    }

    private bool TryGetLocalPlayerCurrentBodyLoot(Guid containerGuid, Guid userInteractGuid, out IdentifiedBody identifiedBody)
    {
        identifiedBody = default;

        if (_trackingController.EntityController.LocalUserData.InteractGuid != userInteractGuid)
        {
            return false;
        }

        identifiedBody = _identifiedBodies.FirstOrDefault(x => x.ObjectId == _currentItemContainer?.ObjectId);
        if (_currentItemContainer?.ContainerGuid != containerGuid || _currentItemContainer?.ObjectId != identifiedBody.ObjectId)
        {
            return false;
        }

        return true;
    }

    private HashSet<long> GetCurrentContainerItemObjectIds()
    {
        if (_currentItemContainer?.SlotItemIds?.Count is null or <= 0)
        {
            return [];
        }

        return _currentItemContainer.SlotItemIds.ToHashSet();
    }

    private long GetItemObjectIdFromContainer(int containerSlot)
    {
        if (_currentItemContainer == null || _currentItemContainer?.SlotItemIds?.Count is null or <= 0 || _currentItemContainer?.SlotItemIds?.Count <= containerSlot)
        {
            return 0;
        }

        return _currentItemContainer!.SlotItemIds![containerSlot];
    }

    public void ResetLocalPlayerDiscoveredLoot()
    {
        _discoveredLoot.Clear();
    }

    public void ResetIdentifiedBodies()
    {
        _identifiedBodies.Clear();
    }

    public void ResetPendingLocalLoot()
    {
        _pendingLocalLoot.Clear();
    }

    public Item GetItemFromDiscoveredLoot(long objectId)
    {
        var item = _discoveredLoot.Find(objectId);
        return item?.ItemIndex > -1 ? ItemController.GetItemByIndex(item.ItemIndex) : null;
    }

    private static void UpdateLootingPlayerAffiliations(LootingPlayer lootingPlayer, PlayerGameObject playerGameObject)
    {
        if (lootingPlayer == null || playerGameObject == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(playerGameObject.Guild))
        {
            lootingPlayer.PlayerGuild = playerGameObject.Guild;
        }

        if (!string.IsNullOrWhiteSpace(playerGameObject.Alliance))
        {
            lootingPlayer.PlayerAlliance = playerGameObject.Alliance;
        }
    }

    #endregion

    #region Top looters

    private void AddTopLooter(string name, int quantity)
    {
        var looter = _mainWindowViewModel?.LoggingBindings?.TopLooters?.ToList().FirstOrDefault(x => string.Equals(x?.PlayerName, name, StringComparison.CurrentCultureIgnoreCase));
        if (looter != null)
        {
            looter.Quantity += quantity;
            looter.LootActions++;
            return;
        }

        Application.Current.Dispatcher.Invoke(() =>
        {
            _mainWindowViewModel?.LoggingBindings?.TopLooters?.Add(new TopLooterObject(name, quantity, 1));
        });
    }

    #endregion

    #region Session rehydration

    /// <summary>
    /// Repuebla TopLooters/LootLoggerStats/export en memoria a partir de loot
    /// que wb-loot-api ya tiene guardado de la sesiﾃｳn de WB actual. Se llama
    /// una ﾃｺnica vez al arrancar la app, cuando WbSessionViewModel detecta que
    /// se estﾃ｡ retomando una sesiﾃｳn de WB que ya venﾃｭa con progreso (por
    /// ejemplo si la app se cerrﾃｳ sin apretar "Terminar sesiﾃｳn"). A propﾃｳsito
    /// NO llama a SendLootToWbLootApi: estos ﾃｭtems ya estﾃ｡n en la base, volver
    /// a mandarlos los duplicarﾃｭa. Tampoco dispara notificaciones toast, para
    /// no spamear una por cada pickup histﾃｳrico al abrir la app.
    /// </summary>
    public async Task RehydrateFromSessionAsync(IEnumerable<LootEntryDto> entries)
    {
        if (entries == null)
        {
            return;
        }

        foreach (var entry in entries)
        {
            try
            {
                if (!string.Equals(entry.EntryType, "item", StringComparison.OrdinalIgnoreCase) || entry.IsTrash)
                {
                    // Misma regla de negocio que AddLootAsync: plata suelta y trash
                    // no suman a TopLooters/LootLoggerStats.
                    continue;
                }

                var item = ItemController.GetItemByUniqueName(entry.ItemName);
                if (item == null)
                {
                    Log.Warning("[wb-session] No se pudo resolver el ﾃｭtem {ItemName} al rehidratar la sesiﾃｳn, se omite", entry.ItemName);
                    continue;
                }

                var loot = new Loot
                {
                    ItemIndex = item.Index,
                    Quantity = entry.Quantity,
                    LootedFromName = entry.LootedFromName,
                    LootedByName = entry.LootedByName,
                    IsSilver = false,
                    IsTrash = false,
                    UtcPickupTime = entry.UtcPickupTime
                };

                var lootLoggerObject = new LootLoggerObject
                {
                    LootedFromName = entry.LootedFromName,
                    LootedFromGuild = entry.LootedFromGuild,
                    LootedByName = entry.LootedByName,
                    Quantity = entry.Quantity,
                    ItemId = item.Index,
                    UniqueItemName = item.UniqueName,
                    AverageEstMarketValue = item.AverageEstMarketValue,
                    UtcPickupTime = entry.UtcPickupTime
                };

                lock (_exportLock)
                {
                    _lootLoggerObjects.Add(lootLoggerObject);
                    _lootLoggerObjectsForExport.Add(lootLoggerObject);
                }

                _mainWindowViewModel.LoggingBindings.LootLoggerStats.RecordLoot(loot, item);
                OnAddLoot?.Invoke(entry.LootedByName, entry.Quantity);
            }
            catch (Exception e)
            {
                DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
                Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
            }
        }

        await RemoveLootIfMoreThanLimitAsync(MaxLoot);
    }

    #endregion

    #region Debug methods

    private static readonly Random Random = new(DateTime.Now.Millisecond);

    private async Task AddTestLootNotificationsAsync(int notificationCounter, int delay = 5000)
    {
        await Task.Delay(delay);
        var testPlayers = CreateTestLootPlayers();
        RegisterTestLootPlayers(testPlayers);

        for (var i = 0; i < notificationCounter; i++)
        {
            var randomItem = ItemController.GetItemByIndex(Random.Next(1, 7000));

            if (randomItem == null)
            {
                continue;
            }

            var lootedByPlayer = GetRandomTestLootPlayer(testPlayers);
            var lootedFromPlayer = GetRandomTestLootPlayer(testPlayers);
            await AddLootAsync(new Loot()
            {
                LootedFromName = lootedFromPlayer.Name,
                IsTrash = ItemController.IsTrash(randomItem.Index),
                ItemIndex = randomItem.Index,
                LootedByName = lootedByPlayer.Name,
                IsSilver = false,
                Quantity = Random.Next(1, 250)
            });

            lootedByPlayer = GetRandomTestLootPlayer(testPlayers);
            lootedFromPlayer = GetRandomTestLootPlayer(testPlayers);
            await AddLootedItemAsync(new Loot()
            {
                LootedFromName = lootedFromPlayer.Name,
                IsTrash = ItemController.IsTrash(randomItem.Index),
                ItemIndex = randomItem.Index,
                LootedByName = lootedByPlayer.Name,
                IsSilver = false,
                Quantity = Random.Next(1, 250)
            });
            await Task.Delay(100);
        }
    }

    private static IReadOnlyList<TestLootPlayer> CreateTestLootPlayers()
    {
        return
        [
            new TestLootPlayer("DebugLooterOne", "Crimson Market", "CM"),
            new TestLootPlayer("DebugLooterTwo", "Crimson Market", "CM"),
            new TestLootPlayer("DebugLooterThree", "Azure Vault", "AV"),
            new TestLootPlayer("DebugLooterFour", string.Empty, string.Empty),
            new TestLootPlayer("DebugLooterFive", "Iron Ledger", string.Empty),
            new TestLootPlayer("DebugLooterSix", string.Empty, string.Empty)
        ];
    }

    private void RegisterTestLootPlayers(IReadOnlyList<TestLootPlayer> testPlayers)
    {
        for (var i = 0; i < testPlayers.Count; i++)
        {
            var testPlayer = testPlayers[i];
            _trackingController.EntityController.AddEntity(new Entity
            {
                ObjectId = 900000 + i,
                UserGuid = Guid.NewGuid(),
                InteractGuid = Guid.NewGuid(),
                Name = testPlayer.Name,
                Guild = testPlayer.Guild,
                Alliance = testPlayer.Alliance,
                ObjectType = GameObjectType.Player,
                ObjectSubType = GameObjectSubType.Player
            });
        }
    }

    private static TestLootPlayer GetRandomTestLootPlayer(IReadOnlyList<TestLootPlayer> testPlayers)
    {
        return testPlayers[Random.Next(testPlayers.Count)];
    }

    private sealed class TestLootPlayer
    {
        public TestLootPlayer(string name, string guild, string alliance)
        {
            Name = name;
            Guild = guild;
            Alliance = alliance;
        }

        public string Name { get; }
        public string Guild { get; }
        public string Alliance { get; }
    }

    #endregion
}
