# Enviar resumen de WB al cerrar sesión + corregir TZ del vault log — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Al "Terminar sesión" el fork manda `sendReview: true` con `participants` y `lootEntries` en un solo `PATCH /close`, y el server parsea los timestamps del chest log como UTC para que la ventana `startedAt→endedAt` no se corra.

**Architecture:** El fork arma un payload desde su registro local de loot y el Party Builder, y lo manda en el body del close existente. El server ya soporta `sendReview`; solo se corrige el parser del vault log para interpretar fechas sin zona como UTC (igual que `parseValidDate`).

**Tech Stack:** C#/.NET 10 WPF (fork), Node.js/Express (server), NUnit + FluentAssertions (fork), `node:test` (server).

**Spec:** `D:\sat-fork\docs\superpowers\specs\2026-12-06-wb-review-on-close-design.md`

## Global Constraints

- `DISCORD_WEBHOOK_URL` nunca viaja al fork; solo el server postea.
- El cierre **no se bloquea** si Discord falla o no está configurado.
- El server, al postear OK y haber depósitos, borra sesión + loot + vault + guildaccountlog. No reintentar el close tras un éxito.
- Con `keptPending`, la sesión no se borra: el mensaje debe decirlo.
- Los timestamps del juego (Albion) son UTC aunque el texto pegado no traiga zona.
- No agregar endpoints nuevos ni cambiar el embed.
- No hay git en ninguno de los dos directorios: no hay pasos de commit.

## Review Focus

- Texto de fecha sin zona (`2026-08-13 20:30:00`) en un server con TZ distinta de UTC: debe quedar 20:30Z, no 23:30Z.
- Formato `dd/MM/yyyy` (locale español): debe parsear, no fallar ni invertir día/mes cuando el día es > 12.
- Registro local con entradas kill/death o cantidad 0: no deben entrar a `lootEntries`.
- Loot de antes/después de la ventana de sesión: no debe entrar.
- Webhook ausente/caído: la sesión debe quedar cerrada y la UI mostrar el error, sin excepción.

---

### Task 1: Parser del vault log en UTC (server)

**Files:**
- Modify: `D:\apiwb-main\src\services\vaultLogParser.js:45-51`
- Test: `D:\apiwb-main\test\vaultLogParser.test.js` (crear)

**Interfaces:**
- Consumes: nada.
- Produces: `parseVaultLogText(rawText) -> { items: Array<{ timestamp: Date, playerName, itemName, enchantment, quality, quantity }>, errors }` (sin cambios de forma; solo el valor de `timestamp`).

- [ ] **Step 1: Escribir el test que falla**

```js
const { test } = require('node:test');
const assert = require('node:assert');
const { parseVaultLogText } = require('../src/services/vaultLogParser');

function parseOne(dateStr) {
  const text = `${dateStr}\tPlayerOne\tT4_BAG\t0\t1\t1`;
  const { items, errors } = parseVaultLogText(text);
  assert.deepStrictEqual(errors, []);
  assert.strictEqual(items.length, 1);
  return items[0].timestamp;
}

test('fecha sin zona se interpreta como UTC', () => {
  assert.strictEqual(parseOne('2026-08-13 20:30:00').toISOString(), '2026-08-13T20:30:00.000Z');
});

test('MM/dd/yyyy sin zona se interpreta como UTC', () => {
  assert.strictEqual(parseOne('08/13/2026 20:30:00').toISOString(), '2026-08-13T20:30:00.000Z');
});

test('dd/MM/yyyy sin zona se interpreta como UTC', () => {
  assert.strictEqual(parseOne('13/08/2026 20:30:00').toISOString(), '2026-08-13T20:30:00.000Z');
});

test('dd.MM.yyyy sin zona se interpreta como UTC', () => {
  assert.strictEqual(parseOne('13.08.2026 20:30:00').toISOString(), '2026-08-13T20:30:00.000Z');
});

test('fecha con Z mantiene el instante', () => {
  assert.strictEqual(parseOne('2026-08-13T20:30:00Z').toISOString(), '2026-08-13T20:30:00.000Z');
});

test('fecha con offset respeta el offset', () => {
  assert.strictEqual(parseOne('2026-08-13T20:30:00-03:00').toISOString(), '2026-08-13T23:30:00.000Z');
});

test('fecha inválida se reporta como error', () => {
  const { items, errors } = parseVaultLogText('31/02/2026 10:00:00\tA\tT4_BAG\t0\t1\t1');
  assert.strictEqual(items.length, 0);
  assert.strictEqual(errors.length, 1);
});
```

