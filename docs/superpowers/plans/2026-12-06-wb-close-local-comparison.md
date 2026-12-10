# Local-first WB close: comparison en cliente, server arma/postea reporte

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que al cerrar la sesión WB la comparación loot-vs-deposit se haga con data local (client) y el server solo reciba el resultado/data para armar y postear el reporte a Discord, reduciendo trabajo sobre el server (plan free).

**Architecture:** Hoy el server ya compara: body `lootEntries` (o DB loot) vs DB deposits (window startedAt..endedAt), arma review, embed, postea, cleanup. Refactor local-first: el client manda `deposits` en el body del close (junto a `lootEntries`); el server los prefiere sobre la DB (mismo patrón que loot) y corre la comparación con eso.

**Tech Stack:** Node/Express/Mongoose (apiwb-main), C#/.NET 10 + WPF (sat-fork), Supertest + node:test, xUnit.

**Spec:** `D:\sat-fork\docs\superpowers/specs/2026-12-06-wb-review-on-close-design.md` (amended by this plan).

## Global Constraints

- Ventana de comparación: `startedAt..endedAt` UTC.
- `sendReview` + no-bloqueo Discord ya resueltos.
- Body deposits: filas con playerName/itemName/quantity/timestamp (formato vault log).

## Review Focus

- Override de deposits con window filter + participants (igual que loot).
- Fallback a DB sin body.
- keptPending/cleanup usan deposits efectivos.

---

### Task 1: Server — `PATCH /close` acepta `deposits` en el body (override sobre DB)

**Files:**
- Modify: `D:\apiwb-main\src\routes\sessions.js`
- Test: `D:\apiwb-main\test/security.test.js`

**Interfaces:**
- Consumes: `req.body.deposits` (array).
- Produces: comparación con deposits del body cuando vienen; fallback DB.

- [ ] **Step 1: Write the failing test**

```js
// close con body.deposits: el body manda sobre la DB
const close = await request(app)
  .patch(`/api/sessions/${sid}/close`)
  .set(auth())
  .send({
    sendReview: true,
    participants: ['A'],
    deposits: [{ playerName: 'A', itemName: 'T5_SWORD', quantity: 5, timestamp: pickupTime }]
  });
```

- [ ] **Step 2: Run test to verify it fails**
- [ ] **Step 3: Implement** en close: si `Array.isArray(req.body.deposits) && req.body.deposits.length > 0` → normalizar (window + validaciones) y usarlas; si no → query DB.
- [ ] **Step 4: Run test to verify it passes**
- [ ] **Step 5: Commit**

### Task 2: Client — `CloseSessionRequestDto` + `EndSession` envían `deposits` en el close

**Files:**
- Modify: `D:/sat-fork/src/StatisticsAnalysisTool/Integration/WbLootApiDtos.cs`; `D:/sat-fork/src/StatisticsAnalysisTool/ViewModels/WbSessionViewModel.cs` (BuildCloseRequest).
- Test: `D:\sat-fork\src/StatisticsAnalysisTool.UnitTests/Integration/WbReviewPayloadBuilderTests.cs`.

**Interfaces:**
- Consumes: `CloseSessionRequestDto` con `Deposits`.
- Produces: body close con `sendReview`, `participants`, `lootEntries`, `deposits`.

- [ ] **Step 1: Write the failing test** (DTO serializa `deposits`).
- [ ] **Step 2: Run test to verify it fails**
- [ ] **Step 3: Implement** `Deposits` en DTO + poblado en `BuildCloseRequest`.
- [ ] **Step 4: Run tests to verify they pass**
- [ ] **Step 5: Commit**

### Task 3: Auto-capture → send deposit rows a `/api/ingest/guild-vault-log` (origen de los deposits)

**Files:**
- Modify: `D:\sat-fork\src/StatisticsAnalysisTool/Network/Handler/GuildVaultInfoEventHandler.cs`; `VaultController`; `WbLootApiClient`.

**Interfaces:**
- Consumes: `GuildVaultInfo` capture → rows de deposit.
- Produces: `POST /api/ingest/guild-vault-log` con sessionId + entries durante sesión abierta.

- [ ] **Step 1: Write the failing test** (si aplica).
- [ ] **Step 2: Implement** forwarding del capture a ingest guild-vault-log.
- [ ] **Step 3: Build + run full suite.

---

**Plan complete and saved to `D:\sat-fork\docs\superpowers/plans/2026-12-06-wb-close-local-comparison.md`. Please review the plan. Which execution approach would you prefer?**

- **Subagent-driven** - A fresh subagent implements each task and a fresh reviewer checks it before the next one starts, then a whole-branch review at the end.
- **Native** - I implement every task myself in this session, the way this harness runs work, then one fresh reviewer on the most capable model checks the whole branch.

**For this plan I recommend Native**, because tasks 1 and 2 are tightly coupled to existing code I just built and reviewed, and task 3 needs live game data.

Does the plan capture what you want, and which approach should we use?
