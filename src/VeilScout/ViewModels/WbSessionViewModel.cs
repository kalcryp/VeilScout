using Serilog;
using VeilScout.Common;
using VeilScout.Diagnostics;
using VeilScout.Integration;
using VeilScout.Models;
using VeilScout.Network.Manager;
using VeilScout.Updater;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace VeilScout.ViewModels;

/// <summary>
/// ViewModel del apartado "Sesión de WB". No maneja loot en sí (eso lo sigue
/// haciendo LoggingControl/LootController como siempre) - esto solo
/// administra el ciclo de vida de la WbSession contra wb-loot-api:
///
///   - InitializeAsync() se llama una sola vez, desde App.xaml.cs.OnStartup,
///     para garantizar que cada vez que se abre la app ya exista una sesión
///     de WB creada en la base de datos (retoma la abierta si ya había una,
///     o crea una nueva si no).
///   - NewSessionCommand: botón "Nueva sesión", con la verificación explícita
///     pedida por el usuario de que no haya ya una sesión activa antes de crear otra.
///   - EndSessionCommand: botón "Terminar sesión". No hace falta "guardar" el
///     loot acá: el hook de LootController.AddLootAsync ya lo va mandando a
///     wb-loot-api en tiempo real durante toda la sesión (POST /api/ingest/loot),
///     identificado por sessionId del lado del servidor (resolveOpenSession).
///     Cerrar la sesión solo marca el corte para que el próximo pickup ya no
///     se le siga sumando a esta sesión.
///
/// Además, cada vez que CurrentSession cambia se persiste en este mismo
/// dispositivo (WbSessionLocalState, un archivo local - no borra nada de
/// wb-loot-api). Si al reabrir la app la sesión guardada localmente sigue
/// abierta del lado del servidor, se trae de vuelta todo el Loot(WB) ya
/// ingestado para esa sesión y se repuebla el progreso local (TopLooters,
/// estadísticas) para que no se vea "en blanco" después de cerrar y volver a
/// abrir la app sin haber terminado la sesión.
/// </summary>
public class WbSessionViewModel : BaseViewModel
{
    private WbSessionDto _currentSession;
    private bool _isBusy;
    private string _statusMessage;

