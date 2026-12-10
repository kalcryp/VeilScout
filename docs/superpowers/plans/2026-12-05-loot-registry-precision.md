# Loot Registry Precision Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el registro de loot de StatisticsAnalysisTool (SAT) deje de perder entradas reales, deje de duplicar entradas, atribuya correctamente el origen y la hora de cada pickup, y permita medir cuánta precisión se gana.

**Architecture:** Se extrae la lógica de deduplicación de `LootController` a una clase propia testeable (`LootDeduplicationWindow`), se unifica la clasificación de "basura" en una fuente única (`ItemTrashClassifier`), se aísla el estado que hoy se indexa por ObjectId en contenedores tolerantes al reciclado (`DiscoveredLootStore`), se comparte el reensamblado de fragmentos IP entre los dos proveedores de captura, y se agrega una capa de contadores (`LootRegistryDiagnostics`) que mide entradas perdidas por etapa.

**Tech Stack:** .NET 10 (`net10.0-windows` para la app WPF y los tests, `net10.0` para las librerías de red), C# latest, NUnit 4.4.0 + NUnit3TestAdapter 5.1.0 + FluentAssertions 8.8.0 + coverlet.collector 8.0.0, WPF, Serilog.

## Global Constraints

These apply to every task. Every task's requirements implicitly include this section.

- Repo root de trabajo: `D:\sat-fork`. Todos los comandos se ejecutan desde ahí.
- SDK: `10.0.100` con `rollForward: latestFeature` (ya fijado en `src\global.json`). No cambiar `global.json`.
- **No hay control de versiones en este fork** (no existe `D:\sat-fork\.git`). No hay `git commit`: cada "commit" de este plan es un **checkpoint** = build verde + suite verde + nota de avance al final del task.
- **No agregar paquetes NuGet nuevos.** Todo lo necesario ya está referenciado.
- Idioma del código, nombres de tipos y miembros: inglés. Comentarios del código: español (estilo vigente del repo).
- Cadenas visibles al usuario: siempre vía `LocalizationController.Translation("CLAVE")`. No hardcodear texto de UI.
- **Contrato CSV intocable**: `LootLoggerObject.GetCsvOutputStringWithRealItemName()` (`src\StatisticsAnalysisTool\Models\LootLoggerObject.cs:46`) produce el formato que consume `https://matheus.sampaio.us/ao-loot-logger-viewer/`. **No cambiar las columnas ni su orden.**
- **Contrato wb-loot-api intocable**: `LootIngestDto` (`src\StatisticsAnalysisTool\Integration\WbLootApiDtos.cs:12`) y el POST a `api/ingest/loot`. No cambiar nombres de campo. El hook se llama en `LootController.SendLootToWbLootApi` y debe seguir recibiendo **todo** (trash y plata incluidos), porque el filtro de negocio vive del lado de la API.
- Formato JSON de exportación: `LootLoggerObject.GetJsonOutputObject()` (`src\StatisticsAnalysisTool\Models\LootLoggerObject.cs:63`). Subir `schema_version` de `2` a `3` solo si se agrega un campo; los campos existentes no se renombran ni se eliminan.
- `LootLoggerStats` ya usa `System.Threading.Lock` (`src\StatisticsAnalysisTool\EventLogging\LootLoggerStats.cs:23`). Reutilizar ese patrón (`private readonly Lock _sync = new();`) en cualquier estado nuevo mutable.
- Test project: `src\StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj` (TargetFramework `net10.0-windows`, AssemblyName `StatisticsAnalysisTool.Tests`). Carpetas de tests a usar: `Network\Manager\`, `Network\PacketProviders\`, `Common\` y `EventLogging\`.
- Convenciones de los tests existentes: `[TestFixture]` + `[Test]`, FluentAssertions con `.Should().BeTrue("motivo")`. Ejemplo de referencia: `src\StatisticsAnalysisTool.UnitTests\Network\Events\UpdateLootChestEventTests.cs`.
- Grafo de referencias de proyectos (no romperlo):
  - `StatisticsAnalysisTool` (WPF, net10.0-windows) → `StatisticAnalysisTool.Extractor`, `StatisticsAnalysisTool.Network`
  - `StatisticsAnalysisTool.Network` (net10.0) → `StatisticsAnalysisTool.PhotonPackageParser`
  - `StatisticsAnalysisTool.PhotonPackageParser` (net10.0) → `Abstractions`, `Diagnostics`, `Protocol18`
  - `StatisticsAnalysisTool.UnitTests` (net10.0-windows) → `StatisticsAnalysisTool`
  - Consecuencia: el parser Photon va en `StatisticsAnalysisTool.PhotonPackageParser` (net10.0); el reensamblado IP y el codigo de negocio de loot van en el proyecto WPF `StatisticsAnalysisTool` (net10.0-windows); `AlbionParser` y los handlers base van en `StatisticsAnalysisTool.Network` (net10.0).
- **Ojo con las rutas que parecen contradictorias**: `src\StatisticsAnalysisTool\Network\...` (carpeta con punto) pertenece al proyecto WPF `StatisticsAnalysisTool`; `src\StatisticsAnalysisTool.Network\...` (carpeta con punto) es la libreria net10.0 que solo contiene `AlbionParser`, `PacketHandler`, `EventPacket`, `RequestPacket`, `ResponsePacket` y los handlers base. Verificado: `src\StatisticsAnalysisTool.Network\` NO tiene subcarpeta `PacketProviders`; esa vive en `src\StatisticsAnalysisTool\Network\PacketProviders\`.
- Tipo que solo se puede usar desde `StatisticsAnalysisTool.PhotonPackageParser`: cualquiera del proyecto `StatisticsAnalysisTool.Diagnostics`. Es el unico proyecto visible desde el parser Y desde la app WPF.
- No modificar `src\StatisticsAnalysisTool\Network\Manager\LootController.cs` sin actualizar tambien la sonda de regresion: el texto del predicado esta verificado byte a byte contra ese archivo.
- **La restriccion de gremio (Sea-Sky Fraternity) es intocable.** `LootController.AddLootAsync` arranca con un early return:

  ```csharp
  // Registro de loot WB solo para el gremio permitido.
  if (!IsTrackedGuildAllowedForWbLoot())
  {
      return;
  }
  ```

  que usa `Integration.WbGuildRestriction.IsAllowedGuild(...)` (`src\StatisticsAnalysisTool\Integration\WbGuildRestriction.cs`, `AllowedGuildName = "Sea-Sky Fraternity"`). Este bloque va **antes** de `SendLootToWbLootApi` y antes de todos los filtros. Ningun task de este plan lo mueve, lo reescribe ni lo elimina: solo se le puede **agregar un contador de diagnostico** (Task 9). Si un cambio tuyo lo toca, el plan esta roto.
- **La unificacion de la sesion de WB dentro de la tab de Loot ya esta hecha** (se quito la tab separada). Este plan no la toca: `LootController.RehydrateFromSessionAsync` y `WbSessionViewModel` quedan como estan. Solo el Task 9 le agrega instrumentacion al camino de `AddLootAsync`, que es independiente de la rehidratacion (la rehidratacion no pasa por `AddLootAsync`, y por lo tanto no pasa por la deduplicacion: eso es intencional, son entradas historicas ya persistidas).
- **Numeros de linea del codigo de produccion:** los de abajo son los del estado verificado el 2026-12-05 11:10, con la restriccion de gremio ya incorporada. Si el constructor cambia el archivo antes de empezar, reubicar por nombre de metodo, no por linea.

## Baseline Verified (2026-12-05)

Defectos confirmados antes de escribir este plan. No re-derivar: son la razón de cada task.

| # | Defecto | Ubicación | Estado |
|---|---------|-----------|--------|
| 1 | La deduplicación no compara `LootedByName` → el loot de un segundo jugador se descarta | `LootController.cs:277` (predicado), `:184` (early return) | Reproducido ejecutando el método real |
| 2 | La deduplicación solo compara contra la última entrada → los duplicados reales se cuelan | `LootController.cs:38`, `:189` | Reproducido ejecutando el método real |
| 3 | Índice de item desconocido se clasifica como basura → el loot desaparece del registro | `ItemController.cs:346-350`, consumido en `LootController.cs:167` | Confirmado por test existente `ItemControllerTests.cs:103` |
| 4 | Índice desconocido en la ruta local = `NullReferenceException` silenciosa | `LootController.cs:191` → `OtherGrabbedLootNotificationFragment.cs:16` | Confirmado leyendo; la excepción se pierde en `AlbionParser.cs:26` (fire-and-forget) |
| 5 | Dos definiciones distintas de "basura" (registro vs UI) | `ItemController.cs:349` vs `LoggingBindings.cs:932` | Confirmado leyendo |
| 6 | `_discoveredLoot` e `_identifiedBodies` indexados por ObjectId, que el servidor recicla | `LootController.cs:404`, `:385` | Confirmado leyendo + trazas del repo (`docs\scribbles\chests_event_analysis.txt:88-92`) |
| 7 | El origen del loot puede quedar sin resolver si el evento `NewLoot` llega tarde | `LootController.cs:483` | Confirmado leyendo |
| 8 | La hora del registro es la hora de parseo local, no la del pickup | `Models\NetworkModel\Loot.cs:8` | Confirmado leyendo |
| 9 | `LootController` y `PhotonParser` mutan estado sin lock desde varios hilos | `LootController.cs:214,215,403,428`; `PhotonParser.cs:14` | Confirmado leyendo (contraste: `LootLoggerStats.cs:23` sí usa lock) |
| 10 | El proveedor Sockets descarta todo paquete IP fragmentado | `SocketsPacketProvider.cs:216` vs `LibpcapPacketProvider.cs:292-420` | Confirmado leyendo |
| 11 | Cero cobertura de tests del registro de loot | `src\StatisticsAnalysisTool.UnitTests` (0 coincidencias para `LootController\|AddLootAsync\|GrabbedLootEvent\|DiscoveredItem\|LootLoggerObject`) | Confirmado por búsqueda |

## File Structure

**Crear:**

| Ruta | Responsabilidad |
|---|---|
| `src\StatisticsAnalysisTool\Network\Manager\LootDeduplicationWindow.cs` | Ventana deslizante de deduplicación. Dueña de la única lógica de "es duplicado". |
| `src\StatisticsAnalysisTool\Common\ItemTrashClassifier.cs` | Fuente única de verdad de "esto es basura". |
| `src\StatisticsAnalysisTool\Common\ServerTimestampDetector.cs` | Detección del timestamp de servidor por rango, sin adivinar claves. |
| `src\StatisticsAnalysisTool\Network\Manager\DiscoveredLootStore.cs` | Estado indexado por ObjectId, tolerante al reciclado del servidor. |
| `src\StatisticsAnalysisTool\Network\PacketProviders\Ipv4FragmentReassembler.cs` | Reensamblado de fragmentos IPv4/UDP compartido por los dos proveedores. |
| `src\StatisticsAnalysisTool.Diagnostics\LootRegistryDiagnostics.cs` | Contadores de pérdida/duplicado por etapa. Va en el proyecto `StatisticsAnalysisTool.Diagnostics` (net10.0) porque es el unico proyecto visible tanto desde `StatisticsAnalysisTool.PhotonPackageParser` (net10.0) como desde la app WPF. |
| `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowTests.cs` | Tests del contrato de deduplicación. |
| `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowConcurrencyTests.cs` | Tests de concurrencia de la ventana de deduplicación. |
| `src\StatisticsAnalysisTool.UnitTests\Common\ItemTrashClassifierTests.cs` | Tests de la clasificación de basura. |
| `src\StatisticsAnalysisTool.UnitTests\Network\Manager\DiscoveredLootStoreTests.cs` | Tests del store tolerante a reciclado. |
| `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootRegistryScenarioTests.cs` | Los 5 escenarios de aceptación, automatizados. |
| `src\StatisticsAnalysisTool.UnitTests\Network\PacketProviders\Ipv4FragmentReassemblerTests.cs` | Tests del reensamblado. |
| `src\StatisticsAnalysisTool.UnitTests\EventLogging\LootRegistryDiagnosticsTests.cs` | Tests de los contadores. |
| `docs\scribbles\loot_event_parameters.txt` | Captura real de los parámetros de `OtherGrabbedLoot`. Entregable del Task 7. |

**Modificar:**

| Ruta | Cambio |
|---|---|
| `src\StatisticsAnalysisTool\Network\Manager\LootController.cs` | Delegar dedup; null-safety; usar `DiscoveredLootStore`; buffer de pickups pendientes; instrumentar. |
| `src\StatisticsAnalysisTool\Common\ItemController.cs` | `IsTrash` delega en `ItemTrashClassifier`. |
| `src\StatisticsAnalysisTool\EventLogging\LoggingBindings.cs` | `IsTrashItem` delega en `ItemTrashClassifier`. |
| `src\StatisticsAnalysisTool\EventLogging\Notification\OtherGrabbedLootNotificationFragment.cs` | Null-guard de `item`. |
| `src\StatisticsAnalysisTool\EventLogging\LootedItem.cs` | Null-guard de `Item`/`Tooltip`/`IsLootedPlayerMob`. |
| `src\StatisticsAnalysisTool\Network\Events\GrabbedLootEvent.cs` | Null-guard de `LootedFromName`; leer timestamp del servidor. |
| `src\StatisticsAnalysisTool\Network\Handler\NewLootEventHandler.cs` | Drenar pickups pendientes al resolverse un body. |
| `src\StatisticsAnalysisTool\Network\Handler\ChangeClusterResponseHandler.cs` | Limpiar también el store del `LootController`. |
| `src\StatisticsAnalysisTool.PhotonPackageParser\PhotonParser.cs` | Lock sobre `_pendingSegments`. |
| `src\StatisticsAnalysisTool\Network\PacketProviders\SocketsPacketProvider.cs` | Reensamblado de fragmentos. |
| `src\StatisticsAnalysisTool\Network\PacketProviders\LibpcapPacketProvider.cs` | Usar el reassembler compartido. |
| `src\StatisticsAnalysisTool.UnitTests\Common\ItemControllerTests.cs` | El test `:103` fija el comportamiento viejo de `IsTrash` para índice desconocido: cambiarlo (cambio de contrato intencional). |
| `src\StatisticsAnalysisTool\Models\LootLoggerObject.cs` | Nombre de fallback para item desconocido; `schema_version` 3 + campo `server_timestamp`. |

---

### Task 0: Precondición — árbol limpio y compilando

> **Estado: SATISFECHA al 2026-12-05 11:10.** El constructor quito `GetDonationsFromJsonAsync` y el modelo `Donation` de `ApiController.cs`, y el build quedo verde. Verificado en esta sesion: `dotnet build src\StatisticsAnalysisTool.sln` -> `Compilacion correcta. 0 Errores`.
>
> Los pasos de abajo quedan como **checklist de arranque**, no como trabajo pendiente: el constructor los corre para confirmar que el arbol sigue verde al empezar, y los ejecuta igual si algo cambio desde las 11:10.

**Files:**
- Read: `src\StatisticsAnalysisTool\Common\ApiController.cs:416`
- Read: `src\StatisticsAnalysisTool\Models\` (directorio)

**Interfaces:**
- Consumes: nada.
- Produces: un árbol que compila, requisito de todas las tareas siguientes.

- [ ] **Step 1: Confirmar que no hay otra sesión editando el árbol**

El repo estuvo siendo editado en paralelo durante el diagnóstico del 2026-12-05 (archivos cambiados entre 10:28 y 10:31, y `src\StatisticsAnalysisTool\Models\Donation.cs` borrado). Run:

```powershell
cd D:\sat-fork
Get-ChildItem -Path src -Recurse -File -Include *.cs,*.xaml |
  Where-Object { $_.FullName -notmatch '\\(obj|bin|\.vs)\\' } |
  Sort-Object LastWriteTime -Descending |
  Select-Object -First 10 LastWriteTime, FullName
