# Spike 3 — `DiggingSpot` ECS component + scanner lifecycle anchors

**Date:** 2026-06-05
**Status:** COMPLETE — all three coupled questions resolved.

---

## Summary (TL;DR for C3)

| Question | Answer |
|---|---|
| Which component is the scanner's primary filter? | `ObjectTypeCD` with value `ObjectType.DiggingSpot` (50) — AND all five biome variants (52–56). `DiggableCD` alone is too broad; it covers tiles and plants. |
| Which anchor starts the scanner? | Harmony postfix on `PlayerController.OnOccupied` (D2 anchor — proven by ItemChecklist). |
| Which wait gates the first tick? | `WaitUntil(() => Manager.main != null && Manager.main.player != null)` — the CK-native equivalent of `ClientWorldStateSystem.HasRunAtLeastOnce`. |
| Position component | `LocalTransform` (`Unity.Transforms`) — confirmed used alongside `ObjectDataCD` in CK systems. |

---

## Layer 1 — Verified lifecycle anchors (from ItemChecklist 0.9.0)

Source files read:
- `item-checklist/unity/ItemChecklist/ItemCatalogWorldLoadHook.cs` (full file)
- `item-checklist/CLAUDE.md § Architecture (post-Iter-3.8) → Lifecycle:`

### Canonical anchor pattern

The canonical pattern (copied verbatim from `ItemCatalogWorldLoadHook.cs`):

```csharp
[HarmonyPatch(typeof(PlayerController), nameof(PlayerController.OnOccupied))]
internal static class ItemCatalogWorldLoadHook
{
    [HarmonyPostfix]
    private static void Postfix(PlayerController __instance)
    {
        if (!__instance.isLocal) return;
        // guard: mod singleton must exist
        __instance.StartCoroutine(BakeWhenReady());
    }

    private static IEnumerator BakeWhenReady()
    {
        // NOTE: ClientWorldStateSystem.HasRunAtLeastOnce is an ItemBrowser-internal
        // ISystem — not a CK game type, not accessible from mod code.
        // Manager.main.player != null is the equivalent CK-native signal.
        // Confirmed non-null at PlayerController.OnOccupied by Iter-3.6 diagnose D2c.
        yield return new WaitUntil(() => Manager.main != null && Manager.main.player != null);

        // ... work here (Bake, ECS queries, etc.)
    }
}
```

### The three coupled findings (from CLAUDE.md)

