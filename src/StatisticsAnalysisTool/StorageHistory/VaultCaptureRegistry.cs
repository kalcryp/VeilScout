using System;
using System.Collections.Generic;
using System.Linq;

namespace StatisticsAnalysisTool.StorageHistory;

/// <summary>
/// Registro en memoria de las aperturas del baúl/cofre de gremio capturadas por
/// red (evento GuildVaultInfo). Se usa para validar que una sesión de WB tenga al
/// menos un registro de cofre antes de terminarla, sin obligar al usuario a pegar
/// el chest log a mano. Thread-safe porque los handlers de red corren en otro hilo.
/// </summary>
public sealed class VaultCaptureRegistry
{
    private const int MaxEntries = 256;
    private static readonly TimeSpan DefaultDedupeWindow = TimeSpan.FromSeconds(5);

    private readonly List<DateTime> _capturesUtc = new();
    private readonly object _lock = new();
    private readonly TimeSpan _dedupeWindow;

    public VaultCaptureRegistry(TimeSpan? dedupeWindow = null)
    {
        _dedupeWindow = dedupeWindow ?? DefaultDedupeWindow;
    }

    /// <summary>
    /// Registra una captura. Ignora repeticiones dentro de la ventana de
    /// deduplicación para no contar varias veces el mismo refresco del baúl.
    /// Devuelve <c>true</c> solo si la captura se agregó (para persistirla).
    /// </summary>
    public bool Register(DateTime utcNow)
    {
        lock (_lock)
        {
            if (_capturesUtc.Count > 0 && utcNow - _capturesUtc[^1] < _dedupeWindow)
            {
                return false;
            }

            _capturesUtc.Add(utcNow);

            if (_capturesUtc.Count > MaxEntries)
            {
                _capturesUtc.RemoveRange(0, _capturesUtc.Count - MaxEntries);
            }

            return true;
        }
    }

    /// <summary>
    /// Copia de las capturas actuales (UTC), ordenadas de más vieja a más nueva.
    /// Se usa para persistirlas en disco.
    /// </summary>
    public IReadOnlyList<DateTime> GetSnapshot()
    {
        lock (_lock)
        {
            return _capturesUtc.ToArray();
        }
    }

    /// <summary>
    /// Carga capturas previamente persistidas. Normaliza a UTC (el JSON las
    /// devuelve con Kind=Unspecified) y respeta el tope de entradas.
    /// </summary>
    public void Seed(IEnumerable<DateTime> capturesUtc)
    {
        if (capturesUtc == null)
        {
            return;
        }

        lock (_lock)
        {
            foreach (var capture in capturesUtc)
            {
                _capturesUtc.Add(ToUtc(capture));
            }

            _capturesUtc.Sort();

            if (_capturesUtc.Count > MaxEntries)
            {
                _capturesUtc.RemoveRange(0, _capturesUtc.Count - MaxEntries);
            }
        }
    }

    private static DateTime ToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    /// <summary>
    /// Cuenta las capturas dentro de la ventana UTC [fromUtc, toUtc].
    /// </summary>
    public int CountInWindow(DateTime fromUtc, DateTime toUtc)
    {
        if (fromUtc > toUtc)
        {
            return 0;
        }

        lock (_lock)
        {
            return _capturesUtc.Count(t => t >= fromUtc && t <= toUtc);
        }
    }
}