```

Expected: ningún archivo con `LastWriteTime` en los últimos 5 minutos. Si hay archivos recientes, **esperar** y volver a chequear antes de tocar nada: editar encima de otra sesión produce conflictos silenciosos.

- [ ] **Step 2: Build verde**

Run:

```powershell
cd D:\sat-fork\src
dotnet build StatisticsAnalysisTool.sln -v q
```

Expected: `Compilación correcta` y `0 Errores`.

Si falla con `CS0246: 'Donation' no se encontró`, es el error del refactor concurrente: restaurar el modelo o esperar a que quien lo esta haciendo lo reponga. **No** seguir a las tareas siguientes con el build roto: los tests de este plan no se pueden ejecutar.

- [ ] **Step 3: Suite base verde**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Con error!: 0` en la suite existente (los tests de `LootControllerPrecisionTests` todavia fallan 2 a proposito: ver Task 1).

- [ ] **Step 4: Confirmar que el scaffolding de evidencia sigue en su lugar**

Run:

```powershell
cd D:\sat-fork
Get-ChildItem -Path src\PrecisionProbe -Recurse -File | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } | ForEach-Object { $_.FullName }
Get-Item src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootControllerPrecisionTests.cs
```

Expected: los archivos de `src\PrecisionProbe\` (`Program.cs`, `PrecisionProbe.csproj`, `Extract-Predicate.ps1`, `Extracted.LootControllerPredicate.cs`, `CompileCheck\`) y el archivo de tests. Si `PrecisionProbe` ya no esta, se puede regenerar con el Step 1 del Task 1 (no es bloqueante: es scaffolding de diagnostico que el Task 10 elimina).

Checkpoint: registrar en la bitácora del proyecto el resultado exacto del build y el numero de tests. No hay commit (no hay `.git`).

---

### Task 1: Baseline — fijar el contrato de deduplicación en tests

**Files:**
- Test (ya existe, creado en el diagnóstico): `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootControllerPrecisionTests.cs`
- Read: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:38,177,265-299`

**Interfaces:**
- Consumes: `LootController` (WPF app), `Loot` (`StatisticsAnalysisTool.Models.NetworkModel`).
- Produces: contrato de deduplicación escrito como tests que hoy fallan. El Task 2 los hace pasar.

- [ ] **Step 1: Correr la suite y confirmar el baseline**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~LootControllerPrecisionTests"
```

Expected: `Con error!: 2, Superado: 3, Omitido: 0, Total: 5`.

Los 2 fallos esperados son:
- `IsLastLootedItem_SameItemSameSourceDifferentPlayer_IsNotTreatedAsDuplicate` → defecto 1.
- `IsLastLootedItem_DuplicateNotImmediatelyPreceding_IsStillTreatedAsDuplicate` → defecto 2.

Si pasan, el código de producción ya cambió: releer `LootController.cs:265` antes de seguir.

- [ ] **Step 2: Confirmar que los tests usan reflexión sobre el tipo real y no una copia**

Read de `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootControllerPrecisionTests.cs` y verificar que invoca `typeof(LootController).GetMethod("IsLastLootedItem", BindingFlags.Instance | BindingFlags.NonPublic)`.

Expected: reflexión sobre el tipo de producción. La sonda `src\PrecisionProbe` es scaffolding diagnóstico: **no** es la fuente de verdad y se elimina en el Task 10.

- [ ] **Step 3: Anotar el baseline**

Escribir en la bitácora del proyecto: `"Baseline dedup: 3 pass / 2 fail (defectos 1 y 2). Ref: UnitTests/Network/Manager/LootControllerPrecisionTests.cs"`.

Checkpoint: no se toca código de producción en este task.

---

### Task 2: `LootDeduplicationWindow` — corregir los defectos 1 y 2

**Files:**
- Create: `src\StatisticsAnalysisTool\Network\Manager\LootDeduplicationWindow.cs`
- Modify: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:38-39` (campos), `:86-89` (comparador), `:172-177` (registro), `:265-299` (los dos predicados)
- Create (test): `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowTests.cs`

**Interfaces:**
- Consumes: `Loot` (`StatisticsAnalysisTool.Models.NetworkModel.Loot`) con las propiedades `ItemIndex`, `Quantity`, `LootedFromName`, `LootedByName`, `UtcPickupTime`.
- Produces:
  - `public sealed class LootDeduplicationWindow` en `StatisticsAnalysisTool.Network.Manager`.
  - `public LootDeduplicationWindow(double toleranceSeconds = 2d)`
  - `public bool IsDuplicate(Loot candidate)` — `true` si `candidate` es un duplicado de una entrada ya vista.
  - `public void Record(Loot loot)` — agrega la entrada a la ventana.
  - `public void Clear()`
  - `LootController` deja de exponer `IsLastLootedItem` / `IsLastComparedLootedItem` y pasa a usar dos instancias de la ventana.

- [ ] **Step 1: Escribir el test que falla**

Crear `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using System;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class LootDeduplicationWindowTests
{
    private static readonly DateTime T0 = new(2026, 5, 20, 12, 0, 0, DateTimeKind.Utc);

    private static Loot Mk(int itemIndex, int quantity, string lootedFrom, string lootedBy, DateTime utc)
    {
        return new Loot
        {
            ItemIndex = itemIndex,
            Quantity = quantity,
            LootedFromName = lootedFrom,
            LootedByName = lootedBy,
            UtcPickupTime = utc
        };
    }

    [Test]
    public void IsDuplicate_SameItemSameSourceSamePlayerWithinTolerance_ReturnsTrue()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddMilliseconds(400)))
            .Should().BeTrue();
    }

    [Test]
    public void IsDuplicate_SameItemSameSourceSamePlayerOutsideTolerance_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddSeconds(5)))
            .Should().BeFalse();
    }

    [Test]
    public void IsDuplicate_SameItemSameSourceDifferentPlayer_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerTwo", T0.AddSeconds(1)))
            .Should().BeFalse("dos jugadores distintos generan dos entradas distintas del registro");
    }

    [Test]
    public void IsDuplicate_DuplicateNotImmediatelyPreceding_ReturnsTrue()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));
        window.Record(Mk(9999, 1, "Direboar@MOB", "PlayerTwo", T0.AddMilliseconds(500)));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0))
            .Should().BeTrue("la ventana mira toda su ventana temporal, no solo la ultima entrada");
    }

    [Test]
    public void IsDuplicate_DifferentQuantity_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 7, "Direboar@MOB", "PlayerOne", T0.AddMilliseconds(500)))
            .Should().BeFalse();
    }

    [Test]
    public void IsDuplicate_OutOfOrderArrivalOutsideTolerance_ReturnsFalse()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddSeconds(-30)))
            .Should().BeFalse();
    }

    [Test]
    public void Record_EntriesOlderThanTolerance_AreEvicted()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));

        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddSeconds(60)));

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0))
            .Should().BeFalse("las entradas vencidas se expulsan de la ventana");
    }

    [Test]
    public void Clear_RemovesEveryEntry()
    {
        var window = new LootDeduplicationWindow();
        window.Record(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0));
        window.Clear();

        window.IsDuplicate(Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0))
            .Should().BeFalse();
    }
}
```

- [ ] **Step 2: Correr el test para verificar que falla**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~LootDeduplicationWindowTests"
```

Expected: error de compilación `CS0246: The type or namespace name 'LootDeduplicationWindow' could not be found`.

- [ ] **Step 3: Implementar `LootDeduplicationWindow`**

Crear `src\StatisticsAnalysisTool\Network\Manager\LootDeduplicationWindow.cs`:

```csharp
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
```

- [ ] **Step 4: Correr el test para verificar que pasa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~LootDeduplicationWindowTests"
```

Expected: `Con error!: 0, Superado: 8, Omitido: 0, Total: 8`.

- [ ] **Step 5: Cablear la ventana en `LootController`**

En `src\StatisticsAnalysisTool\Network\Manager\LootController.cs`:

Reemplazar los campos (líneas ~38-39):

```csharp
private Loot _lastLootedItem;
private Loot _lastComparedLootedItem;
```

por:

```csharp
private readonly LootDeduplicationWindow _lootDeduplicationWindow = new();
private readonly LootDeduplicationWindow _lootComparatorDeduplicationWindow = new();
```

En `AddLootedItemAsync` (líneas ~86-91), reemplazar:

```csharp
if (IsLastComparedLootedItem(loot))
{
    return;
}

_lastComparedLootedItem = loot;
```

por:

```csharp
if (_lootComparatorDeduplicationWindow.IsDuplicate(loot))
{
    return;
}

_lootComparatorDeduplicationWindow.Record(loot);
```

En `AddLootAsync` (líneas ~172-177), reemplazar:

```csharp
if (IsLastLootedItem(loot))
{
    return;
}

_lastLootedItem = loot;
```

por:

```csharp
if (_lootDeduplicationWindow.IsDuplicate(loot))
{
    return;
}

_lootDeduplicationWindow.Record(loot);
```

Borrar los métodos `IsLastLootedItem` (líneas 265-281) e `IsLastComparedLootedItem` (líneas 283-299).

- [ ] **Step 6: Correr la suite completa del registro**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: los 5 tests de `LootControllerPrecisionTests` ahora **pasan** (el predicado viejo ya no existe → el test que busca por reflexión `IsLastLootedItem` va a fallar con "method not found").

**Nota importante:** `LootControllerPrecisionTests` usa reflexión sobre un método que este task elimina. Reemplazar ese archivo por `LootDeduplicationWindowTests` (creado en el Step 1) **y** borrar `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootControllerPrecisionTests.cs`. Los scenarios que cubría el archivo viejo están todos en `LootDeduplicationWindowTests` (mismo jugador / jugador distinto / cantidad distinta / duplicado no inmediato / fuera de ventana).

Run final esperado: `Con error!: 0, Superado: N, Omitido: 0`.

Checkpoint: registrar `"Task 2 OK - dedup por ventana deslizante, defectos 1 y 2 corregidos"`.

---

### Task 3: Clasificación de basura unificada + item desconocido no se pierde + null-safety

**Files:**
- Create: `src\StatisticsAnalysisTool\Common\ItemTrashClassifier.cs`
- Modify: `src\StatisticsAnalysisTool\Common\ItemController.cs:346-350`
- Modify: `src\StatisticsAnalysisTool\EventLogging\LoggingBindings.cs:932-937`
- Modify: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:179-201`
- Modify: `src\StatisticsAnalysisTool\EventLogging\Notification\OtherGrabbedLootNotificationFragment.cs:10-22`
- Modify: `src\StatisticsAnalysisTool\EventLogging\LootedItem.cs:144-148`
- Modify (test): `src\StatisticsAnalysisTool.UnitTests\Common\ItemControllerTests.cs:103-121`
- Create (test): `src\StatisticsAnalysisTool.UnitTests\Common\ItemTrashClassifierTests.cs`

**Interfaces:**
- Consumes: `Item` (`StatisticsAnalysisTool.Models.Item`), con `UniqueName` y `FullItemInformation.ShopSubCategory1`.
- Produces:
  - `public static class ItemTrashClassifier` en `StatisticsAnalysisTool.Common`.
  - `public static bool IsTrash(Item item)` — `false` si `item` es `null` (lo desconocido NO es basura).
  - `public static bool IsTrashByIndex(int index)` — resuelve por índice y delega en `IsTrash`.

- [ ] **Step 1: Escribir el test que falla**

Crear `src\StatisticsAnalysisTool.UnitTests\Common\ItemTrashClassifierTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Common;
using StatisticsAnalysisTool.Models;
using StatisticsAnalysisTool.Models.ItemsJsonModel;

