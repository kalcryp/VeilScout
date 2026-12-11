using Serilog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace VeilScout.Integration;

/// <summary>
/// Cliente singleton hacia wb-loot-api. Pensado para no bloquear ni romper el
/// flujo normal de la herramienta si la API no responde: cada llamada es
/// fire-and-forget desde el punto de vista del hook, con reintentos simples
/// en memoria (sin cola persistente en disco - si se pierde un reintento
/// porque se cerró el programa, se pierde, tal como se decidió).
/// </summary>
public sealed class WbLootApiClient
{
    private static readonly Lazy<WbLootApiClient> LazyInstance = new(() => new WbLootApiClient(WbLootApiConfig.LoadOrDefault()));
    public static WbLootApiClient Instance => LazyInstance.Value;

    private const int MaxAttempts = 3;
    private static readonly TimeSpan[] RetryDelays =
    {
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(3)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly WbLootApiConfig _config;
    private readonly ConcurrentDictionary<string, int> _successCounts = new();

    /// <summary>
    /// True si wb-loot-api.config.json se cargó bien (BaseUrl + ApiKey
    /// presentes). El apartado "Sesión de WB" lo usa para saber si tiene
    /// sentido intentar hablar con la API o si hay que avisarle al usuario
    /// que la integración está apagada. Ya no depende de ningún gremio.
    /// </summary>
    public bool IsEnabled => _config.Enabled;

    private WbLootApiClient(WbLootApiConfig config)
    {
        _config = config;

        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        if (_config.Enabled)
        {
            _httpClient.BaseAddress = new Uri(_config.BaseUrl.TrimEnd('/') + "/");
            // El nombre del header (x-guild-api-key) se mantiene tal cual para no
            // tener que tocar el middleware de wb-loot-api ni redeployar variables
            // de entorno en Render - lo que cambió es que ahora cualquier API key
            // válida autentica igual, sin importar a qué gremio pertenecía antes.
            _httpClient.DefaultRequestHeaders.Add("x-guild-api-key", _config.ApiKey);
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }
    }

    /// <summary>
    /// POST fire-and-forget. No hay que esperar el resultado desde los hooks:
    /// se dispara y el propio método maneja reintentos y logging de errores,
    /// para no introducir latencia en el hot path del parseo de paquetes.
    /// </summary>
    public void PostFireAndForget(string relativePath, object payload)
    {
        if (!_config.Enabled)
        {
            return;
        }

        _ = PostWithRetryAsync(relativePath, payload);
    }

    private async Task PostWithRetryAsync(string relativePath, object payload)
    {
        var json = JsonSerializer.Serialize(payload, payload.GetType());

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var response = await _httpClient.PostAsync(relativePath, content);

                if (response.IsSuccessStatusCode)
                {
                    // Antes un POST exitoso no dejaba rastro: era imposible saber
                    // si el loot se había mandado. Se loguea (throttled) para
                    // poder verificar el pipeline de punta a punta.
                    var okCount = _successCounts.AddOrUpdate(relativePath, 1, (_, current) => current + 1);
                    if (okCount <= 3 || okCount % 100 == 0)
                    {
                        Log.Information("[wb-loot-api] {Path} OK ({Status}) acumulados={Count}", relativePath, (int)response.StatusCode, okCount);
                    }

                    return;
                }

                // 4xx no se reintenta (error de datos/config, un reintento no lo va a arreglar).
                // 409 en /ingest/loot en particular significa "no hay sesión abierta": tampoco
                // tiene sentido reintentar, el capitán tiene que abrir sesión primero.
                if ((int)response.StatusCode is >= 400 and < 500)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    Log.Warning("[wb-loot-api] {Path} devolvió {Status}: {Body}", relativePath, response.StatusCode, body);
                    return;
                }

                Log.Warning("[wb-loot-api] {Path} devolvió {Status} (intento {Attempt}/{Max})", relativePath, response.StatusCode, attempt, MaxAttempts);
            }
            catch (Exception e)
            {
                Log.Warning(e, "[wb-loot-api] Fallo de red en {Path} (intento {Attempt}/{Max})", relativePath, attempt, MaxAttempts);
            }

