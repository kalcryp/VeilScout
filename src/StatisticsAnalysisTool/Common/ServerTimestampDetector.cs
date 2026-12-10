using System.Collections.Generic;

namespace StatisticsAnalysisTool.Common;

/// <summary>
/// Detecta el timestamp de servidor dentro de los parametros de un evento Photon.
///
/// El timestamp de servidor es un tick monotono de ~6.3e17 (verificado en las
/// trazas del repo). Los demas valores del evento de loot (ObjectId, ItemIndex,
/// Quantity) son chicos, asi que un long por encima de 1e15 es el timestamp.
///
/// NO es un epoch unix: sirve para ORDENAR, no para construir una DateTime.
/// </summary>
public static class ServerTimestampDetector
{
    public const long MinimumPlausibleServerTimestamp = 1_000_000_000_000_000L;

    /// <summary>
    /// Devuelve el timestamp de servidor y la clave en la que se encontro, o
    /// (null, null) si el evento no lo trae.
    /// </summary>
    public static (long? Timestamp, byte? Key) Detect(IReadOnlyDictionary<byte, object> parameters)
    {
        if (parameters is null)
        {
            return (null, null);
        }

        long? best = null;
        byte? bestKey = null;

        foreach (var key in parameters.Keys)
        {
            var value = parameters[key];
            long? candidate = value switch
            {
                long l => l,
                int i => i,
                _ => null
            };

            if (candidate is null || candidate.Value < MinimumPlausibleServerTimestamp)
            {
                continue;
            }

            // Si hay mas de un candidato, se queda con el mas bajo.
            if (best is null || candidate.Value < best.Value)
            {
                best = candidate;
                bestKey = key;
            }
        }

        return (best, bestKey);
    }
}