| Concern | ItemChecklist finding | Apply to us |
|---|---|---|
| Anchor for `Manager.main.player != null` | Harmony postfix on `PlayerController.OnOccupied` (D2 anchor). Earlier candidates — `PugDatabase.UpdateEntityMonos`, `SaveManager.SetWorldId`, `IMod.Init` — all NRE. | Our `DigSpotScanner.Initialize()` kicks from the same postfix via `__instance.StartCoroutine`. |
| ECS-world-ready wait | `WaitUntil(() => Manager.main != null && Manager.main.player != null)` inside the coroutine. (Not `ClientWorldStateSystem.HasRunAtLeastOnce` — that's ItemBrowser-internal.) | Same coroutine, same guard. First `EntityQuery.ToEntityArray` runs only after that condition is true. |
| Async kick mechanic | `__instance.StartCoroutine(...)` from the Harmony postfix; **never** call ECS work synchronously inside the postfix — races ECS world readiness. | Same: no synchronous query in the postfix body. |

### `DigSpotScannerInitPatch` — ready-to-drop skeleton

```csharp
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace CavelingDiviningRod
{
    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.OnOccupied))]
    internal static class DigSpotScannerInitPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PlayerController __instance)
        {
            if (!__instance.isLocal) return;
            if (CavelingDiviningRodMod.Scanner == null) return;

            __instance.StartCoroutine(InitWhenReady());
        }

        private static IEnumerator InitWhenReady()
        {
            yield return new WaitUntil(() => Manager.main != null && Manager.main.player != null);
            CavelingDiviningRodMod.Scanner.Initialize();
        }
    }
}
```

---

## Layer 2 — ILSpy / decompile probes

**Method used:** grep against `CoreKeeperDecompile/` (game 1.2.1.4, 120 DLLs at
`~/Projects/checkouts/CoreKeeperDecompile/`). ILSpy is the authoritative source.

### Candidate name resolution

| Candidate name | Source | Type kind | Resolution |
|---|---|---|---|
| `DiggingSpot` | `Pug.Base.dll` (enum), `Pug.Objects.dll` (class) | (1) `ObjectType` enum value = 50; (2) `ObjectID` enum value = 5530; (3) `class DiggingSpot : EntityMonoBehaviour` — the MonoBehaviour that drives the in-world sprite. | Three distinct uses, no ECS component. |
| `DiggingSpotNature` | `Pug.Base.dll` | `ObjectType` enum value = 52; `ObjectID` enum value = 5532. | Enum values only, no component. |
| `DiggingSpotSea` | `Pug.Base.dll` | `ObjectType` enum value = 53; `ObjectID` enum value = 5533. | Enum values only. |
| `DiggingSpotDesert` | `Pug.Base.dll` | `ObjectType` enum value = 54; `ObjectID` enum value = 5534. | Enum values only. |
| `DiggingSpotLava` | `Pug.Base.dll` | `ObjectType` enum value = 55; `ObjectID` enum value = 5535. | Enum values only. |
| `DiggingSpotExcavation` | `Pug.Base.dll` | `ObjectType` enum value = 56; `ObjectID` enum value = 5536. | Enum values only. |
| `DiggingSpotCD` | — | **Does not exist** as a component in any decompiled DLL. | Not found. |
| `DiggingSpotAuthoring` | — | **Does not exist** in any decompiled DLL. | Not found. |
| `DiggableCD` | `Pug.ECS.Components.dll` | `public struct DiggableCD : IComponentData, IQueryTypeParameter` — zero-byte empty tag (`[StructLayout(LayoutKind.Sequential, Size = 1)]`). `[GhostComponent(PrefabType = GhostPrefabType.All)]`. No fields. | **Exists.** Tag that marks any entity that can be dug with a shovel. Covers tiles, plants, and dig-spot objects. |
| `DiggableAuthoring` | `Pug.ECS.Conversion.dll` | `class DiggableConverter : SingleAuthoringComponentConverter<DiggableAuthoring>` → `EnsureHasComponent<DiggableCD>()` + `EnsureHasComponent<KilledByPlayerCD>()`. | Authoring bakes to `DiggableCD`. |

### Key structural finding: `DiggingSpotCD` does not exist

There is no dedicated `DiggingSpotCD` component. The six `DiggingSpot*` names are
**enum values** in `ObjectType` (range 50, 52–56) and `ObjectID` (5530, 5532–5536).

The ECS identity of a dig-spot entity is carried entirely by:

1. **`ObjectDataCD.objectID`** — set to `ObjectID.DiggingSpot` (5530) or a biome
   variant (`5532`–`5536`). Contains `objectID`, `variation`, `amount`.
2. **`ObjectTypeCD.Value`** — set to the corresponding `ObjectType` enum value
   (`50`, `52`–`56`) from `authoring.objectInfo.objectType` in `PugObjectConverter`
   (Pug.ECS.Conversion.dll line 5837).
3. **`DiggableCD`** — empty tag present on all diggable entities, including dig
   spots, mineable rocks, tillable soil, and some plants.

`PugObjectConverter.Convert` (the catch-all authoring converter) populates
`ObjectTypeCD` and `ObjectDataCD` on every object entity. Every dig-spot
entity therefore carries all three components.

### `DiggableCD` — why it is insufficient as sole filter

`DiggableCD` is too broad. It matches:
- Plain ground tiles / floor tiles (used by the tile-digging system)
- Dig-spot objects (`ObjectType.DiggingSpot` / biome variants)
- Some plants with `DiggableAuthoring` on their prefab
- Possibly destructibles in some biomes

The game itself distinguishes dig-spot objects from plain diggable tiles via
`objectID == ObjectID.DiggingSpot` checks (Pug.Other.dll lines 296438, 296842,
310904). This is the authoritative disambiguation.

### `ObjectTypeCD` — why it is the correct filter

`ObjectTypeCD` is a 4-byte `IComponentData` struct holding a single `ObjectType
Value` field. It is populated on every object entity. Querying
`WithAll<ObjectTypeCD>` and filtering by `Value` in the `Execute` body gives
us exactly the six dig-spot archetypes.

---

## Layer 3 — Community ECS Compendium cross-check

Fetched: `https://raw.githubusercontent.com/CoreKeeperMods/Core-Keeper-Component-Compendium/main/guide.md`

Grep result for `dig`/`digging`:

```
- `DiggableAuthoring` - defines that this entity can be dug up with a shovel
  - `DiggableCD`
- `DontBlockDiggingAuthoring`
  - `DontBlockDiggingCD`
```

**Assessment: ✅ agrees with ILSpy.**

The compendium confirms `DiggableAuthoring → DiggableCD` and nothing else for
the `DiggingSpot*` names. It does not list a `DiggingSpotCD`, consistent with
ILSpy's finding that no such component exists. ILSpy is authoritative; the
compendium is corroborating.

---

## Layer 4 — Query target decision

### Chosen strategy: `ObjectDataCD.objectID` equality check inside an `IJobEntity`

**Primary filter component:** `ObjectDataCD` (every world entity has it;
`objectID` field identifies the specific dig-spot ObjectID).

**Why not `ObjectTypeCD`-based filtering in query builder alone?**
Unity DOTS `EntityQueryBuilder` does not support value-equality predicates — you
cannot say "WithAll where ObjectTypeCD.Value == DiggingSpot". The component
must appear in the query as `WithAll` (to include the archetype chunk) and the
value filter is applied inside the job's `Execute` method.

Given that the `DiggingSpot` ObjectIDs are a **known static set** (six values),
the most efficient read-only approach is:

1. Build a query with `WithAll<ObjectDataCD, LocalTransform>` (and optionally
   `WithAll<DiggableCD>` to narrow the chunk set to objects that can be dug — this
   eliminates most non-diggable archetypes cheaply).
2. Inside the job, filter on `objectData.objectID`:

```csharp
private static readonly ObjectID[] DiggingSpotObjectIDs =
{
    ObjectID.DiggingSpot,           // 5530 — generic / default biome
    ObjectID.DiggingSpotNature,     // 5532
    ObjectID.DiggingSpotSea,        // 5533
    ObjectID.DiggingSpotDesert,     // 5534
    ObjectID.DiggingSpotLava,       // 5535
    ObjectID.DiggingSpotExcavation, // 5536
};

// Inside IJobEntity.Execute:
// if (!IsDiggingSpot(objectData.objectID)) return;
private static bool IsDiggingSpot(ObjectID id)
{
    return id == ObjectID.DiggingSpot
        || id == ObjectID.DiggingSpotNature
        || id == ObjectID.DiggingSpotSea
        || id == ObjectID.DiggingSpotDesert
        || id == ObjectID.DiggingSpotLava
        || id == ObjectID.DiggingSpotExcavation;
}
```

This mirrors how CK's own `EquipmentUpdateSystem` identifies dig spots
(`objectID == ObjectID.DiggingSpot`, Pug.Other.dll lines 296438 / 310904),
extended to cover all six biome variants.

### Position component: `LocalTransform`

**Source:** `Unity.Transforms.dll` (Unity DOTS standard).

**Confirmed in use by CK:** Multiple systems in `Pug.Other.decompiled.cs` join
`LocalTransform` with `ObjectDataCD` in their `EntityQueryBuilder` (e.g.,
`DropSelfJob`, line 88893: `entityQueryBuilder2 = entityQueryBuilder2.WithAll<LocalTransform>()`).
The standard `LocalTransform.Position` field is `float3`.

Usage pattern in scanner:

```csharp
void Execute(in LocalTransform transform, in ObjectDataCD objectData)
{
    if (!IsDiggingSpot(objectData.objectID)) return;
    float3 worldPos = transform.Position;
    // distance check, accumulate nearest spots, etc.
}
```

### Full `EntityQuery` skeleton for `DigSpotScanner.cs`

```csharp
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CavelingDiviningRod
{
    public class DigSpotScanner
    {
        private EntityQuery _query;

        // Called from DigSpotScannerInitPatch once Manager.main.player != null
        public void Initialize()
        {
            // DiggableCD narrows the archetype set cheaply (eliminates
            // non-diggable entities before any per-entity work).
            // ObjectDataCD and LocalTransform provide identity and position.
            _query = CavelingDiviningRodMod.ClientWorld.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<ObjectDataCD>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<DiggableCD>()
            );
        }

        public NativeArray<float3> GetDigSpotPositions(Allocator allocator)
        {
            // ToEntityArray is the safe managed-thread read path; returns all
            // entities matching the archetype. Filter by ObjectID on CPU.
            using var entities = _query.ToEntityArray(Allocator.TempJob);
            var em = CavelingDiviningRodMod.ClientWorld.EntityManager;

            var results = new NativeList<float3>(entities.Length, allocator);
            for (int i = 0; i < entities.Length; i++)
            {
                var objectData = em.GetComponentData<ObjectDataCD>(entities[i]);
                if (!IsDiggingSpot(objectData.objectID)) continue;
                var pos = em.GetComponentData<LocalTransform>(entities[i]).Position;
                results.Add(pos);
            }
            return results.AsArray();
        }

        private static bool IsDiggingSpot(ObjectID id)
        {
            return id == ObjectID.DiggingSpot
                || id == ObjectID.DiggingSpotNature
                || id == ObjectID.DiggingSpotSea
                || id == ObjectID.DiggingSpotDesert
                || id == ObjectID.DiggingSpotLava
                || id == ObjectID.DiggingSpotExcavation;
        }
    }
}
```

**Note on `CavelingDiviningRodMod.ClientWorld`:** C3 will need to resolve the
client world reference. ItemChecklist accesses game types through
`Manager.main` and `PugDatabase`; for DOTS world access the standard pattern is
`World.DefaultGameObjectInjectionWorld` (the client world in a non-server
context). Confirm against ItemBrowser's world-access pattern before hardcoding.

---

## Layer 5 — Burst-compile audit

**Concern:** if any CK system that writes to `DiggableCD`, `ObjectDataCD`, or
`LocalTransform` on dig-spot entities is `[BurstCompile]`, our mod's Harmony
patches on those systems would fail the bind (the Burst-disable requirement
from the shared CLAUDE.md).

**Findings:**

- Our mod is **read-only**: we query but never write to dig-spot entities.
- `[BurstCompile]` is present on many jobs in `Pug.Other.dll` (e.g.
  `DropSelfJob` which matches `WithAny<DiggableCD>` — confirmed `[BurstCompile]`
  at line 88826).
- **We do not patch any of those systems.** Our `DigSpotScannerInitPatch`
  patches only `PlayerController.OnOccupied`, which is a vanilla managed
  MonoBehaviour method — not Burst-compiled.
- The scanner's `EntityQuery.ToEntityArray` + `EntityManager.GetComponentData`
  calls run on the main thread from a coroutine (managed context), not inside a
  Burst job. This is safe.
- **No `BurstDisabler` call is needed.**

Default expectation confirmed: read-only query from managed coroutine, zero
Burst interaction required.

---

## Three coupled questions — verified answers

1. **Which component carries dig-spot identity?**
   No dedicated `DiggingSpotCD` exists. Identity is carried by `ObjectDataCD.objectID`
   (six `ObjectID` enum values: 5530, 5532–5536). Filter in the job body via
   `IsDiggingSpot(objectData.objectID)`. Use `DiggableCD` as an archetype
   pre-filter in the query builder.

2. **Which anchor safely starts the scanner?**
   Harmony postfix on `PlayerController.OnOccupied` via `__instance.StartCoroutine`.
   Earlier anchors NRE. Proven by ItemChecklist (D2 anchor, Iter-3.6 diagnose).

3. **Which wait gates the first ECS tick?**
   `WaitUntil(() => Manager.main != null && Manager.main.player != null)` —
   the CK-native equivalent of `ClientWorldStateSystem.HasRunAtLeastOnce`
   (the latter is ItemBrowser-internal, inaccessible from mod code).

All three questions answered. `DigSpotScannerInitPatch` skeleton is ready for C3
to drop in. `DigSpotScanner.GetDigSpotPositions` skeleton provides the
`EntityQuery` + filter pattern.
