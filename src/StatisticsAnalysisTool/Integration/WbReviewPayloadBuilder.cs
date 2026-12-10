using StatisticsAnalysisTool.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace StatisticsAnalysisTool.Integration;

/// <summary>
/// Arma el body del cierre de sesión (PATCH /api/sessions/:id/close con
/// sendReview=true) desde el estado local del fork. Es lógica pura para poder
/// testearla sin tocar la UI ni la red.
/// </summary>
public static class WbReviewPayloadBuilder
{
    // LootController usa este prefijo cuando el ítem no existe en la base local
    // (patch day): el nombre real se desconoce y mandarlo como esperado haría
    // que el server lo marque siempre como faltante. Mejor omitirlo.
    private const string UnknownItemPrefix = "UNKNOWN_ITEM_";

    /// <summary>
    /// Toma el snapshot del loot local y devuelve solo lo que wb-loot-api acepta
    /// como loot esperado: ítems reales (no kill/death), cantidad positiva y
    /// dentro de la ventana UTC de la sesión. El server vuelve a filtrar por la
    /// ventana contra sus propios startedAt/endedAt.
    /// </summary>
    public static List<ReviewLootEntryDto> BuildLootEntries(
        IEnumerable<LootLoggerObject> lootLoggerObjects, DateTime fromUtc, DateTime toUtc)
    {
        if (lootLoggerObjects == null || toUtc < fromUtc)
        {
            return new List<ReviewLootEntryDto>();
        }

        return lootLoggerObjects
            .Where(x => x != null
                        && !string.IsNullOrWhiteSpace(x.UniqueItemName)
                        && !x.UniqueItemName.StartsWith(UnknownItemPrefix, StringComparison.Ordinal)
                        && x.Quantity > 0
                        && x.UtcPickupTime >= fromUtc
                        && x.UtcPickupTime <= toUtc)
            .Select(x => new ReviewLootEntryDto
            {
                EntryType = "item",
                ItemName = x.UniqueItemName,
                Quantity = x.Quantity,
                LootedByName = x.LootedByName,
                IsTrash = false,
                UtcPickupTime = x.UtcPickupTime.ToString("O", CultureInfo.InvariantCulture)
            })
            .ToList();
    }

    /// <summary>
    /// Nombres de la party + el PJ local, sin vacíos ni duplicados
    /// (case-insensitive). Si no hay ninguno, devuelve lista vacía: el server
    /// funciona igual y resuelve depósitos por sessionId.
    /// </summary>
    public static List<string> BuildParticipants(IEnumerable<string> partyNames, string localPlayerName)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in partyNames ?? Enumerable.Empty<string>())
        {
            Add(name);
        }

        Add(localPlayerName);
        return result;

        void Add(string name)
        {
            var trimmed = name?.Trim();
            if (string.IsNullOrEmpty(trimmed) || !seen.Add(trimmed))
            {
                return;
            }

            result.Add(trimmed);
        }
    }
}