            if (attempt < MaxAttempts)
            {
                await Task.Delay(RetryDelays[attempt - 1]);
            }
        }

        Log.Error("[wb-loot-api] Se agotaron los reintentos para {Path}. Este dato se pierde (sin cola persistente).", relativePath);
    }

    /// <summary>
    /// Despierta la API en segundo plano. Render free tier duerme la instancia y
    /// el primer request puede tardar >10 s (timeout del HttpClient), que es lo
    /// que hacía que "Nueva sesión" tardara ~17 s. Se llama al arrancar la app,
    /// así cuando el usuario aprieta el botón la API ya está despierta.
    /// </summary>
    public async Task WarmUpAsync()
    {
        if (!_config.Enabled)
        {
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var response = await _httpClient.GetAsync("api/sessions?status=open");
            Log.Information("[wb-loot-api] Warm-up {Status} en {Elapsed} ms", (int)response.StatusCode, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception e)
        {
            Log.Information("[wb-loot-api] Warm-up falló en {Elapsed} ms: {Message}", stopwatch.ElapsedMilliseconds, e.Message);
        }
    }

    /// <summary>
    /// GET /api/sessions?status=open. A diferencia de PostFireAndForget, esto
    /// SÍ hay que esperarlo: el apartado "Sesión de WB" lo usa tanto al
    /// arrancar la app (para no crear una sesión duplicada si ya había una
    /// abierta) como al apretar "Nueva sesión" (verificación explícita
    /// pedida por el usuario de que no haya una sesión activa).
    /// Devuelve null si no hay ninguna sesión abierta,
    /// si la integración está desactivada, o si falló la request.
    /// </summary>
    public async Task<WbSessionDto> GetOpenSessionAsync()
    {
        if (!_config.Enabled)
        {
            return null;
        }

        try
        {
            using var response = await _httpClient.GetAsync("api/sessions?status=open");

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                Log.Warning("[wb-loot-api] GET /api/sessions?status=open devolvió {Status}: {Body}", response.StatusCode, body);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var sessions = JsonSerializer.Deserialize<List<WbSessionDto>>(json, JsonOptions);

            // sessions.js las devuelve ordenadas por startedAt desc, así que la
            // primera es la más reciente abierta (en teoría solo debería haber una).
            return sessions?.FirstOrDefault();
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-loot-api] Fallo de red consultando la sesión de WB abierta");
            return null;
        }
    }

    /// <summary>
    /// POST /api/sessions. Crea una WbSession nueva.
    /// No verifica acá si ya hay una abierta - esa verificación la hace el
    /// llamador (GetOpenSessionAsync primero) para poder decidir qué mostrarle
    /// al usuario en cada caso (auto-inicio silencioso vs. botón "Nueva sesión").
    /// </summary>
    public async Task<WbSessionDto> CreateSessionAsync(string createdByDiscordId = null, string notes = null, string createdByCharacterName = null)
    {
        if (!_config.Enabled)
        {
            return null;
        }

        try
        {
            var payload = new CreateSessionRequestDto
            {
                CreatedByDiscordId = createdByDiscordId,
                CreatedByCharacterName = createdByCharacterName,
                Notes = notes
            };

            var json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync("api/sessions", content);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                Log.Warning("[wb-loot-api] POST /api/sessions devolvió {Status}: {Body}", response.StatusCode, body);
                return null;
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<WbSessionDto>(responseJson, JsonOptions);
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-loot-api] Fallo de red creando la sesión de WB");
            return null;
        }
    }

    /// <summary>
    /// PATCH /api/sessions/:id/close. A partir de este momento
    /// resolveOpenSession (routes/ingest.js) ya no encuentra sesión abierta
    /// para este gremio, así que el próximo pickup que llegue del hook de
    /// LootController devuelve 409 hasta que se abra una sesión nueva - todo
    /// el loot de la sesión que se está cerrando ya quedó guardado en Mongo
    /// en tiempo real por el hook, no hace falta ningún paso extra acá.
    /// </summary>
    public async Task<WbSessionDto> CloseSessionAsync(string sessionId, CloseSessionRequestDto request = null)
    {
        if (!_config.Enabled || string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        try
        {
            // Si viene request, se manda body para cerrar y generar/postear el
            // resumen en un solo paso (sendReview: true). Sin request mantiene
            // el comportamiento viejo de solo cerrar.
            using HttpContent content = request == null
                ? null
                : new StringContent(JsonSerializer.Serialize(request, JsonOptions), Encoding.UTF8, "application/json");

            using var response = await _httpClient.PatchAsync($"api/sessions/{sessionId}/close", content);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                Log.Warning("[wb-loot-api] PATCH /api/sessions/{Id}/close devolvió {Status}: {Body}", sessionId, response.StatusCode, body);
                return null;
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<WbSessionDto>(responseJson, JsonOptions);
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-loot-api] Fallo de red cerrando la sesión de WB {Id}", sessionId);
            return null;
        }
    }

    /// <summary>
    /// GET /api/sessions/:id/loot-entries. Trae todo el loot ya guardado para
    /// una sesión, de solo lectura - lo usa WbSessionViewModel para repoblar
    /// TopLooters/LootLoggerStats en memoria cuando la app se reabre sobre una
    /// sesión que ya tenía progreso (ver RehydrateFromSessionAsync en
    /// LootController). Nunca vuelve a mandar estos datos a la API.
    /// Devuelve lista vacía (nunca null) si falla o no hay nada, para que el
    /// llamador pueda iterar sin chequeos extra.
    /// </summary>
    public async Task<List<LootEntryDto>> GetSessionLootEntriesAsync(string sessionId)
    {
        if (!_config.Enabled || string.IsNullOrWhiteSpace(sessionId))
        {
            return [];
        }

        try
        {
            using var response = await _httpClient.GetAsync($"api/sessions/{sessionId}/loot-entries");

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                Log.Warning("[wb-loot-api] GET /api/sessions/{Id}/loot-entries devolvió {Status}: {Body}", sessionId, response.StatusCode, body);
                return [];
            }

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<List<LootEntryDto>>(json, JsonOptions) ?? [];
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-loot-api] Fallo de red trayendo el loot de la sesión {Id}", sessionId);
            return [];
        }
    }
}
