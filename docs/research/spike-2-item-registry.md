# Item-registry reference — Extra Pouches lift-and-shift

## Source

Extra Pouches 1.0.0, mod.io mod id `6094237`, modfile id `7789371`, downloaded 2026-06-05.
Local copy: `/tmp/extra-pouches/` (re-download via Task B2.1 if gone).

## Verified API surface

| Used in our mod | Source | Lines |
|---|---|---|
| `InjectCraftableObject(ObjectID, CraftableObject)` helper | `PouchPrefabModifier.cs` | 91–103 |
| `Init`-body pattern (one call per item) | `ExtraPouchesMod.cs` | 19–38 |
| AssetBundle capture (`EarlyInit`) | `ExtraPouchesMod.cs` | 13 — minimal one-liner |

## Verified ObjectIDs (`Pug.Base.dll` `ObjectID` enum, decompile 2026-06-05)

Confirmed in `CoreKeeperDecompile/Pug.Base.decompiled.cs` lines 2357–2681 (enum
starts line 2099):

| Recipe entry | Enum constant | Value |
|---|---|---|
| Iron Workbench | `ObjectID.IronWorkBench` **(capital B!)** | 4010 |
| Copper Bar | `ObjectID.CopperBar` | 1001 |
| Iron Bar | `ObjectID.IronBar` | 1002 |
| Mechanical Part | `ObjectID.MechanicalPart` | 1647 |
| Slime | `ObjectID.Slime` | 1630 |

Note: `AreaLevel.Slime = 0` exists in a different enum — not a collision.

## Architecture confirmed

- Item is an Editor-authored prefab (`ObjectAuthoring` + `InventoryItemAuthoring`).
- Recipe materials live on `InventoryItemAuthoring.requiredObjectsToCraft`
  (`List<CraftingObject>` of `{objectName: string, amount: int}`).
- Runtime call appends the item to the workbench's `canCraftObjects` list via the
  `InjectCraftableObject` helper.
- No CoreLib involvement for item-registry. CoreLib is needed only for HUD
  (`UserInterfaceModule`).

## `CraftableObject` struct (verbatim, `Pug.ECS.Authoring.dll`, line 1199)

```csharp
[Serializable]
public struct CraftableObject
{
    public ObjectID objectID;

    [ShowIf("objectID", ObjectID.None)]
    [AllowNesting]
    public string moddedObjectID;

    public int amount;

    public bool craftingConsumesEntityAmount;

    [ShowIf("craftingConsumesEntityAmount")]
    [AllowNesting]
    public int entityAmountToConsume;
}
```

`moddedObjectID` is only active when `objectID == ObjectID.None`. This is the correct
field to use for modded items (not yet assigned a vanilla `ObjectID`).

## `InjectCraftableObject` helper (verbatim, `PouchPrefabModifier.cs` lines 91–103)

```csharp
public static void InjectCraftableObject(ObjectID station, CraftingAuthoring.CraftableObject craftable)
{
    var prefab = DatabaseConversionUtility.GetPrefabList(Manager.ecs.pugDatabase)
        .First(p => p.ObjectInfo.objectID == station);
    var authoring = prefab.ObjectInfo.prefabInfos[0].ecsPrefab;
    if (!authoring.TryGetComponent<CraftingAuthoring>(out var crafting)) return;

    var emptyIndex = crafting.canCraftObjects.FindIndex(x => x.objectID == ObjectID.None);
    if (emptyIndex > -1)
        crafting.canCraftObjects[emptyIndex] = craftable;
    else
        crafting.canCraftObjects.Add(craftable);
}
```

Lift this method verbatim into `CavelingDiviningRodMod.cs` (Task C2.2). Required usings:
`Pug.Automation`, `PugMod`, `System.Linq`, `Unity.Entities`, `UnityEngine`.

## `Init`-body adaptation for our mod (Task C2.2)

Extra Pouches calls `InjectCraftableObject` four times (one per pouch item), using
`API.Authoring.GetObjectID("PouchName")` because the items are modded.
Our mod uses the same `moddedObjectID` path:

```csharp
public void Init()
{
    InjectCraftableObject(ObjectID.IronWorkBench, new CraftingAuthoring.CraftableObject
    {
        objectID = ObjectID.None,
        moddedObjectID = "CavelingDiviningRod:CavelingDiviningRod",
        amount = 1,
    });

    Debug.Log($"Caveling Divining Rod loaded.");
}
```

## `EarlyInit` pattern (ExtraPouchesMod.cs line 13)

Extra Pouches' `EarlyInit` is a single call to register an `OnObjectTypeAdded` callback
(not relevant to us). Our `EarlyInit` captures the AssetBundle:

```csharp
public void EarlyInit()
{
    foreach (var mod in API.ModLoader.LoadedMods)
    {
        if (mod.Metadata.name == "CavelingDiviningRod")
        {
            _bundle = mod.AssetBundles.FirstOrDefault();
            break;
        }
    }
}
```

(Pattern from spike-1 / HUD reference — not from Extra Pouches.)