namespace StatisticsAnalysisTool.UnitTests.Common;

[TestFixture]
public class ItemTrashClassifierTests
{
    [Test]
    public void IsTrash_NullItem_ReturnsFalse()
    {
        ItemTrashClassifier.IsTrash(null).Should().BeFalse("un item desconocido no es basura: hay que conservarlo en el registro");
    }

    [Test]
    public void IsTrash_UniqueNameContainsTrash_ReturnsTrue()
    {
        var item = new Item { Index = 512, UniqueName = "T5_TRASH" };

        ItemTrashClassifier.IsTrash(item).Should().BeTrue();
    }

    [Test]
    public void IsTrash_UniqueNameWithoutTrash_ReturnsFalse()
    {
        var item = new Item { Index = 513, UniqueName = "T5_SHOES_LEATHER_ROYAL" };

        ItemTrashClassifier.IsTrash(item).Should().BeFalse();
    }

    [Test]
    public void IsTrash_ShopSubCategoryIsTrash_ReturnsTrue()
    {
        var item = new Item
        {
            Index = 514,
            UniqueName = "T5_MISC_BAG",
            FullItemInformation = new SimpleItem { ShopSubCategory1 = "trash" }
        };

        ItemTrashClassifier.IsTrash(item).Should().BeTrue("el registro y la UI deben usar la misma definicion de basura");
    }

    [Test]
    public void IsTrashByIndex_UnknownIndex_ReturnsFalse()
    {
        ItemTrashClassifier.IsTrashByIndex(int.MaxValue).Should().BeFalse();
    }
}
```

Si `SimpleItem` no fuese el tipo concreto adecuado, leer `src\StatisticsAnalysisTool\Models\ItemsJsonModel\SimpleItem.cs` y `EquipmentItem.cs` y usar otro subtipo concreto de `ItemJsonObject` (la clase base es abstracta y no se puede instanciar).

- [ ] **Step 2: Correr el test para verificar que falla**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~ItemTrashClassifierTests"
```

Expected: error de compilación `CS0246: The type or namespace name 'ItemTrashClassifier' could not be found`.

- [ ] **Step 3: Implementar `ItemTrashClassifier`**

Crear `src\StatisticsAnalysisTool\Common\ItemTrashClassifier.cs`:

```csharp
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
```

- [ ] **Step 4: Correr el test para verificar que pasa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~ItemTrashClassifierTests"
```

Expected: `Con error!: 0, Superado: 5, Omitido: 0, Total: 5`.

- [ ] **Step 5: Delegar `ItemController.IsTrash` y `LoggingBindings.IsTrashItem`**

En `src\StatisticsAnalysisTool\Common\ItemController.cs:346-350`, reemplazar el cuerpo:

```csharp
public static bool IsTrash(int index)
{
    var item = GetItemByIndex(index);
    return (item != null && item.UniqueName.Contains("TRASH")) || item == null;
}
```

por:

```csharp
public static bool IsTrash(int index)
{
    return ItemTrashClassifier.IsTrashByIndex(index);
}
```

En `src\StatisticsAnalysisTool\EventLogging\LoggingBindings.cs:932-937`, reemplazar:

```csharp
private static bool IsTrashItem(Item item)
{
    return item is null
           || item.UniqueName?.Contains("TRASH", StringComparison.OrdinalIgnoreCase) == true
           || string.Equals(item.FullItemInformation?.ShopSubCategory1, "trash", StringComparison.OrdinalIgnoreCase);
}
```

por:

```csharp
private static bool IsTrashItem(Item item)
{
    return ItemTrashClassifier.IsTrash(item);
}
```

Verificar que `LoggingBindings.cs` ya tenga `using StatisticsAnalysisTool.Common;`; si no, agregarlo.

- [ ] **Step 6: Actualizar el test existente que fija el contrato viejo**

En `src\StatisticsAnalysisTool.UnitTests\Common\ItemControllerTests.cs`, el test `IsTrash_TryToGetNotExistItem_ReturnTrue` (línea ~103) fija el comportamiento que este task cambia a propósito. Leer el test completo y reescribirlo como:

```csharp
[Test]
public void IsTrash_TryToGetNotExistItem_ReturnFalse()
{
    // Un indice desconocido ya no se clasifica como basura: el loot con item
    // desconocido se conserva en el registro (defecto 3 del reporte de precision).
    ItemController.IsTrash(77).Should().BeFalse();
}
```

Ajustar el nombre y el `receivedItem` del test al estilo del archivo. Revisar si el resto del archivo depende del item de prueba `T5_TRASH` que usa ese test.

- [ ] **Step 7: Null-safety en `LootController.AddLootAsync`**

En `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:191-213` (estado verificado el 2026-12-05 11:10), el código actual es:

**El bloque de la restriccion de gremio (lineas 155-159) NO se toca**: va antes de todo lo de este step y queda intacto.

```csharp
var item = ItemController.GetItemByIndex(loot.ItemIndex);
...
var lootLoggerObject = new LootLoggerObject
{
    ...
    ItemId = item.Index,
    UniqueItemName = item.UniqueName,
    AverageEstMarketValue = item.AverageEstMarketValue,
    ClusterName = clusterName
};
```

`GetItemByIndex` devuelve `null` para índices desconocidos → `NullReferenceException` en `item.Index`, y en `SetNotificationAsync` (línea ~196) vía `OtherGrabbedLootNotificationFragment`. La excepción se pierde porque `AlbionParser.cs:26` despacha con fire-and-forget.

Reemplazar por:

```csharp
var item = ItemController.GetItemByIndex(loot.ItemIndex);
if (item is null)
{
    // Item desconocido: NO se descarta. Se registra con un nombre de fallback y
    // se contabiliza en los diagnosticos (Task 9) para medir cuanto loot queda
    // sin resolver.
    Log.Warning("[loot] Item desconocido, indice {ItemIndex}. Se registra con nombre de fallback.", loot.ItemIndex);
}

var lootedByUser = _trackingController.EntityController.GetEntity(loot.LootedByName);
var lootedFromUser = _trackingController.EntityController.GetEntity(loot.LootedFromName);
var clusterName = ClusterController.GetCurrentClusterDisplayName();

var notification = SetNotificationAsync(loot.LootedByName, loot.LootedFromName, lootedByUser?.Value?.Guild, lootedFromUser?.Value?.Guild, item, loot.Quantity);
```

y en `LootLoggerObject`:

```csharp
ItemId = item?.Index ?? loot.ItemIndex,
UniqueItemName = item?.UniqueName ?? $"UNKNOWN_ITEM_{loot.ItemIndex}",
AverageEstMarketValue = item?.AverageEstMarketValue ?? 0L,
```

- [ ] **Step 8: Null-safety en la notificación y en `LootedItem`**

En `src\StatisticsAnalysisTool\EventLogging\Notification\OtherGrabbedLootNotificationFragment.cs:10-22`, cambiar la firma para aceptar `Item` nulo y proteger el constructor:

```csharp
public OtherGrabbedLootNotificationFragment(string lootedByName, string lootedFromName, string lootedByGuild, string lootedFromGuild, Item item, int quantity)
{
    LootedByName = lootedByName;
    LootedByGuild = lootedByGuild;
    LootedFromName = lootedFromName;
    LootedFromGuild = lootedFromGuild;
    LocalizedName = item?.LocalizedName ?? string.Empty;
    Icon = item?.Icon;
    Quantity = quantity;
    AverageEstMarketValue = item?.AverageEstMarketValue ?? 0L;
    AverageEstMarketValueShortString = AverageEstMarketValue.ToShortNumberString();
    EstimatedMarketValueDisplayString = GetEstimatedMarketValueDisplayString(quantity, AverageEstMarketValue, AverageEstMarketValueShortString);
}
```

En `src\StatisticsAnalysisTool\EventLogging\LootedItem.cs:144-148`:

```csharp
public bool IsLootedPlayerMob => string.Equals(LootedFromName?.ToUpper(), "MOB");

public Item Item => ItemController.GetItemByIndex(ItemIndex);

public string Tooltip => $"{(Item?.LocalizedName ?? UniqueItemNameFallback)} - {(Item?.UniqueName ?? UniqueItemNameFallback)}\n\n{Quantity}x Looted from {LootedFromName} at {UtcPickupTime:dddd, MMMM d, yyyy h:mm tt}";
```

Agregar la propiedad auxiliar:

```csharp
private string UniqueItemNameFallback => $"UNKNOWN_ITEM_{ItemIndex}";
```

- [ ] **Step 9: Correr la suite completa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Con error!: 0`.

Checkpoint: registrar `"Task 3 OK - basura unificada, item desconocido conservado, null-safety en notificacion y LootedItem"`.

---

### Task 4: Thread-safety del estado de loot y del parser Photon

**Files:**
- Modify: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:28-41` (campos), `:202-203`, `:392`, `:411`, `:637-641`
- Modify: `src\StatisticsAnalysisTool.PhotonPackageParser\PhotonParser.cs:14`, `:258-323`
- Create (test): `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowConcurrencyTests.cs`

**Interfaces:**
- Consumes: `LootDeduplicationWindow` (creada en el Task 2), `Loot`.
- Produces: `LootController` con `private readonly Lock _sync = new();` protegiendo `_lootLoggerObjects`, `_lootLoggerObjectsForExport`, `_identifiedBodies` y el store de loot descubierto. `PhotonParser` con `private readonly Lock _segmentsLock = new();` protegiendo `_pendingSegments`.

- [ ] **Step 1: Escribir el test de concurrencia**

El test **no** usa reflexion sobre campos privados de `LootController`: el tipo interno de `_discoveredLoot` cambia en el Task 5 y un test atado a el se romperia. Se ejercita la clase publica `LootDeduplicationWindow`, que es la que se consulta desde varios hilos en produccion.

Crear `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowConcurrencyTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class LootDeduplicationWindowConcurrencyTests
{
    private static readonly DateTime T0 = new(2026, 5, 20, 12, 0, 0, DateTimeKind.Utc);

    private static Loot Mk(int itemIndex, int quantity, string lootedBy, DateTime utc)
    {
        return new Loot
        {
            ItemIndex = itemIndex,
            Quantity = quantity,
            LootedFromName = "Direboar@MOB",
            LootedByName = lootedBy,
            UtcPickupTime = utc
        };
    }

    [Test]
    public async Task Record_And_IsDuplicate_ConcurrentCalls_DoNotCorruptTheWindow()
    {
        var window = new LootDeduplicationWindow();
        const int count = 500;

        await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(() =>
        {
            var loot = Mk(1000 + (i % 50), 1, $"Player{i % 7}", T0.AddMilliseconds(i % 400));
            window.Record(loot);
            window.IsDuplicate(loot);
        })));

        window.Count.Should().BeLessThanOrEqualTo(count);
        window.IsDuplicate(Mk(9999, 1, "PlayerUnique", T0.AddHours(1))).Should().BeFalse();
    }

    [Test]
    public async Task Record_SameEntryFromManyThreads_IsDetectedAsDuplicate()
    {
        var window = new LootDeduplicationWindow();
        var loot = Mk(1841, 1, "PlayerOne", T0);

        window.Record(loot);

        var results = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() => window.IsDuplicate(loot))));

        results.Should().OnlyContain(x => x);
    }
}
```

- [ ] **Step 2: Correr el test y verificar que falla o es inestable**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~LootDeduplicationWindowConcurrencyTests"
```

Expected: con la ventana sin lock, `List<Loot>.Add` concurrente produce corrupcion de la lista o una excepcion. Si por azar pasa, repetir 10 veces: el objetivo es que el test **detecte** el problema antes del fix.

Si el Step 1 del Task 2 ya implemento la ventana con `Lock` interno (que es lo que hace el codigo del Task 2), este test pasa desde el principio: en ese caso el fix de este task es el lock que ya quedo puesto en el Task 2, y este task se limita a **proteger tambien el estado de `LootController`** con los pasos 3 y 4.

- [ ] **Step 3: Proteger el estado de `LootController`**

En `src\StatisticsAnalysisTool\Network\Manager\LootController.cs`, agregar el campo:

```csharp
private readonly Lock _sync = new();
```

y proteger cada mutación de las listas:

```csharp
public void SetIdentifiedBody(long objectId, string lootBody)
{
    lock (_sync)
    {
        if (_identifiedBodies.Any(x => x.ObjectId == objectId))
        {
            return;
        }

        _identifiedBodies.Add(new IdentifiedBody()
        {
            ObjectId = objectId,
            Name = lootBody
        });
    }
}
```

```csharp
public void AddDiscoveredItem(DiscoveredItem discoveredItem)
{
    lock (_sync)
    {
        if (_discoveredLoot.Any(x => x?.ObjectId == discoveredItem?.ObjectId))
        {
            return;
        }

        _discoveredLoot.Add(discoveredItem);
    }
}
```

```csharp
public void ResetLocalPlayerDiscoveredLoot()
{
    lock (_sync)
    {
        _discoveredLoot.Clear();
    }
}

public void ResetIdentifiedBodies()
{
    lock (_sync)
    {
        _identifiedBodies.Clear();
    }
}
```

En `AddLootAsync`, proteger el agregado de las dos listas (`:202-203`):

```csharp
lock (_sync)
{
    _lootLoggerObjects.Add(lootLoggerObject);
    _lootLoggerObjectsForExport.Add(lootLoggerObject);
}
```

En `AddKillDeathAsync` (`:322-323`) y en `ClearLootLogger` (`:303-304`) y `RemoveLootIfMoreThanLimitAsync` (`:255`), proteger también con el mismo lock.

**Deadlock check:** `AddLootAsync` llama a `await Application.Current.Dispatcher.InvokeAsync(...)` FUERA del lock. No mantener el lock mientras se espera al dispatcher. La sección `lock (_sync)` debe contener solo mutaciones de listas.