- [ ] **Step 2: Correr el test y verlo fallar**

Run: `node --test test/vaultLogParser.test.js`
Expected: fallan los tests de fecha sin zona (diferencia de horas según TZ del host).

- [ ] **Step 3: Implementar `parseTimestamp` como UTC determinista**

En `src/services/vaultLogParser.js`, reemplazar `parseTimestamp` por:

```js
const ISO_WITH_ZONE = /[zZ]|[+-]\d{2}:?\d{2}$/;

function buildUtcDate(year, month, day, hour, minute, second) {
  const date = new Date(Date.UTC(year, month - 1, day, hour, minute, second));
  const valid =
    date.getUTCFullYear() === year &&
    date.getUTCMonth() === month - 1 &&
    date.getUTCDate() === day &&
    date.getUTCHours() === hour &&
    date.getUTCMinutes() === minute &&
    date.getUTCSeconds() === second;
  return valid ? date : null;
}

function parseTimestamp(value) {
  const text = String(value ?? '').trim();
  if (!text) return null;

  // Con zona explícita, JS ya resuelve el instante correcto.
  if (ISO_WITH_ZONE.test(text)) {
    const parsed = new Date(text);
    return Number.isNaN(parsed.getTime()) ? null : parsed;
  }

  // Albion muestra la hora del servidor (UTC) sin sufijo de zona.
  // No usar `new Date(text)` acá: lo interpretaría como hora local del server.
  let match = text.match(/^(\d{4})-(\d{1,2})-(\d{1,2})[ T](\d{1,2}):(\d{2})(?::(\d{2}))?$/);
  if (match) {
    return buildUtcDate(+match[1], +match[2], +match[3], +match[4], +match[5], +(match[6] ?? 0));
  }

  match = text.match(/^(\d{1,2})\/(\d{1,2})\/(\d{4})[ T](\d{1,2}):(\d{2})(?::(\d{2}))?$/);
  if (match) {
    const a = +match[1];
    const b = +match[2];
    // Mismo orden que el fork: MM/dd/yyyy primero; si el "mes" no existe, dd/MM/yyyy.
    const month = a <= 12 ? a : b;
    const day = a <= 12 ? b : a;
    return buildUtcDate(+match[3], month, day, +match[4], +match[5], +(match[6] ?? 0));
  }

  match = text.match(/^(\d{1,2})\.(\d{1,2})\.(\d{4})[ T](\d{1,2}):(\d{2})(?::(\d{2}))?$/);
  if (match) {
    return buildUtcDate(+match[3], +match[2], +match[1], +match[4], +match[5], +(match[6] ?? 0));
  }

  const fallback = new Date(text);
  return Number.isNaN(fallback.getTime()) ? null : fallback;
}
```

- [ ] **Step 4: Correr los tests con TZ no-UTC y verlos pasar**

Run: `$env:TZ='America/Argentina/Buenos_Aires'; node --test test/vaultLogParser.test.js; Remove-Item Env:TZ`
Expected: todos los tests PASS.

---

### Task 2: DTOs y builder del review (fork)

**Files:**
- Modify: `D:\sat-fork\src\StatisticsAnalysisTool\Integration\WbLootApiDtos.cs`
- Create: `D:\sat-fork\src\StatisticsAnalysisTool\Integration\WbReviewPayloadBuilder.cs`
- Test: `D:\sat-fork\src\StatisticsAnalysisTool.UnitTests\Integration\WbReviewPayloadBuilderTests.cs`

**Interfaces:**
- Consumes: `LootLoggerObject` (`ItemId`, `UniqueItemName`, `UtcPickupTime`, `Quantity`, `LootedByName`).
- Produces:
  - `CloseSessionRequestDto { bool SendReview; List<string> Participants; List<ReviewLootEntryDto> LootEntries; }`
  - `ReviewLootEntryDto { string EntryType; string ItemName; int Quantity; string LootedByName; bool IsTrash; string UtcPickupTime; }`
  - `WbSessionDto.Posted`, `.ReviewPosted`, `.ReviewError`, `.KeptPending`, `.Message` (todos nullable salvo `Message`).
  - `WbReviewPayloadBuilder.BuildLootEntries(IEnumerable<LootLoggerObject>, DateTime fromUtc, DateTime toUtc) -> List<ReviewLootEntryDto>`
  - `WbReviewPayloadBuilder.BuildParticipants(IEnumerable<string> partyNames, string localPlayerName) -> List<string>`

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Integration;
using StatisticsAnalysisTool.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StatisticsAnalysisTool.UnitTests.Integration;

