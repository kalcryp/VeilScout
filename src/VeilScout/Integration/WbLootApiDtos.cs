using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace VeilScout.Integration;

/// <summary>
/// Payload para POST /api/ingest/loot. Se manda TODO lo que la herramienta ve
/// (ítems, trash, y plata suelta si algún día el juego la vuelve a exponer),
/// el filtro de negocio (entryType === "item" && isTrash === false) se aplica
/// del lado de wb-loot-api, no acá.
/// </summary>
public class LootIngestDto
{
    [JsonPropertyName("entryType")]
    public string EntryType { get; set; } // "item" | "silver"

    [JsonPropertyName("itemIndex")]
    public int? ItemIndex { get; set; }

    [JsonPropertyName("itemName")]
    public string ItemName { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("lootedByName")]
    public string LootedByName { get; set; }

    [JsonPropertyName("lootedFromName")]
    public string LootedFromName { get; set; }

    [JsonPropertyName("lootedFromGuild")]
    public string LootedFromGuild { get; set; }

    [JsonPropertyName("isTrash")]
    public bool IsTrash { get; set; }

    [JsonPropertyName("utcPickupTime")]
    public string UtcPickupTime { get; set; } // ISO 8601
}

/// <summary>
/// Payload para POST /api/ingest/guild-account-log.
/// </summary>
public class GuildAccountLogIngestDto
{
    [JsonPropertyName("playerName")]
    public string PlayerName { get; set; }

    [JsonPropertyName("quantity")]
    public long Quantity { get; set; }

    [JsonPropertyName("logType")]
    public string LogType { get; set; } // "silver" | "energy" | "unknown"

    [JsonPropertyName("timestamp")]
    public string Timestamp { get; set; } // ISO 8601
}

/// <summary>
/// Payload para POST /api/vault-log/import. El parseo lo hace wb-loot-api
/// (vaultLogParser.js ya probado) - acá solo mandamos el texto crudo pegado.
/// </summary>
public class VaultLogImportDto
{
    [JsonPropertyName("rawText")]
    public string RawText { get; set; }

    [JsonPropertyName("submittedByDiscordId")]
    public string SubmittedByDiscordId { get; set; }
}

/// <summary>
/// Representa una WbSession tal como la devuelve wb-loot-api
/// (POST /api/sessions, GET /api/sessions, PATCH /api/sessions/:id/close).
/// Todo el loot ingestado mientras esta sesión está "open" queda anclado a
/// ella automáticamente del lado de wb-loot-api (ver routes/ingest.js,
/// resolveOpenSession) - el fork no necesita mandar el sessionId en cada
/// pickup, solo asegurarse de que exista una sesión abierta.
/// </summary>
public class WbSessionDto
{
    [JsonPropertyName("_id")]
    public string Id { get; set; }

    [JsonPropertyName("guildId")]
    public string GuildId { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } // "open" | "closed" | "split_paid"

    [JsonPropertyName("startedAt")]
    public DateTime? StartedAt { get; set; }

    [JsonPropertyName("endedAt")]
    public DateTime? EndedAt { get; set; }

    [JsonPropertyName("createdByDiscordId")]
    public string CreatedByDiscordId { get; set; }

    [JsonPropertyName("notes")]
    public string Notes { get; set; }

    // Solo presentes en la respuesta de PATCH /close con sendReview: true.
    [JsonPropertyName("posted")]
    public bool? Posted { get; set; }

    [JsonPropertyName("reviewPosted")]
    public bool? ReviewPosted { get; set; }

    [JsonPropertyName("reviewError")]
    public string ReviewError { get; set; }

    [JsonPropertyName("keptPending")]
    public bool? KeptPending { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; }
}

/// <summary>
/// Body de PATCH /api/sessions/:id/close. Con SendReview=true wb-loot-api arma
/// el resumen, lo postea al webhook de Discord y limpia la sesión. El fork manda
/// su loot local (LootEntries) para no depender del fallback a LootEntry de
/// Mongo, los nombres de la party para acotar los depósitos del cofre, y los
/// deposits capturados localmente (Deposits) para que la comparación corra con
/// data local en vez de releer de la DB.
/// </summary>
public class CloseSessionRequestDto
{
    [JsonPropertyName("sendReview")]
    public bool SendReview { get; set; }

    [JsonPropertyName("participants")]
    public List<string> Participants { get; set; } = new();

    [JsonPropertyName("lootEntries")]
    public List<ReviewLootEntryDto> LootEntries { get; set; } = new();

    // Local-first: deposits del cofre capturados por el client (chest log) que
    // el server prefiere sobre la DB al comparar (misma logica que lootEntries).
    [JsonPropertyName("deposits")]
    public List<ReviewDepositEntryDto> Deposits { get; set; } = new();

    [JsonPropertyName("createdByCharacterName")]
    public string CreatedByCharacterName { get; set; }

    [JsonPropertyName("captureDiag")]
    public CaptureDiagnosticsDto CaptureDiag { get; set; }
}

/// <summary>
/// Diagnóstico de captura del cofre. Viaja en el body del cierre y el server
/// lo codifica de forma invisible en el reporte de Discord para poder auditar
/// capturas parciales sin pedir logs al usuario ni cambiar el reporte visible.
/// </summary>
public class CaptureDiagnosticsDto
{
    [JsonPropertyName("v")]
    public string AppVersion { get; set; }