- [ ] **Step 4: Proteger `_pendingSegments` en `PhotonParser`**

En `src\StatisticsAnalysisTool.PhotonPackageParser\PhotonParser.cs`:

Agregar el campo:

```csharp
private readonly Lock _segmentsLock = new();
```

En `HandleSegmentedPayload` y `GetSegmentedPackage`, envolver el acceso a `_pendingSegments` con `lock (_segmentsLock)`. La forma final debe ser equivalente a:

```csharp
private void HandleSegmentedPayload(int startSequenceNumber, int totalLength, int fragmentLength, int fragmentOffset, byte[] source, ref int offset)
{
    SegmentedPackage segmentedPackage = GetSegmentedPackage(startSequenceNumber, totalLength);

    if (fragmentOffset < 0 || fragmentLength <= 0 || fragmentOffset > segmentedPackage.TotalLength)
    {
        RemovePendingSegment(startSequenceNumber);
        return;
    }

    if (fragmentLength > segmentedPackage.TotalLength - fragmentOffset)
    {
        RemovePendingSegment(startSequenceNumber);
        return;
    }

    if (offset < 0 || offset > source.Length || fragmentLength > source.Length - offset)
    {
        RemovePendingSegment(startSequenceNumber);
        return;
    }

    lock (_segmentsLock)
    {
        Buffer.BlockCopy(source, offset, segmentedPackage.TotalPayload, fragmentOffset, fragmentLength);
        offset += fragmentLength;

        var fragmentEnd = fragmentOffset + fragmentLength;
        for (var index = fragmentOffset; index < fragmentEnd; index++)
        {
            if (segmentedPackage.ReceivedBytes[index])
            {
                continue;
            }

            segmentedPackage.ReceivedBytes[index] = true;
            segmentedPackage.ReceivedBytesCount++;
        }
    }

    if (segmentedPackage.ReceivedBytesCount >= segmentedPackage.TotalLength)
    {
        RemovePendingSegment(startSequenceNumber);
        HandleFinishedSegmentedPackage(segmentedPackage.TotalPayload);
    }
}

private SegmentedPackage GetSegmentedPackage(int startSequenceNumber, int totalLength)
{
    lock (_segmentsLock)
    {
        if (_pendingSegments.TryGetValue(startSequenceNumber, out SegmentedPackage? existing) && existing != null)
        {
            if (existing.TotalLength != totalLength)
            {
                _pendingSegments.Remove(startSequenceNumber);
                existing = new SegmentedPackage(totalLength);
                _pendingSegments[startSequenceNumber] = existing;
            }

            return existing;
        }

        var created = new SegmentedPackage(totalLength);
        _pendingSegments[startSequenceNumber] = created;
        return created;
    }
}

private void RemovePendingSegment(int startSequenceNumber)
{
    lock (_segmentsLock)
    {
        _pendingSegments.Remove(startSequenceNumber);
    }
}
```

- [ ] **Step 5: Correr los tests de concurrencia**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~ConcurrencyTests"
```

Expected: `Con error!: 0`.

Checkpoint: registrar `"Task 4 OK - LootController y PhotonParser con estado protegido por lock"`.

---

### Task 5: `DiscoveredLootStore` — tolerar el reciclado de ObjectId

**Files:**
- Create: `src\StatisticsAnalysisTool\Network\Manager\DiscoveredLootStore.cs`
- Modify: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:37` (campo `_discoveredLoot`), `:385-397` (`SetIdentifiedBody`), `:404-412` (`AddDiscoveredItem`), `:427-432` y `:465-469` (lookups), `:521-529` (resets)
- Modify: `src\StatisticsAnalysisTool\Network\Handler\ChangeClusterResponseHandler.cs:15`
- Create (test): `src\StatisticsAnalysisTool.UnitTests\Network\Manager\DiscoveredLootStoreTests.cs`

**Interfaces:**
- Consumes: `DiscoveredItem` (`StatisticsAnalysisTool.Models.NetworkModel.DiscoveredItem`) con `ObjectId` (long), `ItemIndex` (int), `Quantity` (int).
- Produces:
  - `public sealed class DiscoveredLootStore` en `StatisticsAnalysisTool.Network.Manager`.
  - `public DiscoveredLootStore(int capacity = 512)`
  - `public bool TryAdd(DiscoveredItem item)` — `true` si se AGREGÓ una entrada nueva; `false` si reemplazó una existente con el mismo `ObjectId`.
  - `public DiscoveredItem? Find(long objectId)`
  - `public int Count`
  - `public void Clear()`

- [ ] **Step 1: Escribir el test que falla**

Crear `src\StatisticsAnalysisTool.UnitTests\Network\Manager\DiscoveredLootStoreTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class DiscoveredLootStoreTests
{
    private static DiscoveredItem Mk(long objectId, int itemIndex)
    {
        return new DiscoveredItem
        {
            ObjectId = objectId,
            ItemIndex = itemIndex,
            Quantity = 1
        };
    }

    [Test]
    public void TryAdd_NewObjectId_StoresAndReturnsTrue()
    {
        var store = new DiscoveredLootStore();

        store.TryAdd(Mk(437, 1521)).Should().BeTrue();
        store.Count.Should().Be(1);
        store.Find(437).ItemIndex.Should().Be(1521);
    }

    [Test]
    public void TryAdd_RecycledObjectId_ReplacesTheOldEntry()
    {
        var store = new DiscoveredLootStore();
        store.TryAdd(Mk(437, 1521));

        store.TryAdd(Mk(437, 9999)).Should().BeFalse("el ObjectId fue reciclado: la entrada nueva reemplaza a la vieja");

        store.Count.Should().Be(1);
        store.Find(437).ItemIndex.Should().Be(9999, "la entrada nueva debe ganar, si no el pickup se resuelve contra el item viejo");
    }

    [Test]
    public void Find_UnknownObjectId_ReturnsNull()
    {
        var store = new DiscoveredLootStore();

        store.Find(123).Should().BeNull();
    }

    [Test]
    public void TryAdd_OverCapacity_EvictsTheOldestEntry()
    {
        var store = new DiscoveredLootStore(capacity: 4);

        for (var i = 1; i <= 6; i++)
        {
            store.TryAdd(Mk(i, 1000 + i));
        }

        store.Count.Should().BeLessThanOrEqualTo(4);
        store.Find(1).Should().BeNull("la entrada mas vieja se expulsa");
        store.Find(6).Should().NotBeNull();
    }

    [Test]
    public void Clear_EmptiesTheStore()
    {
        var store = new DiscoveredLootStore();
        store.TryAdd(Mk(1, 1000));

        store.Clear();

        store.Count.Should().Be(0);
    }

    [Test]
    public async Task TryAdd_ConcurrentCalls_KeepTheStoreConsistent()
    {
        var store = new DiscoveredLootStore();
        const int count = 500;

        await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(() => store.TryAdd(Mk(i + 1, 1000 + i)))));

        store.Count.Should().Be(count);
        store.Find(1).Should().NotBeNull();
        store.Find(count).Should().NotBeNull();
    }
}
```

- [ ] **Step 2: Correr el test para verificar que falla**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~DiscoveredLootStoreTests"
```

Expected: error de compilación `CS0246: The type or namespace name 'DiscoveredLootStore' could not be found`.

- [ ] **Step 3: Implementar `DiscoveredLootStore`**

Crear `src\StatisticsAnalysisTool\Network\Manager\DiscoveredLootStore.cs`:

```csharp
using StatisticsAnalysisTool.Models.NetworkModel;
using System.Collections.Generic;
using System.Threading;

namespace StatisticsAnalysisTool.Network.Manager;

/// <summary>
/// Estado del loot descubierto (items que el servidor anuncia con un ObjectId y
/// que despues aparecen en un slot de contenedor).
///
/// Antes vivia en una List&lt;DiscoveredItem&gt; dentro de LootController con dos
/// problemas:
///   - AddDiscoveredItem DESCARTABA el item nuevo si el ObjectId ya existia.
///     Como el servidor recicla los ObjectId (en las trazas del repo se ven
///     430, 432, 433, 436, 437, 438 y negativos -28..-33), el item nuevo nunca
///     se registraba y el pickup se perdia en silencio.
///   - La lista no se depuraba hasta cambiar de cluster.
///
/// Ahora: el item nuevo REEMPLAZA al viejo con el mismo ObjectId, y las entradas
/// mas viejas se expulsan por capacidad.
/// </summary>
public sealed class DiscoveredLootStore
{
    private readonly int _capacity;
    private readonly Dictionary<long, DiscoveredItem> _byObjectId = [];
    private readonly Queue<long> _insertionOrder = new();

    // El store se consulta desde los hilos de captura de red.
    private readonly Lock _sync = new();

    public DiscoveredLootStore(int capacity = 512)
    {
        _capacity = capacity > 0 ? capacity : 1;
    }

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _byObjectId.Count;
            }
        }
    }

    /// <summary>
    /// Agrega el item. Devuelve true si el ObjectId era nuevo, false si se
    /// reemplazo una entrada previa con el mismo ObjectId.
    /// </summary>
    public bool TryAdd(DiscoveredItem item)
    {
        if (item is null)
        {
            return false;
        }

        lock (_sync)
        {
            var isNew = !_byObjectId.ContainsKey(item.ObjectId);

            if (!isNew)
            {
                _byObjectId[item.ObjectId] = item;
                return false;
            }

            _byObjectId[item.ObjectId] = item;
            _insertionOrder.Enqueue(item.ObjectId);

            while (_insertionOrder.Count > _capacity)
            {
                var oldest = _insertionOrder.Dequeue();
                _byObjectId.Remove(oldest);
            }

            return true;
        }
    }

    public DiscoveredItem? Find(long objectId)
    {
        lock (_sync)
        {
            return _byObjectId.GetValueOrDefault(objectId);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _byObjectId.Clear();
            _insertionOrder.Clear();
        }
    }
}
```

- [ ] **Step 4: Correr el test para verificar que pasa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~DiscoveredLootStoreTests"
```

Expected: `Con error!: 0, Superado: 6, Omitido: 0, Total: 6`.

- [ ] **Step 5: Usar el store en `LootController`**

En `src\StatisticsAnalysisTool\Network\Manager\LootController.cs`:

Cambiar el campo:

```csharp
private readonly List<DiscoveredItem> _discoveredLoot = [];
```

por:

```csharp
private readonly DiscoveredLootStore _discoveredLoot = new();
```

Reemplazar `AddDiscoveredItem`:

```csharp
public void AddDiscoveredItem(DiscoveredItem discoveredItem)
{
    lock (_sync)
    {
        _discoveredLoot.TryAdd(discoveredItem);
    }
}
```

Reemplazar los dos lookups por `Find`. El store ya es thread-safe por si mismo (lock interno en el codigo del Step 3), asi que **no** hace falta tomar el lock del controller para leerlo:

En `AddNewLocalPlayerLootAsync` (~línea 427):

```csharp
var lootedItem = _discoveredLoot.Find(itemObjectId);
```

En la sobrecarga por `IReadOnlyCollection<long>` (~línea 465):

```csharp
var lootedItem = _discoveredLoot.Find(itemObjectId);
```

Reemplazar `ResetLocalPlayerDiscoveredLoot`:

```csharp
public void ResetLocalPlayerDiscoveredLoot()
{
    lock (_sync)
    {
        _discoveredLoot.Clear();
    }
}
```

Aplicar el mismo lock en los dos lookups para no leer una estructura mutándose:

```csharp
DiscoveredItem? lootedItem;
lock (_sync)
{
    lootedItem = _discoveredLoot.Find(itemObjectId);
}
```

- [ ] **Step 6: El mismo tratamiento para `_identifiedBodies`**

`SetIdentifiedBody` (`LootController.cs:385`) hoy ignora el body nuevo si el ObjectId ya existe, lo que deja el `LootedFromName` pegado al corpse anterior. Reemplazar la lista por un `Dictionary<long, IdentifiedBody>` y hacer que el body nuevo gane:

```csharp
private readonly Dictionary<long, IdentifiedBody> _identifiedBodies = [];

public void SetIdentifiedBody(long objectId, string lootBody)
{
    lock (_sync)
    {
        _identifiedBodies[objectId] = new IdentifiedBody()
        {
            ObjectId = objectId,
            Name = lootBody
        };
    }
}
```

Y en `TryGetLocalPlayerCurrentBodyLoot` (~línea 492):

```csharp
IdentifiedBody identifiedBody;
lock (_sync)
{
    if (!_identifiedBodies.TryGetValue(_currentItemContainer?.ObjectId ?? 0, out identifiedBody))
    {
        return false;
    }
}
```

Revisar que `IdentifiedBody` (struct) quede inicializada en el camino `false`: `identifiedBody = default;` antes del lock.

- [ ] **Step 7: Limpiar el store también al cambiar de cluster**

En `src\StatisticsAnalysisTool\Network\Handler\ChangeClusterResponseHandler.cs:15`, hoy solo se limpia el store del `DungeonController`. Agregar:

```csharp
trackingController.LootController.ResetLocalPlayerDiscoveredLoot();
trackingController.LootController.ResetIdentifiedBodies();
```

- [ ] **Step 8: Correr la suite completa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Con error!: 0`.

Checkpoint: registrar `"Task 5 OK - ObjectId reciclado tolerado en loot descubierto y cuerpos identificados"`.

---

### Task 6: Pickups pendientes cuando el body todavía no está resuelto

**Files:**
- Modify: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:385-397` (`SetIdentifiedBody`), `:414-499` (`AddNewLocalPlayerLootAsync` y `TryGetLocalPlayerCurrentBodyLoot`)
- Modify: `src\StatisticsAnalysisTool\Network\Handler\NewLootEventHandler.cs:9-17`
- Create (test): `src\StatisticsAnalysisTool.UnitTests\Network\Manager\PendingLocalLootTests.cs`

