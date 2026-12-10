# Enviar el resumen de WB a Discord al terminar la sesión

Fecha: 2026-12-06
Alcance: cambio chico en el fork (`D:\sat-fork`) + contrato existente de `D:\apiwb-main`.

## Intención / por qué

Hoy "Terminar sesión" solo hace `PATCH /api/sessions/:id/close` con body vacío. El
server nunca arma el resumen ni postea a Discord, así que el reporte de la
comparación no sale solo: depende de un cliente/admin externo que llame
`POST /api/sessions/:id/review/send` (o `close` con `sendReview: true`).

Queremos que al cerrar la sesión desde el fork se genere y postee el resumen
automáticamente, sin pasos manuales.

## Objetivos

- Al confirmar "Terminar sesión", el fork manda en un solo `PATCH /close`:
  `{ sendReview: true, participants: [...], lootEntries: [...] }`.
- `lootEntries` sale del registro local del fork, acotado a la ventana UTC de la
  sesión (`StartedAt` → ahora).
- `participants` sale del Party Builder (`PartyBindings.Party`) + el PJ local.
- La UI informa el resultado: reporte enviado, reporte fallido, o sesión dejada
  pendiente porque no había depósitos del cofre.
- El cierre **no se bloquea** si Discord falla: la sesión queda cerrada y se
  muestra el error.

## No-objetivos

- No automatizar la importación del chest log (`api/vault-log/import`). Sigue
  siendo manual; si no hay `VaultLogEntry`, el server postea el resumen y deja la
  sesión `pending` (`keptPending`), que es el comportamiento actual del server.
- No agregar botón nuevo ni cambiar el gate de cofre ya implementado.
- No tocar el formato del embed ni la lógica de comparación del server.

## Anti-objetivos (falla aunque "funcione")

- Duplicar el loot: el server prefiere `body.lootEntries` sobre la DB; mandar el
  snapshot local no inserta nada, solo se usa para el review.
- Bloquear el cierre por un webhook caído o por `DISCORD_WEBHOOK_URL` ausente.
- Mandar entradas de kill/death o ítems basura como loot esperado.

## Restricciones

- `DISCORD_WEBHOOK_URL` vive solo en el server; el fork nunca la ve.
- El server, al postear OK y haber depósitos, **borra sesión + loot + vault +
  guildaccountlog** (`deleteSessionAndData`). Es irreversible.
- Si el body no trae `lootEntries`, el server cae a `LootEntry` de la DB. El
  fork manda las suyas para no depender de ese fallback.
- El contrato de `normalizeBodyLootEntries` exige: `entryType: "item"`,
  `isTrash !== true`, `quantity > 0`, `utcPickupTime` parseable y dentro de la
  ventana `startedAt`/`endedAt`.

## Approaches considerados

**A — Cerrar + enviar en un solo paso (elegido).**
`CloseSessionAsync` manda body con `sendReview: true`, `participants` y
`lootEntries`. El server cierra, compara, postea y limpia en la misma request.
Menos llamadas y sin estados intermedios. Riesgo: si el webhook falla, el server
igual cerró y responde `posted: false` + `reviewError`.

**B — `review/send` y después `close` (descartado).**
Si hay depósitos, `review/send` ya borra la sesión; el `close` posterior da 404.
Si no hay depósitos, deja la sesión `pending` y el `close` funciona. Orden
frágil y dos requests para lo mismo.

## Diseño

### Payload

En `WbLootApiDtos.cs`:

- `CloseSessionRequestDto`: `sendReview: bool`, `participants: List<string>`,
  `lootEntries: List<ReviewLootEntryDto>`.
- `ReviewLootEntryDto`: `entryType`, `itemName`, `quantity`, `lootedByName`,
  `isTrash`, `utcPickupTime` (string ISO 8601, `"O"`).
- `WbSessionDto`: agregar campos opcionales de respuesta del close:
  `posted`, `reviewPosted`, `reviewError`, `keptPending`, `message`.

### Origen del loot

`LootController` ya guarda todo el loot no-trash en
`_lootLoggerObjectsForExport` (sin límite). Se agrega:

- lock de export para snapshot seguro entre hilo de red y UI;
- `GetLootLoggerSnapshot()` → copia de la lista.

Un builder puro y testeable (`WbReviewPayloadBuilder.BuildLootEntries(snapshot,
fromUtc, toUtc)`) filtra:

- `UniqueItemName` no vacío (excluye entradas kill/death);
- `Quantity > 0`;
- `UtcPickupTime` dentro de `[fromUtc, toUtc]`;
- mapea a `ReviewLootEntryDto` con `entryType="item"`, `isTrash=false`.

### Participantes

`ServiceLocator.Resolve<MainWindowViewModel>().PartyBindings.Party` →
`Username` no vacíos y únicos (case-insensitive), más el usuario local
(`EntityController.LocalUserData.Username`) si no está. Si la lista queda vacía,
se manda vacía: el server funciona igual.

### Cierre

`WbLootApiClient.CloseSessionAsync(sessionId, CloseSessionRequestDto request = null)`:
si viene request, serializa JSON y lo manda como body del `PATCH /close`; si no,
mantiene el comportamiento actual (body null).

`WbSessionViewModel.EndSession`:

1. Mantiene el gate de baúl de gremio y el warning actual.
2. Arma `participants` y `lootEntries` (ventana `StartedAt` → `UtcNow`).
3. Loguea cantidades (`participants`, `lootEntries`).
4. Llama `CloseSessionAsync(id, request)`.
5. Según respuesta:
   - `posted/reviewPosted == true` → mensaje "Sesión terminada y resumen enviado
     a Discord".
   - `posted == false` y `reviewError` → "Sesión terminada, pero el resumen no se
     pudo enviar: {error}".
   - `keptPending == true` → aviso de que no había depósitos del cofre y la
     sesión quedó pendiente de revisión.
6. Limpia `WbSessionLocalState` como hoy.

## Partes decididas por el usuario

- Un solo paso (A).
- El cierre no se bloquea si Discord falla.

## Queda a criterio del implementador

- Nombres exactos de DTOs/campos y ubicación del builder (propuesto:
  `Integration/WbReviewPayloadBuilder.cs`).
- Textos finales de los mensajes de UI.
- Si el lock de export se implementa con `lock` simple o `ConcurrentQueue`
  (propuesto: `lock` simple, mismo patrón que el resto del controller).

## Verificación

- Tests unitarios del builder: excluye kills, respeta ventana, mapea campos,
  ignora cantidad 0.
- Test de serialización del `CloseSessionRequestDto` (nombres camelCase exactos
  que espera el server).
- Suite completa (`dotnet test`) en verde.
- Prueba en juego: iniciar sesión, abrir baúl de gremio, terminar sesión y
  confirmar embed en Discord + log con counts.
