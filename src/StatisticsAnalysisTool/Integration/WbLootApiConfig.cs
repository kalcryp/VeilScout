using Serilog;
using System;
using System.IO;
using System.Text.Json;

namespace StatisticsAnalysisTool.Integration;

/// <summary>
/// Config del cliente HTTP hacia wb-loot-api. Se carga desde un archivo local
/// (wb-loot-api.config.json, junto al ejecutable) para no hardcodear la API key
/// en el binario.
///
/// Antes esto soportaba una lista de gremios ("Guilds" + "ActiveGuild") porque
/// cada gremio tenía su propia API key y el backend filtraba por gremio. Eso se
/// sacó a propósito: el backend ya no filtra por gremio (ver apiKeyAuth.js en
/// wb-loot-api), así que ya no hace falta que el archivo de config distinga
/// entre GUILD_A/GUILD_B ni que el usuario elija cuál le corresponde - alcanza
/// con UNA sola ApiKey (cualquiera de las que ya son válidas en el backend
/// sirve igual) y listo, un único wb-loot-api.config.json le sirve a
/// cualquier usuario sin importar de qué gremio sea. Lo único que sigue
/// importando es que el nombre de personaje quede bien trackeado en cada
/// LootEntry - eso ya lo maneja el hook de LootController, no esta config.
/// </summary>
public class WbLootApiConfig
{
    public string BaseUrl { get; set; }

    /// <summary>
    /// API key compartida para autenticarse contra wb-loot-api. Ya no está
    /// atada a un gremio en particular.
    /// </summary>
    public string ApiKey { get; set; }

    /// <summary>
    /// Si es false, los 3 hooks no hacen ninguna llamada de red. Sirve para
    /// desactivar la integración sin recompilar (ej. mientras se prueba localmente).
    /// </summary>
    public bool Enabled { get; set; }

    private static readonly string ConfigFileName = "wb-loot-api.config.json";

    public static WbLootApiConfig LoadOrDefault()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, ConfigFileName);

            if (!File.Exists(path))
            {
                Log.Warning("[wb-loot-api] No se encontró {File} junto al ejecutable. La integración queda desactivada.", ConfigFileName);
                return new WbLootApiConfig { Enabled = false };
            }

            var json = File.ReadAllText(path);
            var config = JsonSerializer.Deserialize<WbLootApiConfig>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (config == null || string.IsNullOrWhiteSpace(config.BaseUrl))
            {
                Log.Warning("[wb-loot-api] {File} existe pero le falta BaseUrl. La integración queda desactivada.", ConfigFileName);
                return new WbLootApiConfig { Enabled = false };
            }

            if (string.IsNullOrWhiteSpace(config.ApiKey))
            {
                Log.Warning("[wb-loot-api] {File} existe pero le falta ApiKey. La integración queda desactivada.", ConfigFileName);
                return new WbLootApiConfig { Enabled = false };
            }

            return config;
        }
        catch (Exception e)
        {
            Log.Error(e, "[wb-loot-api] Error leyendo {File}. La integración queda desactivada.", ConfigFileName);
            return new WbLootApiConfig { Enabled = false };
        }
    }
}
