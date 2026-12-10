using StatisticsAnalysisTool.Models;
using System;

namespace StatisticsAnalysisTool.Common;

/// <summary>
/// Fuente unica de verdad para "este item es basura".
///
/// Antes de este tipo habia DOS definiciones distintas y incompatibles:
///   - ItemController.IsTrash(index): solo miraba que el UniqueName contenga "TRASH"
///     y ADEMAS daba true para cualquier indice desconocido (o sea, todo item que
///     no estuviera en items.json se clasificaba como basura y salia del registro).
///   - LoggingBindings.IsTrashItem(item): UniqueName con "TRASH" O ShopSubCategory1
///     igual a "trash".
///
/// Consecuencia: el registro de loot contaba como loot lo que la UI marcaba como
/// basura, y viceversa.
///
/// Regla nueva: lo desconocido NO es basura. Un item que no se puede resolver se
/// conserva en el registro y se contabiliza aparte, porque perder loot es peor que
/// registrar un item sin nombre.
/// </summary>
public static class ItemTrashClassifier
{
    public static bool IsTrash(Item item)
    {
        if (item is null)
        {
            return false;
        }

        if (item.UniqueName?.Contains("TRASH", StringComparison.OrdinalIgnoreCase) == true)
        {
            return true;
        }

        return string.Equals(item.FullItemInformation?.ShopSubCategory1, "trash", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsTrashByIndex(int index)
    {
        return IsTrash(ItemController.GetItemByIndex(index));
    }
}
