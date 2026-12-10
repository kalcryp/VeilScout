using Serilog;
using StatisticsAnalysisTool.Common;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace StatisticsAnalysisTool.StorageHistory;

/// <summary>
/// Persiste en disco, en este mismo dispositivo, las aperturas del baúl de
/// gremio capturadas por red. Sin esto, si la app se reinicia a mitad de una
/// sesión de WB, el contador vuelve a cero y "Terminar sesión" se bloquea aunque
/// el usuario ya haya abierto el baúl.
///
/// Vive en AppDataPaths.RuntimeBaseDirectory, al lado de wb-session-state.json,
/// así sobrevive a cerrar la app y a reinicios de Windows, pero es local a este
/// dispositivo. El filtro por ventana UTC (inicio de sesión -> ahora) sigue
/// aplicándose al leer: capturas viejas de sesiones anteriores no habilitan una
/// sesión nueva.
/// </summary>
public static class VaultCaptureLocalState
{
    private const string FileName = "wb-guild-vault-captures.json";

    private static string FilePath => Path.Combine(AppDataPaths.RuntimeBaseDirectory, FileName);

    /// <summary>
    /// Lee las capturas guardadas localmente. Devuelve lista vacía si nunca se
    /// guardó ninguna o si el archivo no se pudo leer.
    /// </summary>
    public static IReadOnlyList<DateTime> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return Array.Empty<DateTime>();
            }

            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<List<DateTime>>(json) ?? new List<DateTime>();
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] No se pudo leer el registro local de baúles de gremio en {File}", FilePath);
            return Array.Empty<DateTime>();
        }
    }

    /// <summary>
    /// Guarda (o sobrescribe) las capturas actuales.
    /// </summary>
    public static void Save(IReadOnlyList<DateTime> capturesUtc)
    {
        try
        {
            AppDataPaths.EnsureBaseDirectory();
            var json = JsonSerializer.Serialize(capturesUtc ?? Array.Empty<DateTime>());
            File.WriteAllText(FilePath, json);
        }
        catch (Exception e)
        {
            Log.Warning(e, "[wb-session] No se pudo guardar el registro local de baúles de gremio en {File}", FilePath);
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
            Log.Warning(e, "[wb-session] No se pudo borrar el registro local de baúles de gremio en {File}", FilePath);
        }
    }
}