    public WbSessionDto CurrentSession
    {
        get => _currentSession;
        private set
        {
            _currentSession = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSessionActive));
            OnPropertyChanged(nameof(SessionStatusText));
            OnPropertyChanged(nameof(SessionIdText));
            OnPropertyChanged(nameof(SessionStartedAtText));
            OnPropertyChanged(nameof(SessionEndedAtText));
            OnPropertyChanged(nameof(EndedAtVisibility));
        }
    }

    public bool IsSessionActive => CurrentSession is { Status: "open" };

    public string SessionStatusText => CurrentSession?.Status switch
    {
        "open" => "Activa",
        "closed" => "Terminada",
        "split_paid" => "Split pagado",
        _ => "Sin sesión"
    };

    public string SessionIdText => CurrentSession?.Id ?? "-";

    public string SessionStartedAtText => CurrentSession?.StartedAt is { } startedAt
        ? startedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss")
        : "-";

    public string SessionEndedAtText => CurrentSession?.EndedAt is { } endedAt
        ? endedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss")
        : "-";

    public Visibility EndedAtVisibility => CurrentSession != null && !IsSessionActive ? Visibility.Visible : Visibility.Collapsed;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BusyVisibility));
        }
    }

    public Visibility BusyVisibility => IsBusy ? Visibility.Visible : Visibility.Collapsed;

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            _statusMessage = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gremio del personaje trackeado, o null si todavía no se resolvió (la app
    /// puede arrancar con el personaje ya en juego y entonces nunca llega el
    /// JoinResponse que completa LocalUserData).
    /// </summary>
    private static string GetTrackedGuildName()
    {
        if (!ServiceLocator.IsServiceInDictionary<TrackingController>())
        {
            return null;
        }

        return ServiceLocator.Resolve<TrackingController>().EntityController.LocalUserData.GuildName;
    }

    /// <summary>
    /// Auto-abre/retoma sesión WB cuando se detecta un personaje válido.
    /// "Válido" = nombre conocido y gremio permitido (True Gentleman).
    /// No crea si ya hay sesión activa, hay actualización pendiente, falta config,
    /// o el personaje/gremio no es válido. Seguro para llamar múltiples veces.
    /// </summary>
    public async Task TryAutoEnsureSessionForValidCharacterAsync(string username, string guildName)
    {
        if (IsBusy || IsSessionActive) return;
        if (AutoUpdateController.IsUpdateAvailable) return;
        if (!WbLootApiClient.Instance.IsEnabled) return;
        if (string.IsNullOrWhiteSpace(username)) return;
        if (!WbGuildRestriction.IsAllowedGuild(guildName)) return;

        var localSession = WbSessionLocalState.Load();
        if (localSession is { Status: "open" })
        {
            if (CurrentSession == null) CurrentSession = localSession;
            return;
        }

        IsBusy = true;
        try
        {
            if (CurrentSession is { Status: "open" }) return;

            var openSession = await WbLootApiClient.Instance.GetOpenSessionAsync();
            if (openSession != null)
            {
                CurrentSession = openSession;
                WbSessionLocalState.Save(openSession);
                StatusMessage = "Se retomó la sesión de WB activa.";
                Log.Information("[wb-session] Retomada sesión abierta {SessionId} al detectar personaje válido {User}", openSession.Id, username);
                await RehydrateLootAsync(openSession);
                return;
            }

            WbSessionLocalState.Clear();
            var created = await WbLootApiClient.Instance.CreateSessionAsync(createdByCharacterName: username);
            if (created != null)
            {
                CurrentSession = created;
                WbSessionLocalState.Save(created);
                StatusMessage = "Se inició una nueva sesión de WB automáticamente.";
                Log.Information("[wb-session] Nueva sesión creada automáticamente al detectar personaje válido {SessionId} user={User} guild={Guild}", created.Id, username, guildName);
            }
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] Auto-inicio al detectar personaje válido falló para {User}/{Guild}", username, guildName);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Se llama una única vez al abrir la app (App.xaml.cs.OnStartup). Si la
    /// integración está desactivada (falta wb-loot-api.config.json) no hace
    /// nada más que avisarlo. Si ya había una sesión abierta para este gremio
    /// (por ejemplo la app se cerró sin apretar "Terminar sesión" la vez
    /// anterior) la retoma en vez de crear una duplicada, y además trae de
    /// vuelta todo el Loot(WB) ya guardado de esa sesión para repoblar el
    /// progreso local (TopLooters, estadísticas).
    /// </summary>
    public async Task InitializeAsync()
    {
        if (AutoUpdateController.IsUpdateAvailable)
        {
            StatusMessage = "Actualización requerida. Instala la nueva versión para usar sesiones WB y loot logger.";
            Log.Information("[wb-session] Auto-inicio omitido: actualización pendiente.");
            return;
        }

        if (!WbLootApiClient.Instance.IsEnabled)
        {
            StatusMessage = "La integración con wb-loot-api está desactivada (falta wb-loot-api.config.json junto al ejecutable).";
            Log.Warning("[wb-session] Integración desactivada, no se auto-inicia ninguna sesión de WB.");
            return;
        }

        // Despierta la API (Render free tier) mientras el usuario sigue entrando al
        // juego: así "Nueva sesión" no paga el cold start del primer request.
        _ = WbLootApiClient.Instance.WarmUpAsync();

        // Puntero local: si la app se cerró sin terminar la sesión, mostrarla en la
        // UI aunque el gremio todavía no esté resuelto (arranque con el personaje ya
        // en juego). Evita crear una sesión duplicada sin darse cuenta.
        var localSession = WbSessionLocalState.Load();
        if (localSession is { Status: "open" } && CurrentSession == null)
        {
            CurrentSession = localSession;
        }

        // Solo se bloquea cuando el gremio SE CONOCE y no es el permitido. Al
        // arrancar la app suele ser desconocido (el personaje ya estaba en juego
        // y no llega JoinResponse), y bloquear ahí dejaba el auto-inicio sin
        // efecto. El backend igual ancla todo al gremio de la API key.
        var trackedGuild = GetTrackedGuildName();
        if (WbGuildRestriction.IsBlockedGuild(trackedGuild))
        {
            StatusMessage = $"Sesión/Loot WB deshabilitado: el personaje trackeado no pertenece al gremio {WbGuildRestriction.AllowedGuildName}.";
            Log.Information("[wb-session] Auto-inicio omitido: gremio detectado '{TrackedGuild}' no permitido (permitido='{AllowedGuild}')",
                trackedGuild, WbGuildRestriction.AllowedGuildName);
            return;
        }

        IsBusy = true;
        try
        {
            var openSession = await WbLootApiClient.Instance.GetOpenSessionAsync();
            if (openSession != null)
            {
                CurrentSession = openSession;
                WbSessionLocalState.Save(openSession);
                StatusMessage = "Se retomó la sesión de WB que ya estaba abierta.";
                Log.Information("[wb-session] Retomada sesión abierta {SessionId} al iniciar la app", openSession.Id);

                // Había una sesión abierta del lado del servidor: puede tener loot
                // ya cargado (de esta u otra corrida de la app) que en memoria acá
                // arranca en blanco. Lo traemos de vuelta para no mostrar el
                // progreso "perdido".
                await RehydrateLootAsync(openSession);
                return;
            }

            // No hay ninguna sesión abierta del lado del servidor. Si local
            // todavía teníamos guardada una (por ejemplo se cerró justo cuando se
            // estaba por terminar), ya no sirve - la limpiamos para no arrastrar
            // un puntero muerto.
            WbSessionLocalState.Clear();

            var localName = ServiceLocator.Resolve<TrackingController>()?.EntityController?.LocalUserData?.Username;
            var created = await WbLootApiClient.Instance.CreateSessionAsync(createdByCharacterName: localName);
            if (created != null)
            {
                CurrentSession = created;
                WbSessionLocalState.Save(created);
                StatusMessage = "Se inició una nueva sesión de WB automáticamente.";
                Log.Information("[wb-session] Nueva sesión creada al iniciar la app {SessionId}", created.Id);
            }
            else
            {
                StatusMessage = "No se pudo crear la sesión de WB al iniciar la app. Revisá la conexión con wb-loot-api.";
                Log.Warning("[wb-session] Falló la creación automática de sesión al iniciar la app.");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Trae de wb-loot-api todo el Loot(WB) ya ingestado para la sesión y lo
    /// vuelca en LootController para que TopLooters/estadísticas reflejen el
    /// progreso real, no solo lo que se loguee de acá en adelante.
    /// </summary>
    private static async Task RehydrateLootAsync(WbSessionDto session)
    {
        try
        {
            var entries = await WbLootApiClient.Instance.GetSessionLootEntriesAsync(session.Id);
            if (entries.Count == 0)
            {
                return;
            }

            if (!ServiceLocator.IsServiceInDictionary<TrackingController>())
            {
                Log.Warning("[wb-session] No se pudo rehidratar el loot: TrackingController todavía no está registrado.");
                return;
            }

            var trackingController = ServiceLocator.Resolve<TrackingController>();
            await trackingController.LootController.RehydrateFromSessionAsync(entries);
            Log.Information("[wb-session] Rehidratados {Count} registros de loot de la sesión {SessionId}", entries.Count, session.Id);
        }
        catch (Exception e)
        {
            Log.Error(e, "[wb-session] Error rehidratando el loot de la sesión {SessionId}", session.Id);
        }
    }

    private async void NewSession(object obj)
    {
        if (IsBusy)
        {
            return;
        }

        if (AutoUpdateController.IsUpdateAvailable)
        {
            StatusMessage = "Actualización requerida. Instala la nueva versión para crear/usar sesiones WB.";
            return;
        }

        if (!WbLootApiClient.Instance.IsEnabled)
        {
            StatusMessage = "La integración con wb-loot-api está desactivada (falta wb-loot-api.config.json junto al ejecutable).";
            return;
        }

        var trackedGuild = GetTrackedGuildName();
        if (WbGuildRestriction.IsBlockedGuild(trackedGuild))
        {
            StatusMessage = $"No se puede crear sesión: el personaje trackeado no pertenece al gremio {WbGuildRestriction.AllowedGuildName}.";
            Log.Information("[wb-session] Creación manual bloqueada: gremio detectado '{TrackedGuild}' no permitido (permitido='{AllowedGuild}')",
                trackedGuild, WbGuildRestriction.AllowedGuildName);
            return;
        }

        IsBusy = true;
        try
        {
            // Camino rápido: si esta instalación ya sabe de una sesión abierta
            // (la creó o la retomó antes), no se consulta al servidor antes de
            // crear. Ese GET previo pagaba el cold start de Render free tier
            // (hasta 10 s de timeout) y era la causa de que el botón tardara
            // ~17 s. Solo se consulta al servidor cuando localmente no hay
            // ninguna, para no duplicar una sesión creada desde otra PC/Discord.
            if (CurrentSession is { Status: "open" })
            {
                StatusMessage = "Ya hay una sesión de WB activa. Terminala antes de abrir una nueva.";
                return;
            }

            var localSession = WbSessionLocalState.Load();
            if (localSession is { Status: "open" })
            {
                CurrentSession = localSession;
                StatusMessage = "Ya hay una sesión de WB activa. Terminala antes de abrir una nueva.";
                Log.Information("[wb-session] Creación evitada: ya había una sesión local abierta {SessionId}", localSession.Id);
                return;
            }

            var openSession = await WbLootApiClient.Instance.GetOpenSessionAsync();
            if (openSession != null)
            {
                CurrentSession = openSession;
                WbSessionLocalState.Save(openSession);
                StatusMessage = "Ya hay una sesión de WB activa. Terminala antes de abrir una nueva.";
                return;
            }

            var localName = ServiceLocator.Resolve<TrackingController>()?.EntityController?.LocalUserData?.Username;
            var created = await WbLootApiClient.Instance.CreateSessionAsync(createdByCharacterName: localName);
            if (created != null)
            {
                CurrentSession = created;
                WbSessionLocalState.Save(created);
                StatusMessage = "Nueva sesión de WB creada.";
                Log.Information("[wb-session] Nueva sesión creada manualmente {SessionId}", created.Id);
            }
            else
            {
                StatusMessage = "No se pudo crear la sesión de WB. Revisá la conexión con wb-loot-api.";
            }
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
            StatusMessage = "Ocurrió un error inesperado creando la sesión.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async void EndSession(object obj)
    {
        if (IsBusy)
        {
            return;
        }

        if (CurrentSession is not { Status: "open" })
        {
            StatusMessage = "No hay ninguna sesión de WB activa para terminar.";
            return;
        }

        var startedAtUtc = CurrentSession.StartedAt is { } startedAt ? ToUtc(startedAt) : DateTime.UtcNow;
        var nowUtc = DateTime.UtcNow;
        var vaultCaptureCount = 0;
        var treasureCount = 0;
        try
        {
            var trackingController = ServiceLocator.Resolve<TrackingController>();
            vaultCaptureCount = trackingController?.VaultController?.CountGuildVaultCapturesInWindow(startedAtUtc, nowUtc) ?? 0;
            treasureCount = trackingController?.TreasureController?.CountTreasuresOpenedInWindow(startedAtUtc, nowUtc) ?? 0;
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] No se pudo validar registros de cofre antes de terminar sesion");
        }

        Log.Information("[wb-session] Validación de cierre: ventana UTC {FromUtc:O} -> {ToUtc:O}; registros de baúl de gremio={VaultCount}; cofres de loot={TreasureCount}",
            startedAtUtc, nowUtc, vaultCaptureCount, treasureCount);

        if (vaultCaptureCount < 1)
        {
            StatusMessage = "No se puede terminar la sesión: no se detectó ningún registro del baúl de gremio en la ventana UTC de la sesión.";
            System.Windows.MessageBox.Show(
                "No se detectó ningún registro de cofre (baúl de gremio) durante la sesión WB.\n\n" +
                $"Ventana validada (UTC): {startedAtUtc:yyyy-MM-dd HH:mm:ss} -> {nowUtc:yyyy-MM-dd HH:mm:ss}.\n" +
                "Abre el baúl/cofre del banco de gremio para que la aplicación lo capture automáticamente y luego intenta terminar la sesión.",
                "WB Loot - Terminar sesión",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        System.Windows.MessageBox.Show(
            $"Se detectaron {vaultCaptureCount} registro(s) de cofre (baúl de gremio) en la ventana UTC de la sesión. Se procederá a terminar la sesión.",
            "WB Loot - Terminar sesión",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);

        var closeRequest = BuildCloseRequest(startedAtUtc);
        Log.Information("[wb-session] Review de cierre: participantes={Participants}; lootEntries={LootEntries}",
            closeRequest.Participants.Count, closeRequest.LootEntries.Count);

        IsBusy = true;
        try
        {
            var closed = await WbLootApiClient.Instance.CloseSessionAsync(CurrentSession.Id, closeRequest);
            if (closed != null)
            {
                CurrentSession = closed;
                // Ya no queda nada "abierto" que retomar en el próximo arranque.
                WbSessionLocalState.Clear();

                if (closed.KeptPending == true)
                {
                    StatusMessage = "Sesión terminada. Resumen enviado, pero no había depósitos del cofre: queda pendiente de revisión.";
                    System.Windows.MessageBox.Show(
                        "El resumen se envió a Discord, pero no se detectaron depósitos del cofre en la ventana de la sesión.\n\n" +
                        "La sesión NO se borró: queda pendiente para que un administrador la revise.",
                        "WB Loot - Terminar sesión",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Warning);
                }
                else if (closed.Posted == true || closed.ReviewPosted == true)
                {
                    StatusMessage = "Sesión terminada y resumen enviado a Discord.";
                    System.Windows.MessageBox.Show(
                        "Sesión terminada y resumen enviado a Discord.",
                        "WB Loot - Terminar sesión",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Information);
                }
                else if (!string.IsNullOrWhiteSpace(closed.ReviewError))
                {
                    StatusMessage = $"Sesión terminada, pero el resumen no se pudo enviar: {closed.ReviewError}";
                    System.Windows.MessageBox.Show(
                        $"La sesión se terminó, pero el resumen no se pudo enviar a Discord:\n{closed.ReviewError}",
                        "WB Loot - Terminar sesión",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Warning);
                }
                else
                {
                    StatusMessage = "Sesión terminada.";
                }

                Log.Information("[wb-session] Sesión cerrada {SessionId}; posted={Posted}; reviewPosted={ReviewPosted}; keptPending={KeptPending}; error={Error}",
                    closed.Id, closed.Posted, closed.ReviewPosted, closed.KeptPending, closed.ReviewError);
            }
            else
            {
                StatusMessage = "No se pudo terminar la sesión. Revisá la conexión con wb-loot-api.";
            }
        }
        catch (Exception e)
        {
            DebugConsole.WriteError(MethodBase.GetCurrentMethod()?.DeclaringType, e);
            Log.Error(e, "{message}", MethodBase.GetCurrentMethod()?.DeclaringType);
            StatusMessage = "Ocurrió un error inesperado terminando la sesión.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private ICommand _newSessionCommand;
    public ICommand NewSessionCommand => _newSessionCommand ??= new CommandHandler(NewSession, true);

    private ICommand _endSessionCommand;
    public ICommand EndSessionCommand => _endSessionCommand ??= new CommandHandler(EndSession, true);

    /// <summary>
    /// Arma el body del cierre con sendReview: true, los nombres de la party y
    /// el loot local dentro de la ventana UTC de la sesión. Si algo falla
    /// armando el payload, se cierra igual sin review: el cierre no se bloquea
    /// por un problema de datos locales.
    /// </summary>
    private static CloseSessionRequestDto BuildCloseRequest(DateTime startedAtUtc)
    {
        var request = new CloseSessionRequestDto { SendReview = true };
        // Ahora se toma al armar el body: la ventana de loot es hasta "ahora",
        // no hasta el instante con el que se empezó la validación (el modal puede
        // haber retrasado el cierre unos segundos).
        var nowUtc = DateTime.UtcNow;
        MainWindowViewModel mainWindowViewModel = null;
        try
        {
            var trackingController = ServiceLocator.Resolve<TrackingController>();
            mainWindowViewModel = ServiceLocator.Resolve<MainWindowViewModel>();
            var partyNames = mainWindowViewModel?.PartyBindings?.Party?.Select(x => x.Username)
                             ?? Enumerable.Empty<string>();
            var localPlayerName = trackingController?.EntityController?.LocalUserData?.Username;
            request.Participants = WbReviewPayloadBuilder.BuildParticipants(partyNames, localPlayerName);
            request.CreatedByCharacterName = localPlayerName;

            var snapshot = trackingController?.LootController?.GetLootLoggerSnapshot()
                           ?? Array.Empty<LootLoggerObject>();
            request.LootEntries = WbReviewPayloadBuilder.BuildLootEntries(snapshot, startedAtUtc, nowUtc);

            // Local-first: los deposits salen del chest log cargado en la app
            // (VaultLogItems). Se filtran por ventana UTC de la sesion y se mandan
            // en el body para que el server compare sin releer DB.
            var vaultLogItems = mainWindowViewModel?.LoggingBindings?.VaultLogItems;
            if (vaultLogItems != null)
            {
                foreach (var log in vaultLogItems)
                {
                    if (log == null || log.Quantity <= 0 || string.IsNullOrWhiteSpace(log.PlayerName) || string.IsNullOrWhiteSpace(log.LocalizedName))
                    {
                        continue;
                    }

                    var ts = log.Timestamp.Kind == DateTimeKind.Utc
                        ? log.Timestamp
                        : log.Timestamp.Kind == DateTimeKind.Local
                            ? log.Timestamp.ToUniversalTime()
                            : DateTime.SpecifyKind(log.Timestamp, DateTimeKind.Utc);

                    if (ts < startedAtUtc || ts > nowUtc)
                    {
                        continue;
                    }

                    request.Deposits.Add(new Integration.ReviewDepositEntryDto
                    {
                        PlayerName = log.PlayerName,
                        ItemName = log.LocalizedName,
                        Enchantment = log.Enchantment,
                        Quality = log.Quality,
                        Quantity = log.Quantity,
                        UtcPickupTime = ts.ToString("O", CultureInfo.InvariantCulture)
                    });
                }
            }
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] No se pudo armar el resumen de cierre; se cierra sin review");
            request.Participants = new List<string>();
            request.LootEntries = new List<ReviewLootEntryDto>();
        }

        request.CaptureDiag = mainWindowViewModel?.LoggingBindings?.BuildCaptureDiagnostics(
            request.LootEntries.Count, request.Participants.Count, request.Deposits.Count);

        return request;
    }

    /// <summary>
    /// Normaliza a UTC un instante que viene de la sesión. wb-loot-api devuelve
    /// StartedAt como JSON sin sufijo de zona, por lo que System.Text.Json lo
    /// deserializa con Kind=Unspecified: hay que asumir que ya es UTC para no
    /// correr la ventana de comparación al huso local.
    /// </summary>
    private static DateTime ToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