**Interfaces:**
- Consumes: `DiscoveredLootStore`, `DiscoveredItem`, `Loot`.
- Produces:
  - `public sealed class PendingLocalLootQueue` en `StatisticsAnalysisTool.Network.Manager`.
  - `public PendingLocalLootQueue(TimeSpan expiration)`
  - `public void Enqueue(long bodyObjectId, DiscoveredItem item, DateTime enqueuedUtc)`
  - `public IReadOnlyList<(long BodyObjectId, DiscoveredItem Item)> Drain(long bodyObjectId)` — saca y devuelve las entradas pendientes de ese body.
  - `public int ExpiredCount` — cantidad de entradas que vencieron (se contabiliza en el Task 9).

- [ ] **Step 1: Escribir el test que falla**

Crear `src\StatisticsAnalysisTool.UnitTests\Network\Manager\PendingLocalLootTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using System;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class PendingLocalLootTests
{
    private static DiscoveredItem Mk(long objectId, int itemIndex)
    {
        return new DiscoveredItem
        {
            ObjectId = objectId,
            ItemIndex = itemIndex,
            Quantity = 1
        };
    }

    [Test]
    public void Drain_BodyWithoutPendingLoot_ReturnsEmpty()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));

        queue.Drain(999).Should().BeEmpty();
    }

    [Test]
    public void Drain_BodyWithPendingLoot_ReturnsThePendingItem()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));
        queue.Enqueue(437, Mk(437, 1521), DateTime.UtcNow);

        var drained = queue.Drain(437);

        drained.Should().HaveCount(1);
        drained[0].Item.ItemIndex.Should().Be(1521);
    }

    [Test]
    public void Drain_OnlyReturnsTheRequestedBody()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));
        queue.Enqueue(437, Mk(437, 1521), DateTime.UtcNow);
        queue.Enqueue(438, Mk(438, 1522), DateTime.UtcNow);

        queue.Drain(437).Should().HaveCount(1);
        queue.Drain(438).Should().HaveCount(1);
        queue.Drain(439).Should().BeEmpty();
    }

    [Test]
    public void Enqueue_ExpiredEntry_IsNotDrained()
    {
        var queue = new PendingLocalLootQueue(TimeSpan.FromSeconds(30));
        queue.Enqueue(437, Mk(437, 1521), DateTime.UtcNow.AddSeconds(-60));

        queue.Drain(437).Should().BeEmpty();
    }
}
```

- [ ] **Step 2: Correr el test para verificar que falla**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~PendingLocalLootTests"
```

Expected: error de compilación `CS0246: The type or namespace name 'PendingLocalLootQueue' could not be found`.

- [ ] **Step 3: Implementar `PendingLocalLootQueue`**

Crear `src\StatisticsAnalysisTool\Network\Manager\PendingLocalLootQueue.cs`:

```csharp
using StatisticsAnalysisTool.Models.NetworkModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StatisticsAnalysisTool.Network.Manager;

/// <summary>
/// Pickups del jugador local que llegaron antes de que se identificara el cuerpo
/// ("body") del que salieron.
///
/// El evento NewLoot (que trae el nombre del cuerpo) y la operacion
/// InventoryMoveItem (que trae el slot del contenedor) van por canales distintos y
/// no tienen orden garantizado. Si la operacion llega primero, el cuerpo todavia
/// no esta identificado, el loot se descartaba en silencio, y con esto queda
/// encolado hasta que el cuerpo llega.
/// </summary>
public sealed class PendingLocalLootQueue
{
    private readonly TimeSpan _expiration;
    private readonly List<(long BodyObjectId, DiscoveredItem Item, DateTime EnqueuedUtc)> _pending = [];

    public PendingLocalLootQueue(TimeSpan expiration)
    {
        _expiration = expiration;
    }

    public int Count => _pending.Count;

    public int ExpiredCount { get; private set; }

    public void Enqueue(long bodyObjectId, DiscoveredItem item, DateTime enqueuedUtc)
    {
        if (item is null)
        {
            return;
        }

        _pending.Add((bodyObjectId, item, enqueuedUtc));
        RemoveExpired(enqueuedUtc);
    }

    /// <summary>
    /// Saca y devuelve las entradas pendientes del cuerpo indicado.
    /// </summary>
    public IReadOnlyList<(long BodyObjectId, DiscoveredItem Item)> Drain(long bodyObjectId)
    {
        RemoveExpired(DateTime.UtcNow);

        var matching = _pending.Where(x => x.BodyObjectId == bodyObjectId).ToList();
        _pending.RemoveAll(x => x.BodyObjectId == bodyObjectId);

        return matching.Select(x => (x.BodyObjectId, x.Item)).ToList();
    }

    public void Clear()
    {
        _pending.Clear();
    }

    private void RemoveExpired(DateTime referenceUtc)
    {
        var cutoff = referenceUtc - _expiration;
        var expiredCount = _pending.RemoveAll(x => x.EnqueuedUtc < cutoff);
        if (expiredCount > 0)
        {
            ExpiredCount += expiredCount;
        }
    }
}
```

- [ ] **Step 4: Correr el test para verificar que pasa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~PendingLocalLootTests"
```

Expected: `Con error!: 0, Superado: 4, Omitido: 0, Total: 4`.

- [ ] **Step 5: Encolar en vez de descartar cuando el cuerpo no está identificado**

En `src\StatisticsAnalysisTool\Network\Manager\LootController.cs`, agregar el campo:

```csharp
private readonly PendingLocalLootQueue _pendingLocalLoot = new(TimeSpan.FromSeconds(30));
```

En `AddNewLocalPlayerLootAsync` (la sobrecarga de un slot, ~línea 414), reemplazar el bloque:

```csharp
if (!TryGetLocalPlayerCurrentBodyLoot(containerGuid, userInteractGuid, out var identifiedBody))
{
    return;
}
```

por:

```csharp
if (!TryGetLocalPlayerCurrentBodyLoot(containerGuid, userInteractGuid, out var identifiedBody))
{
    // Todavia no se identifico el cuerpo: el pickup queda encolado hasta que
    // NewLoot (SetIdentifiedBody) lo resuelva. Antes se perdia en silencio.
    var pendingItem = GetPendingItemForSlot(containerSlot);
    if (pendingItem != null && _currentItemContainer?.ObjectId is { } bodyObjectId)
    {
        _pendingLocalLoot.Enqueue(bodyObjectId, pendingItem, DateTime.UtcNow);
    }

    return;
}
```

Agregar el helper:

```csharp
private DiscoveredItem? GetPendingItemForSlot(int containerSlot)
{
    var itemObjectId = GetItemObjectIdFromContainer(containerSlot);
    if (itemObjectId == 0)
    {
        return null;
    }

    lock (_sync)
    {
        return _discoveredLoot.Find(itemObjectId);
    }
}
```

- [ ] **Step 6: Drenar la cola cuando llega el cuerpo**

En `SetIdentifiedBody`, al final del lock, drenar y registrar:

```csharp
public void SetIdentifiedBody(long objectId, string lootBody)
{
    List<(long BodyObjectId, DiscoveredItem Item)> drained;

    lock (_sync)
    {
        _identifiedBodies[objectId] = new IdentifiedBody()
        {
            ObjectId = objectId,
            Name = lootBody
        };

        drained = _pendingLocalLoot.Drain(objectId).ToList();
    }

    foreach (var pending in drained)
    {
        _ = AddLootAsync(new Loot
        {
            IsSilver = false,
            IsTrash = false,
            ItemIndex = pending.Item.ItemIndex,
            LootedByName = _trackingController?.EntityController?.LocalUserData?.Username,
            LootedFromName = MobController.IsMob(lootBody) ? LocalizationController.Translation("MOB") : lootBody,
            Quantity = pending.Item.Quantity
        });
    }
}
```

Nota: `Drain` devuelve `IReadOnlyList<(long, DiscoveredItem)>`; para llamar `.ToList()` hace falta `using System.Linq;` en el archivo (ya está).

- [ ] **Step 7: Limpiar la cola al cambiar de cluster**

En `src\StatisticsAnalysisTool\Network\Handler\ChangeClusterResponseHandler.cs`, agregar `trackingController.LootController.ResetPendingLocalLoot();` y el método correspondiente en `LootController`:

```csharp
public void ResetPendingLocalLoot()
{
    lock (_sync)
    {
        _pendingLocalLoot.Clear();
    }
}
```

- [ ] **Step 8: Correr la suite completa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Con error!: 0`.

Checkpoint: registrar `"Task 6 OK - pickups sin body resuelto quedan encolados y se recuperan"`.

---

### Task 7: Timestamp del servidor (deteccion automatica + captura en juego)

> **La captura en juego NO la puedo hacer yo**: no puedo ejecutar ni jugar Albion Online. El task quedo rediseñado para que no dependa de una captura previa: la deteccion es automatica por rango (dato verificado en las trazas del repo) y la implementacion loguea la clave detectada, de modo que la primera sesion de juego normal del constructor confirma la clave sola. El Step 3 es solo dejar constancia escrita de lo que ya muestra ese log.

**Files:**
- Create: `src\StatisticsAnalysisTool\Common\ServerTimestampDetector.cs`
- Create: `src\StatisticsAnalysisTool\Enumerations\LootTimestampSource.cs`
- Create: `docs\scribbles\loot_event_parameters.txt`
- Modify: `src\StatisticsAnalysisTool\Models\NetworkModel\Loot.cs:8`
- Modify: `src\StatisticsAnalysisTool\Network\Events\GrabbedLootEvent.cs:22-66`
- Modify: `src\StatisticsAnalysisTool\Models\LootLoggerObject.cs:63-113`
- Modify: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs:200-213`

**Interfaces:**
- Consumes: `Dictionary<byte, object>` de parámetros del evento.
- Produces:
  - `Loot.ServerTimestampInternal` (`long?`, `init`).
  - `Loot.TimestampSource` (`LootTimestampSource`, enum `ParseTime` | `ServerEvent`).
  - `LootLoggerObject.ServerTimestampInternal` (`long?`) y `schema_version` = 3 en el export JSON.

- [ ] **Step 1: Implementar deteccion automatica por rango (NO requiere captura previa)**

**Yo no puedo hacer la captura en juego**: no puedo ejecutar ni jugar Albion Online, asi que no voy a inventar el valor de la clave. En vez de bloquear el task, la deteccion se hace por **rango** (dato ya verificado en el repo) y la implementacion **loguea la clave detectada** para que la primera sesion en juego la confirme sola.

Dato verificado: los timestamps de servidor que aparecen en las trazas del repo estan todos en el rango 6.3e17:

- `docs\scribbles\chests_event_analysis.txt:113` -> `12:637993835486478759` (evAttachItemContainer)
- `src\StatisticsAnalysisTool\Network\EventCodes.cs:400` -> `2:637927794424868192` (UpdateLootChestEvent)

Los demas valores del evento de loot son chicos: `ObjectId` (424, 6436), `ItemIndex` (1841), `Quantity` (1, 1550115). El unico numero grande es el timestamp.

Crear `src\StatisticsAnalysisTool\Common\ServerTimestampDetector.cs`:

```csharp
using System;
using System.Collections.Generic;

namespace StatisticsAnalysisTool.Common;

/// <summary>
/// Detecta el timestamp de servidor dentro de los parametros de un evento Photon.
///
/// El timestamp de servidor es un tick monotono de ~6.3e17 (verificado en las
/// trazas del repo: 637993835486478759 en evAttachItemContainer y
/// 637927794424868192 en UpdateLootChestEvent). Los demas valores del evento de
/// loot (ObjectId, ItemIndex, Quantity) son chicos, asi que un long por encima
/// de 1e15 es el timestamp.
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

            // Si hay mas de un candidato, se queda con el mas bajo: el timestamp
            // del evento es el primero del paquete.
            if (best is null || candidate.Value < best.Value)
            {
                best = candidate;
                bestKey = key;
            }
        }

        return (best, bestKey);
    }
}
```

- [ ] **Step 2: Instrumentar la deteccion para que la captura en juego confirme la clave**

En `src\StatisticsAnalysisTool\Network\Events\GrabbedLootEvent.cs`, despues de leer los parametros:

```csharp
var (serverTimestamp, serverTimestampKey) = ServerTimestampDetector.Detect(parameters);
if (serverTimestamp.HasValue)
{
    // La clave detectada se loguea para que una captura en juego confirme
    // cual es. Ver docs/scribbles/loot_event_parameters.txt.
    Log.Debug("[loot] OtherGrabbedLoot con timestamp de servidor {Timestamp} en la clave {Key}", serverTimestamp, serverTimestampKey);
}
```

Con esto, la primera vez que se juegue con el tracking prendido, el log dice la clave exacta. **Eso es la captura**: no hace falta una sesion de preparacion, la sesion de juego normal la produce sola.

- [ ] **Step 3: Guardar la captura**

La app imprime el mapa de cada evento en la consola de debug (`DebugConsole.LogEvent`, `src\StatisticsAnalysisTool.Diagnostics\DebugConsole.cs:234`, formato `EVENT [256]... - map[...]`). Copiar la linea del evento 256 a `docs\scribbles\loot_event_parameters.txt` con este formato:

```
# Parametros reales de OtherGrabbedLoot
LOOT:   map[<copia literal de la consola>]
SILVER: map[<copia literal de la consola>]

# Timestamp de servidor detectado por ServerTimestampDetector: SI (clave <N>) / NO
# Valor visto: <V>
# Rango de valores vistos en la sesion: <min> - <max>
```

Si el log dice `[loot] OtherGrabbedLoot con timestamp de server ... en la clave N`, ya esta confirmado y el Task 7 esta cerrado. Si dice que NO hay timestamp, el item va con `ParseTime` y el resto del plan no cambia.

