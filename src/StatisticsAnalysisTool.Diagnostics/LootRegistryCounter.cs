namespace StatisticsAnalysisTool.Diagnostics;

public enum LootRegistryCounter
{
    /// <summary>Eventos de loot recibidos del servidor.</summary>
    LootEventsReceived = 0,
    /// <summary>Entradas que llegaron al registro (tabla, stats y export).</summary>
    LootEventsRecorded = 1,
    /// <summary>Descartadas por el filtro de duplicados.</summary>
    LootDroppedAsDuplicate = 2,
    /// <summary>Descartadas por ser basura.</summary>
    LootDroppedAsTrash = 3,
    /// <summary>Descartadas por no poder resolver el item.</summary>
    LootDroppedAsUnknownItem = 4,
    /// <summary>Descartadas porque el cuerpo del loot no estaba identificado.</summary>
    LootDroppedAsUnresolvedBody = 5,
    /// <summary>Descartadas por item o parametros nulos.</summary>
    LootDroppedAsNullItem = 6,
    /// <summary>Descartadas por el filtro "solo loot de party".</summary>
    LootDroppedByPartyFilter = 7,
    /// <summary>Descartadas por el filtro "no trackear loot de mobs".</summary>
    LootDroppedByMobFilter = 8,
    /// <summary>Pickups encolados que se resolvieron despues.</summary>
    PendingLootResolved = 9,
    /// <summary>Pickups encolados que vencieron sin resolverse.</summary>
    PendingLootExpired = 10,
    /// <summary>Paquetes UDP recibidos del proveedor de captura.</summary>
    PacketsReceived = 11,
    /// <summary>Paquetes que llegaron fragmentados.</summary>
    PacketsFragmented = 12,
    /// <summary>Paquetes reensamblados con exito.</summary>
    PacketsReassembled = 13,
    /// <summary>Errores de parseo del stream Photon.</summary>
    PhotonParseErrors = 14,
    /// <summary>Paquetes segmentados de Photon que quedaron incompletos.</summary>
    PhotonSegmentsIncomplete = 15,
    /// <summary>Descartadas porque el gremio local no es el permitido para WB.</summary>
    LootDroppedByGuildRestriction = 16
}
