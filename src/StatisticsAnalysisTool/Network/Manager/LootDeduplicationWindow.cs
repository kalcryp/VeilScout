using StatisticsAnalysisTool.Models.NetworkModel;
using System;
using System.Collections.Generic;
using System.Threading;

namespace StatisticsAnalysisTool.Network.Manager;

/// <summary>
/// Ventana deslizante de deduplicacion para el registro de loot.
///
/// Reemplaza al predicado IsLastLootedItem de LootController, que comparaba
/// contra una unica entrada (la ultima procesada) y no comparaba LootedByName.
/// Eso hacia dos cosas a la vez:
///   - descartaba el loot de un segundo jugador que tomaba el mismo item del
///     mismo origen dentro de la ventana temporal, y
///   - dejaba pasar los duplicados reales que no eran la entrada inmediatamente
///     anterior.
///
/// Dos entradas se consideran la misma SOLO si coinciden item, cantidad, origen,
/// jugador Y momento (dentro de la tolerancia). Todo lo demas se registra.
///
/// Nota: el llamador es responsable de llamar Record() por cada candidato que
/// llega al registro, tanto si se acepto como si se descarto como duplicado.
/// Asi la ventana cubre toda la actividad reciente, no solo las entradas
/// aceptadas.
/// </summary>
public sealed class LootDeduplicationWindow
{
    public const double DefaultToleranceSeconds = 2d;

    private readonly double _toleranceSeconds;
    private readonly List<Loot> _entries = [];

    // La ventana se consulta y se muta desde los hilos de captura de red
    // (AlbionParser despacha con fire-and-forget, y hay un hilo por socket).
    private readonly Lock _sync = new();

    public LootDeduplicationWindow(double toleranceSeconds = DefaultToleranceSeconds)
    {
        _toleranceSeconds = toleranceSeconds;
    }

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>
    /// Devuelve true si el candidato ya fue visto dentro de la ventana temporal.
    /// </summary>
    public bool IsDuplicate(Loot candidate)
    {
        if (candidate is null)
        {
            return false;
        }

        lock (_sync)
        {
            foreach (var entry in _entries)
            {
                var secondsDifference = Math.Abs((entry.UtcPickupTime - candidate.UtcPickupTime).TotalSeconds);
                if (secondsDifference > _toleranceSeconds)
                {
                    continue;
                }

                if (IsSameEntry(entry, candidate))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Agrega el candidato a la ventana y expulsa las entradas vencidas.
    /// </summary>
    public void Record(Loot loot)
    {
        if (loot is null)
        {
            return;
        }

        lock (_sync)
        {
            _entries.Add(loot);
            PruneExpired(loot.UtcPickupTime);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _entries.Clear();
        }
    }

    private static bool IsSameEntry(Loot left, Loot right)
    {
        return left.ItemIndex == right.ItemIndex
               && left.Quantity == right.Quantity
               && string.Equals(left.LootedFromName, right.LootedFromName, StringComparison.Ordinal)
               && string.Equals(left.LootedByName, right.LootedByName, StringComparison.Ordinal);
    }

    private void PruneExpired(DateTime referenceUtc)
    {
        var cutoff = referenceUtc.AddSeconds(-_toleranceSeconds);
        var expiredCount = 0;

        while (expiredCount < _entries.Count && _entries[expiredCount].UtcPickupTime < cutoff)
        {
            expiredCount++;
        }

        if (expiredCount > 0)
        {
            _entries.RemoveRange(0, expiredCount);
        }
    }
}