[TestFixture]
public class WbReviewPayloadBuilderTests
{
    private static LootLoggerObject Loot(string item, DateTime utc, int quantity = 1, string player = "P1") =>
        new() { UniqueItemName = item, UtcPickupTime = utc, Quantity = quantity, LootedByName = player };

    [Test]
    public void BuildLootEntries_OnlyIncludesItemsInsideWindow()
    {
        var from = new DateTime(2026, 8, 13, 20, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 8, 13, 21, 0, 0, DateTimeKind.Utc);
        var entries = new[]
        {
            Loot("T4_BAG", from.AddMinutes(1)),
            Loot("T4_BAG", to),
            Loot("T4_BAG", from.AddMinutes(-1)),
            Loot("T4_BAG", to.AddSeconds(1))
        };

        var result = WbReviewPayloadBuilder.BuildLootEntries(entries, from, to);

        result.Should().HaveCount(2);
        result.Select(x => x.ItemName).Should().OnlyContain(x => x == "T4_BAG");
    }

    [Test]
    public void BuildLootEntries_IgnoresKillEntriesAndNonPositiveQuantities()
    {
        var from = new DateTime(2026, 8, 13, 20, 0, 0, DateTimeKind.Utc);
        var to = from.AddHours(1);
        var kill = new LootLoggerObject { Died = "Someone", KilledBy = "Other", UtcPickupTime = from.AddMinutes(5) };
        var zero = Loot("T4_BAG", from.AddMinutes(6), 0);

        var result = WbReviewPayloadBuilder.BuildLootEntries(new[] { kill, zero }, from, to);

        result.Should().BeEmpty();
    }

    [Test]
    public void BuildLootEntries_MapsServerContract()
    {
        var from = new DateTime(2026, 8, 13, 20, 0, 0, DateTimeKind.Utc);
        var entry = Loot("T5_SWORD@1", from.AddMinutes(10), 3, "Alice");

        var result = WbReviewPayloadBuilder.BuildLootEntries(new[] { entry }, from, from.AddHours(1));

        result.Should().ContainSingle();
        result[0].EntryType.Should().Be("item");
        result[0].ItemName.Should().Be("T5_SWORD@1");
        result[0].Quantity.Should().Be(3);
        result[0].LootedByName.Should().Be("Alice");
        result[0].IsTrash.Should().BeFalse();
        result[0].UtcPickupTime.Should().Be("2026-08-13T20:10:00.0000000Z");
    }

    [Test]
    public void BuildParticipants_TrimsDedupesAndAddsLocalPlayer()
    {
        var result = WbReviewPayloadBuilder.BuildParticipants(
            new[] { " Alice ", "alice", "", "Bob", null },
            "Carol");

        result.Should().Equal("Alice", "Bob", "Carol");
    }

    [Test]
    public void BuildParticipants_DoesNotDuplicateLocalPlayerIgnoringCase()
    {
        var result = WbReviewPayloadBuilder.BuildParticipants(new[] { "Alice" }, "alice");

        result.Should().Equal("Alice");
    }
}
```

- [ ] **Step 2: Correr los tests y verlos fallar**

Run: `dotnet test src/StatisticsAnalysisTool.UnitTests/StatisticsAnalysisTool.UnitTests.csproj --nologo -p:UseAppHost=false -p:BaseOutputPath="C:\Users\jhend\AppData\Local\Temp\opencode\satbuild\bin\" --filter WbReviewPayloadBuilderTests`
Expected: FAIL por tipos inexistentes.

- [ ] **Step 3: Agregar los DTOs**

En `WbLootApiDtos.cs`:

```csharp
public class CloseSessionRequestDto
{
    [JsonPropertyName("sendReview")] public bool SendReview { get; set; }
    [JsonPropertyName("participants")] public List<string> Participants { get; set; } = new();
    [JsonPropertyName("lootEntries")] public List<ReviewLootEntryDto> LootEntries { get; set; } = new();
}

public class ReviewLootEntryDto
{
    [JsonPropertyName("entryType")] public string EntryType { get; set; } = "item";
    [JsonPropertyName("itemName")] public string ItemName { get; set; }
    [JsonPropertyName("quantity")] public int Quantity { get; set; }
    [JsonPropertyName("lootedByName")] public string LootedByName { get; set; }
    [JsonPropertyName("isTrash")] public bool IsTrash { get; set; }
    [JsonPropertyName("utcPickupTime")] public string UtcPickupTime { get; set; }
}
```