- [ ] **Step 4: Agregar el timestamp al modelo `Loot`**

En `src\StatisticsAnalysisTool\Models\NetworkModel\Loot.cs`, agregar:

```csharp
public long? ServerTimestampInternal { get; init; }

public LootTimestampSource TimestampSource { get; init; } = LootTimestampSource.ParseTime;
```

y crear `src\StatisticsAnalysisTool\Enumerations\LootTimestampSource.cs`:

```csharp
namespace StatisticsAnalysisTool.Enumerations;

public enum LootTimestampSource
{
    /// <summary>La hora came de DateTime.UtcNow en el momento del parseo.</summary>
    ParseTime = 0,

    /// <summary>La hora came del timestamp del servidor que trae el evento.</summary>
    ServerEvent = 1
}
```

- [ ] **Step 5: Leer el timestamp del evento**

En `src\StatisticsAnalysisTool\Network\Events\GrabbedLootEvent.cs`, agregar el campo y usarlo en la construccion del `Loot`. La clave la decide `ServerTimestampDetector` (Step 1), no una constante inventada:

```csharp
private long? _serverTimestampInternal;

public GrabbedLootEvent(Dictionary<byte, object> parameters)
{
    try
    {
        // Timestamp del servidor: lo detecta ServerTimestampDetector por rango
        // (ver docs/scribbles/loot_event_parameters.txt para la captura que
        // confirma la clave). Es un tick monotono, NO un epoch unix: sirve para
        // ORDENAR, no para construir una DateTime.
        var (serverTimestamp, _) = ServerTimestampDetector.Detect(parameters);
        _serverTimestampInternal = serverTimestamp;
        ...
    }
}
```

Y en la construcción del `Loot`:

```csharp
Loot = new Loot()
{
    LootedFromName = _lootedFromName,
    IsTrash = ItemController.IsTrash(_itemIndex) && !_isSilver,
    ItemIndex = _itemIndex,
    LootedByName = _looterByName,
    IsSilver = _isSilver,
    Quantity = _quantity,
    ServerTimestampInternal = _serverTimestampInternal,
    TimestampSource = _serverTimestampInternal.HasValue ? LootTimestampSource.ServerEvent : LootTimestampSource.ParseTime
};
```

- [ ] **Step 6: Propagar al registro y al export**

En `LootController.AddLootAsync`, al construir el `LootLoggerObject`, agregar:

```csharp
ServerTimestampInternal = loot.ServerTimestampInternal,
```

En `src\StatisticsAnalysisTool\Models\LootLoggerObject.cs`, agregar la propiedad:

```csharp
public long? ServerTimestampInternal { get; set; }
```

y en `GetJsonOutputObject()`, en la rama de loot, agregar el campo:

```csharp
server_timestamp = ServerTimestampInternal,
```

y subir la versión del schema en `LootController.GetLootLoggerObjectsAsJson()`:

```csharp
schema_version = 3,
```

**No tocar el CSV** (contrato con ao-loot-logger-viewer).

- [ ] **Step 7: Correr la suite completa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Con error!: 0`.

Checkpoint: registrar `"Task 7 OK - timestamp de servidor: <SI con clave N / NO, se usa hora de parseo>. Captura en docs/scribbles/loot_event_parameters.txt"`.

---

### Task 8: Reensamblado de fragmentos IP en el proveedor Sockets

**Files:**
- Create: `src\StatisticsAnalysisTool\Network\PacketProviders\Ipv4FragmentReassembler.cs`
- Modify: `src\StatisticsAnalysisTool\Network\PacketProviders\SocketsPacketProvider.cs:193-275` (`ProcessIPv4`), `:277-336` (`ProcessIPv6`)
- Modify: `src\StatisticsAnalysisTool\Network\PacketProviders\LibpcapPacketProvider.cs:292-420`
- Create (test): `src\StatisticsAnalysisTool.UnitTests\Network\PacketProviders\Ipv4FragmentReassemblerTests.cs`

**Interfaces:**
- Consumes: cabeceras IPv4 crudas (`ReadOnlySpan<byte>`) con `FragmentOffset`, `HasMoreFragments`, `Identification`, `Protocol`, `HeaderLength`, `PayloadLength`.
- Produces:
  - `public sealed class Ipv4FragmentReassembler` en `StatisticsAnalysisTool.Network.PacketProviders`.
  - `public Ipv4FragmentReassembler(int maxPendingPackages = 256, TimeSpan? timeout = null)`
  - `public byte[]? AddFragment(string sourceIp, string destinationIp, ushort identification, byte protocol, int fragmentOffset, bool hasMoreFragments, ReadOnlySpan<byte> payload)` — devuelve el payload reensamblado cuando el datagrama queda completo, `null` si todavía falta.
  - `public int PendingCount`
  - `public void Clear()`
  - `public static bool TryReadIpv4Header(ReadOnlySpan<byte> bytes, out Ipv4HeaderInfo header)`

- [ ] **Step 1: Escribir el test que falla**

Crear `src\StatisticsAnalysisTool.UnitTests\Network\PacketProviders\Ipv4FragmentReassemblerTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Network.PacketProviders;
using System;

namespace StatisticsAnalysisTool.UnitTests.Network.PacketProviders;

[TestFixture]
public class Ipv4FragmentReassemblerTests
{
    [Test]
    public void AddFragment_Incomplete_ReturnsNull()
    {
        var reassembler = new Ipv4FragmentReassembler();

        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });

        result.Should().BeNull();
        reassembler.PendingCount.Should().Be(1);
    }

    [Test]
    public void AddFragment_AllFragments_ReturnsReassembledPayload()
    {
        var reassembler = new Ipv4FragmentReassembler();

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });

        result.Should().NotBeNull();
        result.Should().Equal(1, 2, 3, 4, 5, 6);
        reassembler.PendingCount.Should().Be(0);
    }

    [Test]
    public void AddFragment_OutOfOrderFragments_ReturnsReassembledPayload()
    {
        var reassembler = new Ipv4FragmentReassembler();

        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });
        result.Should().BeNull("falta el primer fragmento");

        result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        result.Should().NotBeNull();
        result.Should().Equal(1, 2, 3, 4, 5, 6);
    }

    [Test]
    public void AddFragment_DifferentIdentification_IsADifferentDatagram()
    {
        var reassembler = new Ipv4FragmentReassembler();

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 5678, 17, 4, false, new byte[] { 5, 6 });

        result.Should().BeNull("son datagramas distintos");
    }

    [Test]
    public void AddFragment_ExpiredFragment_IsDropped()
    {
        var reassembler = new Ipv4FragmentReassembler(timeout: TimeSpan.FromMilliseconds(1));

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        System.Threading.Thread.Sleep(20);
        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });

        result.Should().BeNull();
    }
}
```

- [ ] **Step 2: Correr el test para verificar que falla**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~Ipv4FragmentReassemblerTests"
```

Expected: error de compilación `CS0246: The type or namespace name 'Ipv4FragmentReassembler' could not be found`.

- [ ] **Step 3: Implementar `Ipv4FragmentReassembler`**

Crear `src\StatisticsAnalysisTool\Network\PacketProviders\Ipv4FragmentReassembler.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace StatisticsAnalysisTool.Network.PacketProviders;

/// <summary>
/// Reensamblado de fragmentos IPv4 para datagramas UDP.
///
/// El proveedor SocketsPacketProvider descartaba TODO paquete fragmentado
/// (SocketsPacketProvider.cs:216), de modo que cualquier datagrama de Photon que
/// superara el MTU del camino se perdia entero. El proveedor LibpcapPacketProvider
/// ya tenia un reensamblado propio (LibpcapPacketProvider.cs:292-420); esta clase
/// es esa logica extraida, compartida por los dos proveedores.
///
/// Es thread-safe: los dos proveedores pueden recibir desde varios hilos.
/// </summary>
public sealed class Ipv4FragmentReassembler
{
    private const int MaxIPv4PayloadLength = 65535;

    private readonly int _maxPendingPackages;
    private readonly TimeSpan _timeout;
    private readonly Lock _sync = new();
    private readonly Dictionary<FragmentKey, FragmentBuffer> _pending = [];

    public Ipv4FragmentReassembler(int maxPendingPackages = 256, TimeSpan? timeout = null)
    {
        _maxPendingPackages = maxPendingPackages > 0 ? maxPendingPackages : 1;
        _timeout = timeout ?? TimeSpan.FromSeconds(15);
    }

    public int PendingCount
    {
        get
        {
            lock (_sync)
            {
                return _pending.Count;
            }
        }
    }

    /// <summary>
    /// Agrega un fragmento. Devuelve el payload reensamblado cuando el datagrama
    /// queda completo, o null si todavia falta algun fragmento.
    /// </summary>
    public byte[]? AddFragment(
        string sourceIp,
        string destinationIp,
        ushort identification,
        byte protocol,
        int fragmentOffset,
        bool hasMoreFragments,
        ReadOnlySpan<byte> payload)
    {
        if (fragmentOffset < 0 || payload.Length <= 0 || payload.Length > MaxIPv4PayloadLength - fragmentOffset)
        {
            return null;
        }

        lock (_sync)
        {
            RemoveExpired();

            var key = new FragmentKey(sourceIp, destinationIp, identification, protocol);
            if (!_pending.TryGetValue(key, out var buffer))
            {
                buffer = new FragmentBuffer();
                _pending[key] = buffer;
            }

            buffer.LastSeenUtc = DateTime.UtcNow;

            if (!hasMoreFragments)
            {
                buffer.TotalLength = fragmentOffset + payload.Length;
            }

            payload.CopyTo(buffer.Payload.AsSpan(fragmentOffset));

            var fragmentEnd = fragmentOffset + payload.Length;
            for (var index = fragmentOffset; index < fragmentEnd; index++)
            {
                if (buffer.ReceivedBytes[index])
                {
                    continue;
                }

                buffer.ReceivedBytes[index] = true;
                buffer.ReceivedBytesCount++;
            }

            if (buffer.TotalLength is not { } totalLength || buffer.ReceivedBytesCount < totalLength)
            {
                Trim();
                return null;
            }

            _pending.Remove(key);
            return buffer.Payload.AsSpan(0, totalLength).ToArray();
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _pending.Clear();
        }
    }

    private void RemoveExpired()
    {
        var expirationUtc = DateTime.UtcNow - _timeout;
        var expiredKeys = _pending.Where(x => x.Value.LastSeenUtc < expirationUtc).Select(x => x.Key).ToList();
        foreach (var expiredKey in expiredKeys)
        {
            _pending.Remove(expiredKey);
        }
    }

    private void Trim()
    {
        if (_pending.Count <= _maxPendingPackages)
        {
            return;
        }

        var keysToRemove = _pending
            .OrderBy(x => x.Value.LastSeenUtc)
            .Take(_pending.Count - _maxPendingPackages)
            .Select(x => x.Key)
            .ToList();

        foreach (var key in keysToRemove)
        {
            _pending.Remove(key);
        }
    }

    private readonly record struct FragmentKey(string SourceIp, string DestinationIp, ushort Identification, byte Protocol);

    private sealed class FragmentBuffer
    {
        public byte[] Payload { get; } = new byte[MaxIPv4PayloadLength];
        public bool[] ReceivedBytes { get; } = new bool[MaxIPv4PayloadLength];
        public int ReceivedBytesCount { get; set; }
        public int TotalLength { get; set; }
        public DateTime LastSeenUtc { get; set; }
    }
}
```

- [ ] **Step 4: Correr el test para verificar que pasa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~Ipv4FragmentReassemblerTests"
```

Expected: `Con error!: 0, Superado: 5, Omitido: 0, Total: 5`.

- [ ] **Step 5: Usar el reassembler en `SocketsPacketProvider`**

En `src\StatisticsAnalysisTool\Network\PacketProviders\SocketsPacketProvider.cs`:

Agregar el campo:

```csharp
private readonly Ipv4FragmentReassembler _fragmentReassembler = new();
```

En `ProcessIPv4`, reemplazar el bloque que hoy descarta los fragmentos (líneas ~213-219):

```csharp
ushort flagsFrag = BinaryPrimitives.ReadUInt16BigEndian(frame.Slice(6, 2));
bool hasMoreFragments = (flagsFrag & 0x2000) != 0;
int fragOffset = (flagsFrag & 0x1FFF) * 8; // under 13 Bits
if (hasMoreFragments || fragOffset != 0)
{
    return;
}
```

por:

```csharp
ushort flagsFrag = BinaryPrimitives.ReadUInt16BigEndian(frame.Slice(6, 2));
bool hasMoreFragments = (flagsFrag & 0x2000) != 0;
int fragOffset = (flagsFrag & 0x1FFF) * 8; // under 13 Bits
if (hasMoreFragments || fragOffset != 0)
{
    // Datagrama fragmentado: se reensambla en vez de descartarse.
    var sourceIpFragment = new IPAddress(frame.Slice(12, 4).ToArray()).ToString();
    var destinationIpFragment = new IPAddress(frame.Slice(16, 4).ToArray()).ToString();
    ushort identification = BinaryPrimitives.ReadUInt16BigEndian(frame.Slice(4, 2));
    byte protocolFragment = frame[9];

    if (frame.Length < ihl)
    {
        return;
    }

    var fragmentPayload = frame[ihl..];
    var reassembled = _fragmentReassembler.AddFragment(
        sourceIpFragment,
        destinationIpFragment,
        identification,
        protocolFragment,
        fragOffset,
        hasMoreFragments,
        fragmentPayload);

    if (reassembled is null)
    {
        return;
    }

    DeliverReassembled(reassembled, sourceIpFragment);
    return;
}
```

Agregar el helper:

```csharp
private void DeliverReassembled(ReadOnlySpan<byte> payload, string sourceIp)
{
    if (payload.Length < 8)
    {
        return;
    }

    ushort srcPort = BinaryPrimitives.ReadUInt16BigEndian(payload);
    ushort dstPort = BinaryPrimitives.ReadUInt16BigEndian(payload[2..]);
    ushort udpLen = BinaryPrimitives.ReadUInt16BigEndian(payload[4..]);

    if (!PhotonPorts.Udp.Contains(srcPort) && !PhotonPorts.Udp.Contains(dstPort))
    {
        if (!LooksLikePhoton(payload[8..]))
        {
            return;
        }
    }

    var payloadLength = Math.Min(payload.Length - 8, Math.Max(0, udpLen - 8));
    if (payloadLength <= 0)
    {
        return;
    }

    Deliver(payload.Slice(8, payloadLength), sourceIp);
}
```

En `ProcessIPv6` (líneas ~277-336): la version actual exige `nextHeader == 17` y descarta cualquier otra cosa, incluyendo el "fragment header" de IPv6 (next header 44). Agregar soporte de reensamblado IPv6 solo si el alcance lo permite; como minimo, dejar el comportamiento explicito con un comentario y un contador de diagnostico:

```csharp
if (nextHeader != 17)
{
    // Next header distinto de UDP: no se procesa. Si se agrega soporte de IPv6
    // fragment header (44), hacerlo aqui con el mismo patron del reassembler IPv4.
    return;
}
```

- [ ] **Step 6: Reusar el reassembler en `LibpcapPacketProvider`**

En `src\StatisticsAnalysisTool\Network\PacketProviders\LibpcapPacketProvider.cs`, reemplazar el bloque `_ipv4Fragments` / `_ipv4FragmentsLock` / `AddIPv4Fragment` / `RemoveExpiredIPv4Fragments` / `TrimIPv4FragmentCache` por el reassembler compartido, mantendo el comportamiento de `TryHandleIPv4Fragment` y `HandleReassembledIPv4Payload` intactos.

Como el `LibpcapPacketProvider` ya tiene la logica probada en produccion, la opcion mas segura es: **dejarlo como esta** y unificar solo si el cambio queda limpio. Si se unifica, los tests del Step 4 siguen siendo la red de seguridad.

- [ ] **Step 7: Correr la suite completa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Con error!: 0`.

