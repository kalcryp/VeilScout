using Serilog;
using StatisticsAnalysisTool.Common;
using System;
using System.IO;
using System.Text.Json;

namespace StatisticsAnalysisTool.Integration;

/// <summary>
/// Persiste en disco, en este mismo dispositivo, cuál es la WbSession activa
/// (o la última conocida). No guarda loot en sí - eso ya vive de forma
/// duradera en wb-loot-api/Mongo gracias al hook en tiempo real de
/// LootController.AddLootAsync - esto solo guarda el "puntero" (el sessionId
/// y sus datos) para que la app sepa, al reabrirse, si tiene que retomar y
/// rehidratar una sesión que había quedado abierta la vez anterior en vez de
/// mostrar todo en blanco.
///
/// Vive en AppDataPaths.RuntimeBaseDirectory, la misma carpeta persistente
/// donde ya se guardan Settings.json y los backups - sobrevive a cerrar la
/// app y a reinicios de Windows, pero es local a este dispositivo (no se
/// sincroniza entre PCs, cada uno tiene su propio archivo).
/// </summary>
public static class WbSessionLocalState
{
    private const string FileName = "wb-session-state.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static string FilePath => Path.Combine(AppDataPaths.RuntimeBaseDirectory, FileName);

    /// <summary>
    /// Guarda (o sobrescribe) la sesión activa/última conocida en este
    /// dispositivo. Pasar null borra el archivo (no queda ninguna sesión
    /// "recordada" localmente).
    /// </summary>
    public static void Save(WbSessionDto session)
    {
        if (session == null)
        {
            Clear();
            return;
        }

        try
        {
            AppDataPaths.EnsureBaseDirectory();
            var json = JsonSerializer.Serialize(session);
            File.WriteAllText(FilePath, json);
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] No se pudo guardar el estado local de la sesión de WB en {File}", FilePath);
        }
    }

    /// <summary>
    /// Lee la última sesión guardada localmente en este dispositivo. Devuelve
    /// null si nunca se guardó ninguna o si el archivo no se pudo leer.
    /// </summary>
    public static WbSessionDto Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<WbSessionDto>(json, JsonOptions);
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] No se pudo leer el estado local de la sesión de WB en {File}", FilePath);
            return null;
        }
    }

    public static void Clear()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] No se pudo borrar el estado local de la sesión de WB en {File}", FilePath);
        }
    }
}