    [JsonPropertyName("r")]
    public int Responses { get; set; }

    [JsonPropertyName("e")]
    public int EmptyResponses { get; set; }

    [JsonPropertyName("row")]
    public int RawRows { get; set; }

    [JsonPropertyName("dep")]
    public int DepositsBuilt { get; set; }

    [JsonPropertyName("add")]
    public int Added { get; set; }

    [JsonPropertyName("dup")]
    public int Duplicates { get; set; }

    [JsonPropertyName("wd")]
    public int Withdrawals { get; set; }

    [JsonPropertyName("unk")]
    public int UnknownItems { get; set; }

    [JsonPropertyName("bts")]
    public int BadTimestamps { get; set; }

    [JsonPropertyName("err")]
    public int HandlerErrors { get; set; }

    [JsonPropertyName("loot")]
    public int LootEntries { get; set; }

    [JsonPropertyName("part")]
    public int Participants { get; set; }

    [JsonPropertyName("cdep")]
    public int ClientDeposits { get; set; }
}

/// <summary>
/// Una entrada de depósito en el body del close (reporta/captura del cofre).
/// Contrato de wb-loot-api (normalizeBodyLootEntries sobre deposits): el
/// deposit debe traer playerName + itemName + quantity > 0 + timestamp dentro
/// de la ventana de la sesión.
/// </summary>
public class ReviewDepositEntryDto
{
    [JsonPropertyName("playerName")]
    public string PlayerName { get; set; }

    [JsonPropertyName("itemName")]
    public string ItemName { get; set; }

    [JsonPropertyName("enchantment")]
    public int Enchantment { get; set; }

    [JsonPropertyName("quality")]
    public int Quality { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("utcPickupTime")]
    public string UtcPickupTime { get; set; }
}

/// <summary>
/// Payload para POST /api/ingest/guild-vault-log con filas ya estructuradas.
/// Se usa para auto-enviar el chest log cargado en la app al server.
/// </summary>
public class GuildVaultLogIngestDto
{
    [JsonPropertyName("sessionId")]
    public string SessionId { get; set; }

    [JsonPropertyName("entries")]
    public List<GuildVaultLogEntryDto> Entries { get; set; } = new();
}

public class GuildVaultLogEntryDto
{
    [JsonPropertyName("playerName")]
    public string PlayerName { get; set; }

    [JsonPropertyName("itemName")]
    public string ItemName { get; set; }

    [JsonPropertyName("enchantment")]
    public int Enchantment { get; set; }

    [JsonPropertyName("quality")]
    public int Quality { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("timestamp")]
    public string Timestamp { get; set; }
}

/// <summary>
/// Una entrada de loot esperado en el body del close. Contrato de
/// normalizeBodyLootEntries (routes/sessions.js): entryType "item",
/// isTrash != true, quantity > 0 y utcPickupTime parseable dentro de la ventana.
/// </summary>
public class ReviewLootEntryDto
{
    [JsonPropertyName("entryType")]
    public string EntryType { get; set; } = "item";

    [JsonPropertyName("itemName")]
    public string ItemName { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("lootedByName")]
    public string LootedByName { get; set; }

    [JsonPropertyName("isTrash")]
    public bool IsTrash { get; set; }

    [JsonPropertyName("utcPickupTime")]
    public string UtcPickupTime { get; set; }
}

/// <summary>
/// Payload para POST /api/sessions. Ambos campos son opcionales del lado de
/// wb-loot-api - acá los mandamos vacíos cuando la sesión se abre sola al
/// iniciar la app (sin capitán identificado todavía).
/// </summary>
public class CreateSessionRequestDto
{
    [JsonPropertyName("createdByDiscordId")]
    public string CreatedByDiscordId { get; set; }

    [JsonPropertyName("createdByCharacterName")]
    public string CreatedByCharacterName { get; set; }

    [JsonPropertyName("notes")]
    public string Notes { get; set; }
}

/// <summary>
/// Un LootEntry crudo tal como lo devuelve GET /api/sessions/:id/loot-entries.
/// Se usa exclusivamente para rehidratar el progreso local (TopLooters,
/// LootLoggerStats) cuando la app se reabre sobre una sesión que ya tenía
/// loot cargado - es de solo lectura, nunca se vuelve a mandar a la API.
/// </summary>
public class LootEntryDto
{
    [JsonPropertyName("entryType")]
    public string EntryType { get; set; } // "item" | "silver"

    [JsonPropertyName("itemIndex")]
    public int? ItemIndex { get; set; }

    [JsonPropertyName("itemName")]
    public string ItemName { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("lootedByName")]
    public string LootedByName { get; set; }

    [JsonPropertyName("lootedFromName")]
    public string LootedFromName { get; set; }

    [JsonPropertyName("lootedFromGuild")]
    public string LootedFromGuild { get; set; }

    [JsonPropertyName("isTrash")]
    public bool IsTrash { get; set; }

    [JsonPropertyName("utcPickupTime")]
    public DateTime UtcPickupTime { get; set; }
}