Checkpoint: registrar `"Task 8 OK - el proveedor Sockets ya no descarta datagramas fragmentados"`.

---

### Task 9: Instrumentación — medir la pérdida real

**Files:**
- Create: `src\StatisticsAnalysisTool.Diagnostics\LootRegistryDiagnostics.cs`
- Create: `src\StatisticsAnalysisTool.Diagnostics\LootRegistryCounter.cs`
- Modify: `src\StatisticsAnalysisTool\Network\Manager\LootController.cs` (contadores en cada punto de descarte)
- Modify: `src\StatisticsAnalysisTool\Network\Events\GrabbedLootEvent.cs` (eventos recibidos)
- Modify: `src\StatisticsAnalysisTool.PhotonPackageParser\PhotonParser.cs` (errores de parseo, segmentos incompletos)
- Modify: `src\StatisticsAnalysisTool\Network\PacketProviders\SocketsPacketProvider.cs` (paquetes, fragmentos)
- Create (test): `src\StatisticsAnalysisTool.UnitTests\EventLogging\LootRegistryDiagnosticsTests.cs`

**Interfaces:**
- Consumes: nada (es un sumidero de contadores).
- Produces:
  - `public static class LootRegistryDiagnostics` en `StatisticsAnalysisTool.EventLogging`.
  - `public static void Increment(LootRegistryCounter counter)`
  - `public static long Get(LootRegistryCounter counter)`
  - `public static LootRegistryDiagnosticsSnapshot Snapshot()`
  - `public static void Reset()`
  - `public static string ToJson()`
  - `public enum LootRegistryCounter` con: `LootEventsReceived`, `LootEventsRecorded`, `LootDroppedAsDuplicate`, `LootDroppedAsTrash`, `LootDroppedAsUnknownItem`, `LootDroppedAsUnresolvedBody`, `LootDroppedAsNullItem`, `LootDroppedByPartyFilter`, `LootDroppedByMobFilter`, `PendingLootResolved`, `PendingLootExpired`, `PacketsReceived`, `PacketsFragmented`, `PacketsReassembled`, `PhotonParseErrors`, `PhotonSegmentsIncomplete`.

- [ ] **Step 1: Escribir el test que falla**

Crear `src\StatisticsAnalysisTool.UnitTests\EventLogging\LootRegistryDiagnosticsTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Diagnostics;
using System.Linq;
using System.Text.Json;

namespace StatisticsAnalysisTool.UnitTests.EventLogging;

[TestFixture]
public class LootRegistryDiagnosticsTests
{
    [SetUp]
    public void SetUp()
    {
        LootRegistryDiagnostics.Reset();
    }

    [Test]
    public void Increment_CountsPerCounter()
    {
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsRecorded);

        LootRegistryDiagnostics.Get(LootRegistryCounter.LootEventsReceived).Should().Be(2);
        LootRegistryDiagnostics.Get(LootRegistryCounter.LootEventsRecorded).Should().Be(1);
    }

    [Test]
    public void Get_UnknownCounter_ReturnsZero()
    {
        LootRegistryDiagnostics.Get(LootRegistryCounter.LootDroppedAsDuplicate).Should().Be(0);
    }

    [Test]
    public void Snapshot_ContainsEveryCounter()
    {
        var snapshot = LootRegistryDiagnostics.Snapshot();

        snapshot.Counters.Keys.Should().Contain(new[]
        {
            LootRegistryCounter.LootEventsReceived,
            LootRegistryCounter.LootEventsRecorded,
            LootRegistryCounter.LootDroppedAsDuplicate,
            LootRegistryCounter.LootDroppedAsTrash,
            LootRegistryCounter.LootDroppedAsUnknownItem,
            LootRegistryCounter.LootDroppedAsUnresolvedBody,
            LootRegistryCounter.LootDroppedAsNullItem
        });
    }

    [Test]
    public void ToJson_IsValidJson()
    {
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);

        var json = LootRegistryDiagnostics.ToJson();

        using var document = JsonDocument.Parse(json);
        document.RootElement
            .GetProperty("counters")
            .GetProperty("LootEventsReceived")
            .GetInt64()
            .Should().Be(1);
    }

    [Test]
    public void Reset_ClearsEveryCounter()
    {
        LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);

        LootRegistryDiagnostics.Reset();

        LootRegistryDiagnostics.Get(LootRegistryCounter.LootEventsReceived).Should().Be(0);
    }
}
```

- [ ] **Step 2: Correr el test para verificar que falla**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~LootRegistryDiagnosticsTests"
```

Expected: error de compilación `CS0246: The type or namespace name 'LootRegistryDiagnostics' could not be found`.

- [ ] **Step 3: Implementar los contadores**

Crear `src\StatisticsAnalysisTool.Diagnostics\LootRegistryDiagnostics.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace StatisticsAnalysisTool.Diagnostics;

/// <summary>
/// Contadores de la salud del registro de loot.
///
/// Sin esto no hay forma de saber si las correcciones de los otros tasks
/// sirvieron: se mide CUANTO loot se pierde y en QUE etapa, en vez de
/// suponerlo.
///
/// Todos los contadores se incrementan desde hilos de captura de red, asi que
/// usan Interlocked.
/// </summary>
public static class LootRegistryDiagnostics
{
    private static readonly long[] Counters = new long[Enum.GetValues<LootRegistryCounter>().Length];

    public static void Increment(LootRegistryCounter counter)
    {
        var index = (int) counter;
        if (index < 0 || index >= Counters.Length)
        {
            return;
        }

        Interlocked.Increment(ref Counters[index]);
    }

    public static long Get(LootRegistryCounter counter)
    {
        var index = (int) counter;
        if (index < 0 || index >= Counters.Length)
        {
            return 0;
        }

        return Interlocked.Read(ref Counters[index]);
    }

    public static LootRegistryDiagnosticsSnapshot Snapshot()
    {
        var counters = Enum.GetValues<LootRegistryCounter>()
            .ToDictionary(counter => counter, counter => Get(counter));

        return new LootRegistryDiagnosticsSnapshot(counters, DateTime.UtcNow);
    }

    public static void Reset()
    {
        for (var index = 0; index < Counters.Length; index++)
        {
            Interlocked.Exchange(ref Counters[index], 0);
        }
    }

    public static string ToJson()
    {
        var snapshot = Snapshot();
        var payload = new Dictionary<string, long>();
        foreach (var (counter, value) in snapshot.Counters)
        {
            payload[counter.ToString()] = value;
        }

        return JsonSerializer.Serialize(new
        {
            captured_at_utc = snapshot.CapturedAtUtc,
            counters = payload
        }, new JsonSerializerOptions { WriteIndented = true });
    }
}

public sealed record LootRegistryDiagnosticsSnapshot(
    IReadOnlyDictionary<LootRegistryCounter, long> Counters,
    DateTime CapturedAtUtc);
```

Crear `src\StatisticsAnalysisTool.Diagnostics\LootRegistryCounter.cs`:

```csharp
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

    /// <summary>Descartadas porque el gremio local no es el permitido para WB.</summary>
    LootDroppedByGuildRestriction = 16,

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
    PhotonSegmentsIncomplete = 15
}
```

- [ ] **Step 4: Instrumentar `LootController`**

En `src\StatisticsAnalysisTool\Network\Manager\LootController.cs`:

En `AddLootAsync`, al inicio:

```csharp
LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsReceived);
```

En cada punto de descarte, incrementar el contador correspondiente. **El bloque de la restriccion de gremio va PRIMERO y no se mueve**; solo se le agrega el contador:

```csharp
// Registro de loot WB solo para el gremio permitido.
if (!IsTrackedGuildAllowedForWbLoot())
{
    LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedByGuildRestriction);
    return;
}
```

Despues, el resto de descartes:

```csharp
if (loot.IsSilver || loot.IsTrash)
{
    LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsTrash);
    return;
}
```

```csharp
if (_mainWindowViewModel.LoggingBindings.IsTrackingPartyLootOnly
    && !_trackingController.EntityController.IsEntityInParty(loot.LootedByName)
    && !_trackingController.EntityController.IsEntityInParty(loot.LootedFromName))
{
    LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedByPartyFilter);
    return;
}
```

```csharp
if (!_mainWindowViewModel.LoggingBindings.IsTrackingMobLoot && loot.LootedFromName.ToUpper().Equals("MOB"))
{
    LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedByMobFilter);
    return;
}
```

```csharp
if (_lootDeduplicationWindow.IsDuplicate(loot))
{
    LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsDuplicate);
    return;
}
```

Y despues de agregar la entrada al registro:

```csharp
LootRegistryDiagnostics.Increment(LootRegistryCounter.LootEventsRecorded);
```

En la ruta del jugador local, cuando el item no se puede resolver:

```csharp
if (lootedItem == null)
{
    LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsUnknownItem);
    return;
}
```

Cuando el cuerpo no esta resuelto y el pickup se encola:

```csharp
LootRegistryDiagnostics.Increment(LootRegistryCounter.LootDroppedAsUnresolvedBody);
```

Cuando se drena la cola:

```csharp
LootRegistryDiagnostics.Increment(LootRegistryCounter.PendingLootResolved);
```

Y para los pendientes vencidos, en `ResetPendingLocalLoot` o al expirar, usar `PendingLootExpired` con el conteo que expone la cola.

- [ ] **Step 5: Instrumentar la captura y el parser**

En `src\StatisticsAnalysisTool\Network\PacketProviders\SocketsPacketProvider.cs`, en `Deliver`:

```csharp
LootRegistryDiagnostics.Increment(LootRegistryCounter.PacketsReceived);
```

y en la rama de fragmento, `PacketsFragmented`; cuando el reensamblado se completa, `PacketsReassembled`.

**Ubicacion (decidida, sin alternativas):** `LootRegistryDiagnostics` y `LootRegistryCounter` van en el proyecto **`StatisticsAnalysisTool.Diagnostics`** (`src\StatisticsAnalysisTool.Diagnostics\`), con namespace `StatisticsAnalysisTool.Diagnostics`.

Motivo: es el unico proyecto del grafo visible desde los tres puntos donde hay que instrumentar:

| Punto a instrumentar | Proyecto | Ve `StatisticsAnalysisTool.Diagnostics`? |
|---|---|---|
| `LootController` | `StatisticsAnalysisTool` (WPF) | Si, transitivo: WPF -> Network -> PhotonPackageParser -> Diagnostics |
| `SocketsPacketProvider` | `StatisticsAnalysisTool` (WPF) | Si, transitivo |
| `PhotonParser` | `StatisticsAnalysisTool.PhotonPackageParser` (net10.0) | Si, directo |

El proyecto `StatisticsAnalysisTool.Diagnostics` ya tiene `Nullable enable` y ya usa `System.Threading.Lock` (`DebugConsole.cs:28`), asi que el codigo nuevo debe cumplir nullable estricto: `IReadOnlyDictionary<LootRegistryCounter, long>` y sin asignaciones de `null` a propiedades no-anotables.

`src\StatisticsAnalysisTool.Diagnostics\DebugConsole.cs:6` confirma que el namespace `StatisticsAnalysisTool.Diagnostics` ya esta en uso: reusarlo, no crear uno nuevo. Los archivos que lo usen necesitan `using StatisticsAnalysisTool.Diagnostics;`.

**Nota de correccion de rutas:** `SocketsPacketProvider` y `LibpcapPacketProvider` viven en `src\StatisticsAnalysisTool\Network\PacketProviders\`, que pertenece al proyecto **WPF** `StatisticsAnalysisTool` (net10.0-windows), NO al proyecto `StatisticsAnalysisTool.Network` (net10.0, que solo tiene `AlbionParser`, `PacketHandler`, `EventPacket`, etc.). Verificado con:

```powershell
Get-ChildItem D:\sat-fork\src\StatisticsAnalysisTool.Network -Recurse -File |
  Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } |
  ForEach-Object { $_.FullName }