Agregar a `WbSessionDto`:

```csharp
[JsonPropertyName("posted")] public bool? Posted { get; set; }
[JsonPropertyName("reviewPosted")] public bool? ReviewPosted { get; set; }
[JsonPropertyName("reviewError")] public string ReviewError { get; set; }
[JsonPropertyName("keptPending")] public bool? KeptPending { get; set; }
[JsonPropertyName("message")] public string Message { get; set; }
```

Agregar `using System.Collections.Generic;` a `WbLootApiDtos.cs`.

- [ ] **Step 4: Implementar el builder**

`WbReviewPayloadBuilder.cs`:

```csharp
using StatisticsAnalysisTool.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace StatisticsAnalysisTool.Integration;

public static class WbReviewPayloadBuilder
{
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
```

- [ ] **Step 5: Correr los tests y verlos pasar**

Run: `dotnet test ... --filter WbReviewPayloadBuilderTests`
Expected: PASS.

---

### Task 3: Snapshot thread-safe del loot local (fork)

**Files:**
- Modify: `D:\sat-fork\src\StatisticsAnalysisTool\Network\Manager\LootController.cs` (campos 28-36, adds en 235-236 y 322-323, `ClearLootLogger` 299-310)

**Interfaces:**
- Produces: `LootController.GetLootLoggerSnapshot() -> IReadOnlyList<LootLoggerObject>`.

- [ ] **Step 1: Agregar lock y método**

```csharp
private readonly object _exportLock = new();

public IReadOnlyList<LootLoggerObject> GetLootLoggerSnapshot()
{
    lock (_exportLock)
    {
        return _lootLoggerObjectsForExport.ToArray();
    }
}
```

- [ ] **Step 2: Usar el lock en cada mutación**

Envolver cada par `_lootLoggerObjects.Add(...); _lootLoggerObjectsForExport.Add(...);` (líneas 235-236 y 322-323) y los dos `Clear()` de `ClearLootLogger` con `lock (_exportLock) { ... }`.

- [ ] **Step 3: Compilar**

Run: `dotnet build src/StatisticsAnalysisTool/StatisticsAnalysisTool.csproj --nologo -p:BaseOutputPath="C:\Users\jhend\AppData\Local\Temp\opencode\satbuild\bin\"`
Expected: BUILD SUCCEEDED (o solo warnings preexistentes).

---

### Task 4: `CloseSessionAsync` con body (fork)

**Files:**
- Modify: `D:\sat-fork\src\StatisticsAnalysisTool\Integration\WbLootApiClient.cs:218-244`

**Interfaces:**
- Consumes: `CloseSessionRequestDto` de Task 2.
- Produces: `CloseSessionAsync(string sessionId, CloseSessionRequestDto request = null) -> Task<WbSessionDto>`.

- [ ] **Step 1: Implementar el body opcional**

```csharp
public async Task<WbSessionDto> CloseSessionAsync(string sessionId, CloseSessionRequestDto request = null)
{
    if (!_config.Enabled || string.IsNullOrWhiteSpace(sessionId))
    {
        return null;
    }

    try
    {
        using HttpContent content = request == null
            ? null
            : new StringContent(JsonSerializer.Serialize(request, JsonOptions), Encoding.UTF8, "application/json");

        using var response = await _httpClient.PatchAsync($"api/sessions/{sessionId}/close", content);
        ...
    }
}
```

Agregar `using System.Text;` si falta. `JsonOptions` ya existe; los `JsonPropertyName` fijan el contrato.

- [ ] **Step 2: Compilar**

Run: `dotnet build ...`
Expected: BUILD SUCCEEDED.

---

### Task 5: `EndSession` arma y manda el review (fork)

**Files:**
- Modify: `D:\sat-fork\src\StatisticsAnalysisTool\ViewModels\WbSessionViewModel.cs:278-357`
- Usings: `StatisticsAnalysisTool.Models`, `System.Collections.Generic`, `System.Linq`.

**Interfaces:**
- Consumes: Task 2 builder/DTOs, Task 3 snapshot, Task 4 `CloseSessionAsync(id, request)`.

- [ ] **Step 1: Agregar el armado del payload**