```

En `src\StatisticsAnalysisTool.PhotonPackageParser\PhotonParser.cs`:

Agregar el `using` faltante (el archivo hoy no importa `System.Threading`):

```csharp
using System.Threading;
```

Agregar el campo:

```csharp
private readonly Lock _segmentsLock = new();
```

Instrumentar el parseo:

```csharp
LootRegistryDiagnostics.Increment(LootRegistryCounter.PhotonParseErrors);
```

en cada `return` por CRC invalido / paquete truncado, y `PhotonSegmentsIncomplete` cuando se descarta un paquete segmentado.

- [ ] **Step 6: Correr la suite completa**

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Con error!: 0`.

Checkpoint: registrar `"Task 9 OK - contadores de perdida de loot en pie"`.

---

### Task 10: Consolidar, limpiar y verificar

**Files:**
- Delete: `src\PrecisionProbe\` (scaffolding de diagnostico)
- Delete: `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootControllerPrecisionTests.cs` (si sigue existiendo; el Task 2 lo elimino)
- Read: `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowTests.cs`

**Interfaces:**
- Consumes: todo lo anterior.
- Produces: un arbol limpio con la cobertura de regresion permanente.

- [ ] **Step 1: Confirmar que los escenarios de la sonda viven ahora en tests permanentes**

Comparar la lista de escenarios de la sonda (`src\PrecisionProbe\Program.cs`) contra `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootDeduplicationWindowTests.cs`.

Los 6 escenarios de la sonda son:
1. mismo item / origen / jugador / 0.4s → duplicado → cubierto por `IsDuplicate_SameItemSameSourceSamePlayerWithinTolerance_ReturnsTrue`.
2. mismo item / origen / jugador / 5s → no duplicado → cubierto por `IsDuplicate_SameItemSameSourceSamePlayerOutsideTolerance_ReturnsFalse`.
3. mismo item / origen / **jugador distinto** / 1s → no duplicado → cubierto por `IsDuplicate_SameItemSameSourceDifferentPlayer_ReturnsFalse`.
4. duplicado real separado por otra entrada → duplicado → cubierto por `IsDuplicate_DuplicateNotImmediatelyPreceding_ReturnsTrue`.
5. pickup identico con otra entrada en medio → cubierto por el mismo test del punto 4.
6. cantidad distinta → no duplicado → cubierto por `IsDuplicate_DifferentQuantity_ReturnsFalse`.

Expected: los 6 covered. Si falta alguno, agregarlo como test a `LootDeduplicationWindowTests`.

- [ ] **Step 2: Eliminar el scaffolding de diagnostico**

Eliminar el directorio `src\PrecisionProbe` completo (incluye `Program.cs`, `PrecisionProbe.csproj`, `Extract-Predicate.ps1`, `Extracted.LootControllerPredicate.cs` y `CompileCheck\`).

Motivo: la logica que la sonda ejercitaba ahora vive en `LootDeduplicationWindow`, una clase real con tests reales. Mantener la sonda duplicaria la logica y volveria a quedar desactualizada.

En Windows, borrar con un solo comando de nivel superior:

```powershell
Remove-Item -LiteralPath "D:\sat-fork\src\PrecisionProbe" -Recurse -Force
```

- [ ] **Step 3: Confirmar que nada dependia de la sonda**

Run:

```powershell
Get-ChildItem -Path src -Recurse -Filter *.cs |
  Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } |
  Select-String -Pattern "PrecisionProbe"
```

Expected: sin resultados fuera de `src\PrecisionProbe` (que ya no existe).

- [ ] **Step 4: Build y suite completos**

Run:

```powershell
cd D:\sat-fork\src
dotnet build StatisticsAnalysisTool.sln -v q
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo
```

Expected: `Compilación correcta` y `Con error!: 0`.

- [ ] **Step 5: Verificación automatizada de los 5 escenarios (reemplaza la verificación manual)**

**Yo no puedo hacer la verificación en juego**: no puedo ejecutar ni jugar Albion Online. Por eso los 5 escenarios que antes dependian de una sesion humana se automatizan como tests que componen las mismas piezas que usa produccion (deduplicacion, clasificacion de basura, store de loot descubierto, reensamblado IP).

Crear `src\StatisticsAnalysisTool.UnitTests\Network\Manager\LootRegistryScenarioTests.cs`:

```csharp
using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Common;
using StatisticsAnalysisTool.Models;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using StatisticsAnalysisTool.Network.PacketProviders;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class LootRegistryScenarioTests
{
    private static readonly DateTime T0 = new(2026, 5, 20, 12, 0, 0, DateTimeKind.Utc);

    private static Loot Mk(int itemIndex, int quantity, string lootedFrom, string lootedBy, DateTime utc)
    {
        return new Loot
        {
            ItemIndex = itemIndex,
            Quantity = quantity,
            LootedFromName = lootedFrom,
            LootedByName = lootedBy,
            UtcPickupTime = utc
        };
    }

    /// <summary>
    /// Simula el pipeline de registro: clasificacion de basura + deduplicacion.
    /// Devuelve las entradas que llegaron efectivamente al registro.
    /// </summary>
    private static List<Loot> RunRegistry(IEnumerable<Loot> candidates, LootDeduplicationWindow window)
    {
        var recorded = new List<Loot>();

        foreach (var candidate in candidates)
        {
            if (candidate.IsSilver || ItemTrashClassifier.IsTrashByIndex(candidate.ItemIndex))
            {
                continue;
            }

            if (window.IsDuplicate(candidate))
            {
                continue;
            }

            window.Record(candidate);
            recorded.Add(candidate);
        }

        return recorded;
    }

    [Test]
    public void Escenario1_DosJugadoresMismoItemEn1s_RegistraLasDosEntradas()
    {
        var window = new LootDeduplicationWindow();

        var recorded = RunRegistry(
        [
            Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0),
            Mk(1841, 1, "Direboar@MOB", "PlayerTwo", T0.AddSeconds(1))
        ], window);

        recorded.Should().HaveCount(2);
        recorded.Select(x => x.LootedByName).Should().BeEquivalentTo(["PlayerOne", "PlayerTwo"]);
    }

    [Test]
    public void Escenario2_DuplicadoRealDelMismoJugador_RegistraUnaSolaEntrada()
    {
        var window = new LootDeduplicationWindow();

        var recorded = RunRegistry(
        [
            Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0),
            Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddMilliseconds(400))
        ], window);

        recorded.Should().HaveCount(1);
    }

    [Test]
    public void Escenario3_ItemDesconocido_NoSeDescartaComoBasura()
    {
        ItemTrashClassifier.IsTrashByIndex(int.MaxValue)
            .Should().BeFalse("un indice desconocido no es basura: el loot se conserva");
        ItemTrashClassifier.IsTrash(new Item { Index = 512, UniqueName = "T5_TRASH" })
            .Should().BeTrue();
    }

    [Test]
    public void Escenario4_CambioDeCluster_LimpiaElLootDescubierto()
    {
        var store = new DiscoveredLootStore();
        store.TryAdd(new DiscoveredItem { ObjectId = 437, ItemIndex = 1521, Quantity = 1 });
        store.Find(437).Should().NotBeNull();

        store.Clear();

        store.Find(437).Should().BeNull("al cambiar de cluster el loot descubierto se limpia");
        store.Count.Should().Be(0);
    }

    [Test]
    public void Escenario5_FragmentosIP_ReensamblanElDatagramaCompleto()
    {
        var reassembler = new Ipv4FragmentReassembler();

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 })
            .Should().BeNull("falta el segundo fragmento");

        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });

        result.Should().NotBeNull();
        result.Should().Equal(1, 2, 3, 4, 5, 6);
    }
}
```

Run:

```powershell
cd D:\sat-fork\src
dotnet test StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj --nologo `
  --filter "FullyQualifiedName~LootRegistryScenarioTests"
```

Expected: `Con error!: 0, Superado: 5, Omitido: 0, Total: 5`.

- [ ] **Step 6: Checklist humano mínimo (lo único que no se puede automatizar)**

Estos 3 puntos requieren el juego y los hace la persona que opera la app. No son opcionales para cerrar el plan, pero no bloquean el desarrollo:

1. **Restricción de gremio intacta**: con la app corriendo en una cuenta de un gremio que **no** sea Sea-Sky Fraternity, el log de loot tiene que quedar vacío; con una cuenta del gremio permitido, se registra. Confirma que el refactor no movió el early return de `IsTrackedGuildAllowedForWbLoot()`.
2. **Cambio de cluster en vivo**: entrar a una instancia y volver al mundo. Ningún loot de la instancia anterior puede quedar con el nombre de un cuerpo de otra zona, y el log tiene que seguir acumulando sin duplicar.
3. **Timestamp del servidor**: en la primera sesion con tracking, copiar la linea del log `[loot] OtherGrabbedLoot con timestamp de servidor ... en la clave N` y la linea `EVENT [256]...` de la consola de debug a `docs\scribbles\loot_event_parameters.txt` (formato del Step 3 del Task 7). Si no aparece timestamp, dejar constancia: el item va con `ParseTime` y el plan se cierra igual.

Dump de diagnostico para el punto 2 y 3: volcar `LootRegistryDiagnostics.ToJson()` desde la consola de debug.

- [ ] **Step 7: Cerrar con el resumen de la bitácora**

Escribir en la bitácora del proyecto:

```
Precision del registro de loot - completado.
- Defecto 1 (dedup sin LootedByName): corregido en Task 2
- Defecto 2 (dedup solo contra la ultima entrada): corregido en Task 2
- Defecto 3 (item desconocido = basura): corregido en Task 3
- Defecto 4 (NRE silenciosa): corregido en Task 3
- Defecto 5 (dos definiciones de basura): corregido en Task 3
- Defecto 6 (ObjectId reciclado): corregido en Task 5
- Defecto 7 (body sin resolver): corregido en Task 6
- Defecto 8 (hora de parseo): <resultado del Task 7>
- Defecto 9 (thread-safety): corregido en Task 4
- Defecto 10 (fragmentos IP): corregido en Task 8
- Defecto 11 (sin tests): corregido en Task 10
- Defecto 12 (sin instrumentacion): corregido en Task 9
```

---

## Riesgos y compatibilidad

| Riesgo | Mitigacion |
|---|---|
| El contrato CSV con `ao-loot-logger-viewer` se rompe | No se toca el CSV. Solo el JSON (con `schema_version` 3 y un campo nuevo). |
| El contrato de `wb-loot-api` se rompe | No se toca `LootIngestDto` ni las URLs. El hook sigue recibiendo trash y plata. |
| Cambiar `IsTrash` para indices desconocidos hace entrar loot que antes no entraba | Es el objetivo. El item queda con nombre `UNKNOWN_ITEM_<indice>` y se contabiliza en `LootDroppedAsUnknownItem`/`LootEventsRecorded`. |
| Corregir el defecto 1 hace aparecer entradas que antes no aparecian | Es el objetivo. El registro queda mas completo, no mas chico. |
| La deduplicacion por ventana puede dejar de filtrar un duplicado legitimo que hoy si filtraba | La ventana ahora compara tambien `LootedByName`, que es lo que faltaba. La unica regresion posible es un duplicado real con **jugadores distintos**, que no es un duplicado por definicion. |
| Deadlock por tomar el lock de `LootController` mientras se espera al dispatcher | El lock solo cubre mutaciones de listas; las esperas al dispatcher quedan fuera. |
| La otra sesion esta editando el mismo arbol | Task 0 lo verifica antes de empezar. |
| El proyecto WPF no compila por el refactor concurrente de `Donation` | Task 0 lo detecta y bloquea el resto del plan hasta que se resuelva. |
| El `Task 7` depende de una captura en vivo del juego | Por eso el Step 1 es una captura documentada y no una suposicion. Si no se puede capturar, el plan sigue siendo valido: el timestamp queda en `null` y el resto no depende de el. |

## Criterios de aceptacion globales

- [ ] `dotnet build src\StatisticsAnalysisTool.sln` termina en `Compilación correcta`, 0 errores.
- [ ] `dotnet test src\StatisticsAnalysisTool.UnitTests\StatisticsAnalysisTool.UnitTests.csproj` termina en `Con error!: 0`.
- [ ] `LootRegistryScenarioTests` pasa: 5 de 5 (doble jugador, duplicado real, item desconocido, cambio de cluster, fragmentos).
- [ ] Existe un test que falla si se reintroduce cualquiera de los defectos 1, 2, 3, 6, 7, 9 o 10.
- [ ] `LootRegistryDiagnostics.ToJson()` expone contadores no nulos para `lootEventsReceived`, `lootEventsRecorded`, `lootDroppedAsDuplicate`, `lootDroppedAsUnknownItem`, `lootDroppedAsUnresolvedBody`, `lootDroppedByGuildRestriction` y `pendingLootResolved`.
- [ ] El early return de `IsTrackedGuildAllowedForWbLoot()` sigue siendo la primera guarda de `AddLootAsync`, antes de `SendLootToWbLootApi` y antes de todo filtro.
- [ ] El CSV exportado tiene exactamente las mismas 16 columnas y el mismo orden que antes del plan.
- [ ] El JSON exportado declara `schema_version: 3` y conserva todos los campos de la version 2.
- [ ] `docs\scribbles\loot_event_parameters.txt` existe y documenta si el evento de loot trae timestamp de servidor.
- [ ] Checklist humano del Step 6 del Task 10 hecho y anotado (restricción de gremio en vivo, cambio de cluster en vivo, timestamp confirmado).