```csharp
private static CloseSessionRequestDto BuildCloseRequest(DateTime startedAtUtc, DateTime nowUtc)
{
    var request = new CloseSessionRequestDto { SendReview = true };
    try
    {
        var trackingController = ServiceLocator.Resolve<TrackingController>();
        var mainWindowViewModel = ServiceLocator.Resolve<MainWindowViewModel>();
        var partyNames = mainWindowViewModel?.PartyBindings?.Party?.Select(x => x.Username)
                         ?? Enumerable.Empty<string>();
        var localPlayerName = trackingController?.EntityController?.LocalUserData?.Username;
        request.Participants = WbReviewPayloadBuilder.BuildParticipants(partyNames, localPlayerName);

        var snapshot = trackingController?.LootController?.GetLootLoggerSnapshot()
                       ?? Array.Empty<LootLoggerObject>();
        request.LootEntries = WbReviewPayloadBuilder.BuildLootEntries(snapshot, startedAtUtc, nowUtc);
    }
    catch (Exception e)
    {
        Log.Warning(e, "[wb-session] No se pudo armar el resumen de cierre; se cierra sin review");
        request.Participants = new List<string>();
        request.LootEntries = new List<ReviewLootEntryDto>();
    }
    return request;
}
```

- [ ] **Step 2: Usarlo en `EndSession`**

Antes del `IsBusy = true`:

```csharp
var closeRequest = BuildCloseRequest(startedAtUtc, nowUtc);
Log.Information("[wb-session] Review de cierre: participantes={Participants}; lootEntries={LootEntries}",
    closeRequest.Participants.Count, closeRequest.LootEntries.Count);
```

Cambiar la llamada:

```csharp
var closed = await WbLootApiClient.Instance.CloseSessionAsync(CurrentSession.Id, closeRequest);
```

- [ ] **Step 3: Mensajes según la respuesta**

Reemplazar el bloque de éxito por:

```csharp
if (closed != null)
{
    CurrentSession = closed;
    WbSessionLocalState.Clear();

    if (closed.KeptPending == true)
    {
        StatusMessage = "Sesión terminada. Resumen enviado, pero no había depósitos del cofre: queda pendiente de revisión.";
        MessageBox.Show(
            "El resumen se envió a Discord, pero no se detectaron depósitos del cofre en la ventana de la sesión.\n\n" +
            "La sesión NO se borró: queda pendiente para que un administrador la revise.",
            "WB Loot - Terminar sesión", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
    else if (closed.Posted == true || closed.ReviewPosted == true)
    {
        StatusMessage = "Sesión terminada y resumen enviado a Discord.";
        MessageBox.Show(
            "Sesión terminada y resumen enviado a Discord.",
            "WB Loot - Terminar sesión", MessageBoxButton.OK, MessageBoxImage.Information);
    }
    else if (!string.IsNullOrWhiteSpace(closed.ReviewError))
    {
        StatusMessage = $"Sesión terminada, pero el resumen no se pudo enviar: {closed.ReviewError}";
        MessageBox.Show(
            $"La sesión se terminó, pero el resumen no se pudo enviar a Discord:\n{closed.ReviewError}",
            "WB Loot - Terminar sesión", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
    else
    {
        StatusMessage = "Sesión terminada.";
    }

    Log.Information("[wb-session] Sesión cerrada {SessionId}; posted={Posted}; reviewPosted={ReviewPosted}; keptPending={KeptPending}; error={Error}",
        closed.Id, closed.Posted, closed.ReviewPosted, closed.KeptPending, closed.ReviewError);
}
```

- [ ] **Step 4: Compilar**

Run: `dotnet build ...`
Expected: BUILD SUCCEEDED.

---

### Task 6: Verificación completa

- [ ] **Step 1: Tests del server**

Run: `$env:TZ='America/Argentina/Buenos_Aires'; node --test test/vaultLogParser.test.js; Remove-Item Env:TZ`
Expected: todos PASS.

- [ ] **Step 2: Tests del fork**

Run: `dotnet test src/StatisticsAnalysisTool.UnitTests/StatisticsAnalysisTool.UnitTests.csproj --nologo -p:UseAppHost=false -p:BaseOutputPath="C:\Users\jhend\AppData\Local\Temp\opencode\satbuild\bin\"`
Expected: 0 con error; total = previos (168) + 5 nuevos.

- [ ] **Step 3: Prueba manual (usuario)**

1. Cerrar app/VS para liberar `bin\Debug`.
2. `dotnet build src/StatisticsAnalysisTool.sln -v q` y abrir el `.exe`.
3. Iniciar sesión WB, abrir baúl de gremio, "Terminar sesión".
4. Confirmar en el log: `[wb-session] Review de cierre: participantes=...; lootEntries=...` y `posted=true`.
5. Confirmar el embed en Discord.
