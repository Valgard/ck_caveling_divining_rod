using System.Linq;
using CoreLib;
using CoreLib.Submodule.Entity;
using CoreLib.Submodule.UserInterface;
using ModSettingsMenu.Settings;
using PugMod;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Mod bootstrap. Pugstorm's mod loader instantiates this on game start
    /// and calls the IMod lifecycle methods. The item itself is an
    /// Editor-built prefab (Assets/CavelingDiviningRod/Prefabs/
    /// CavelingDiviningRod.prefab); CoreLib auto-enumerates it. Two pieces of
    /// runtime registration remain: the prefab's EntityAuthoringDataBlock
    /// (EarlyInit, RegisterRodDataBlock) and the item's entry in IronWorkBench's
    /// canCraftObjects list (Init, ApplyCraftable).
    /// </summary>
    public sealed class CavelingDiviningRodMod : IMod
    {
        // AssetBundle reference — captured in EarlyInit. Used by
        // ArrowRingRenderer (HUD arrow sprite); the HUD prefab itself arrives
        // through ModObjectLoaded. The item-prefab's icon/smallIcon are wired by the
        // Editor at build time and don't need a runtime LoadAsset call.
        public static AssetBundle AssetBundle { get; private set; }
        public static LoadedMod ModInfo { get; private set; }

        public void EarlyInit()
        {
            Debug.Log("[CavelingDiviningRod] EarlyInit");

            // Create scanner singleton early so the Harmony init-patch can
            // find it when PlayerController.OnSpawn fires.
            DigSpotScanner.Create();

            // Grab our AssetBundle handle (HUD arrow sprite lives here).
            ModInfo = API.ModLoader.LoadedMods.FirstOrDefault(m => m.Handlers.Contains(this));
            if (ModInfo != null && ModInfo.AssetBundles != null && ModInfo.AssetBundles.Count > 0)
                AssetBundle = ModInfo.AssetBundles[0];
            else
                Debug.LogWarning("[CavelingDiviningRod] AssetBundle not available");

            var rod = RegisterRodDataBlock();
            if (rod != null)
            {
                // Before the database conversion, which numbers modded objects; see ObjectIdSeeder.
                ObjectIdSeeder.SeedRod(rod);
                ObjectIdVerifier.RodRegistered = true;
            }

            // CoreLib submodules:
            //  - UserInterfaceModule: HUD prefab mounting (ItemChecklist Iter-11.5)
            //  - EntityModule: scans the AssetBundle for SupportsCoreLib-tagged
            //    GameObjects and registers them with CK's Entity-Conversion
            //    pipeline. Required for our item-prefab to surface as a real
            //    ObjectID with tooltip/icon resolution. (V1 first build had
            //    "Found: 0 Modded Entities, 0 Workbenches" because this wasn't
            //    loaded.)
            CoreLibMod.LoadSubmodule(typeof(UserInterfaceModule));
            CoreLibMod.LoadSubmodule(typeof(EntityModule));
        }

        public void Init()
        {
            Debug.Log("[CavelingDiviningRod] Init");

            // Register the radar-tuning settings; ModConfig reads these live handles (scanner +
            // renderer unchanged). Section uses the default AsDeclared sort, so builder-call order
            // IS render order: detection range, then arrow count, then arrow size.
            ModSettings
                .Section(this)
                .Hint("Tune the dig-spot radar - detection range, arrow count, and arrow size.")
                .Toggle(out var en, "enabled", true)
                .Slider(out var radius, "radius", 10f, 60f, 30f, 5f, SliderDisplay.Number)
                .Stepper(out var maxArrows, "maxArrows", 1, 15, 5)
                .Slider(out var arrowScale, "arrowBaseScale", 0.5f, 2.0f, 1.0f, 0.1f, SliderDisplay.Number)
                .Build();
            ModConfig.Instance.Bind(en, radius, maxArrows, arrowScale);

            // Craftability follows the toggle live: inject when on, remove when off.
            en.OnChanged += _ => ApplyCraftable(ModConfig.Instance.enabled);
            ApplyCraftable(ModConfig.Instance.enabled);
        }

        // HUD prefab captured by name in ModObjectLoaded; lazily instantiated
        // in Update once the UIManager hierarchy is ready (same pattern as
        // ItemChecklistMod, Iter-11.5).
        private static GameObject _hudPrefab;

        public void ModObjectLoaded(Object obj)
        {
            if (obj is GameObject go)
            {
                // Name-based routing: the HUD prefab is handled by our own
                // lazy-instantiation logic (NOT via RegisterModUI, which is for
                // modal windows). Everything else (the item prefab) goes nowhere
                // here: CoreLib enumerates it, and RegisterRodDataBlock finds it
                // in LoadedMod.Assets.
                if (go.name == "CavelingDiviningRodHUD")
                    _hudPrefab = go;
            }
        }

        public void Shutdown()
        {
            DigSpotScanner.Destroy();
        }

        public void Update()
        {
            // Once per process, after the database conversion; logs the rod's confirmed ObjectID.
            ObjectIdVerifier.Poll();

            // Lazy-instantiate the HUD prefab once the UIManager hierarchy is
            // ready (same guard as ItemChecklistMod.Update, Iter-11.5).
            if (_hudPrefab != null && ArrowRingRenderer.Instance == null && Manager.ui != null && Manager.ui.chestInventoryUI != null)
            {
                Object.Instantiate(_hudPrefab, Manager.ui.chestInventoryUI.transform.parent);
            }

            if (!ModConfig.Instance.enabled)
            {
                ArrowRingRenderer.Instance?.Hide();
                return;
            }

            DiviningRodActivePatch.PollOncePerFrame();
            if (!DiviningRodActivePatch.IsActive)
            {
                ArrowRingRenderer.Instance?.Hide();
                return;
            }

            var playerPos = TryGetLocalPlayerPosition();
            if (!playerPos.HasValue)
            {
                ArrowRingRenderer.Instance?.Hide();
                return;
            }

            DigSpotScanner.Instance?.Tick(playerPos.Value);

            if (ArrowRingRenderer.Instance != null)
                ArrowRingRenderer.Instance.Render(playerPos.Value, DigSpotScanner.Instance.NearbySpots);
        }

        /// <summary>
        /// Returns the local player's world position as a float3, or null if no
        /// player exists (main menu, world-load screen, before
        /// PlayerController.OnSpawn has fired). Pattern from
        /// ItemChecklist 0.9.0 — Manager.main.player is the canonical accessor.
        /// </summary>
        private static float3? TryGetLocalPlayerPosition()
        {
            var p = Manager.main?.player;
            if (p == null)
                return null;
            var v = p.WorldPosition;
            return new float3(v.x, v.y, v.z);
        }

        /// <summary>
        /// Gives the rod prefab the EntityAuthoringDataBlock that puts it into the object database.
        /// </summary>
        /// <remarks>
        /// Since 1.3 the database bank is built from ScriptableData's EntityAuthoringDataBlocks
        /// alone (Pug.Other:3513); an authoring prefab registered with API.Authoring but carrying no
        /// block gets an ObjectID and nothing else. The rod then resolves in the workbench recipe,
        /// so the extra crafting window opens, but PugDatabase.HasObject is false and the slot stays
        /// empty. Runtime blocks can only be created before ScriptableData starts loading, which is
        /// why this runs in EarlyInit; CoreLib creates its own workbench blocks the same way.
        /// </remarks>
        private static ObjectAuthoring RegisterRodDataBlock()
        {
            // The loader's own asset list, which CoreLib's entity scan reads too. A by-name
            // AssetBundle.LoadAsset does not find the prefab.
            var authoring = ModInfo
                ?.Assets?.OfType<GameObject>()
                .Select(go => go.GetComponent<ObjectAuthoring>())
                .FirstOrDefault(a => a != null && a.objectName == "CavelingDiviningRod");
            if (authoring == null)
            {
                Debug.LogError("[CavelingDiviningRod] Rod prefab not found among the mod's assets; the rod will not exist in game");
                return null;
            }
            var prefab = authoring.gameObject;

            // A fixed address, not the random-GUID overload: the database bank sorts its blocks by address before
            // numbering modded objects, so a per-launch address would shift every other mod's counter ids, and differently
            // in each process. The rod's own id is fixed by ObjectIdSeeder.
            var block = API.DataBlocks.CreateRuntimeInstance<EntityAuthoringDataBlock>(ModInfo.ModId, ObjectIdSeeder.AddressFor(ObjectIdSeeder.RodName));
            block.prefab = prefab;
            block.name = ObjectIdSeeder.RodName;
            authoring.authoringRef = block;
            Debug.Log($"[CavelingDiviningRod] Registered EntityAuthoringDataBlock for '{prefab.name}'");
            return authoring;
        }

        /// <summary>
        /// The authoring GameObject of a vanilla object, looked up by ObjectID.
        /// </summary>
        /// <remarks>
        /// 1.3 removed DatabaseConversionUtility and emptied PugDatabaseAuthoring, which now only
        /// marks the object; vanilla's own PostConvert reads the prefabs from ScriptableData
        /// instead (Pug.Other:3513). It also dropped ObjectInfo.prefabInfos, so there is no list
        /// to index: the data block's own prefab is the authoring object that used to sit in
        /// prefabInfos[0].ecsPrefab. Returns null, after logging an error, when the object is absent:
        /// the loader prints only the first exception any mod throws from Init, so a throw here
        /// could leave nothing in Player.log.
        /// </remarks>
        private static GameObject GetAuthoringPrefab(ObjectID objectID)
        {
            var block = ScriptableData
                .GetDataBlocks<EntityAuthoringDataBlock>()
                ?.FirstOrDefault(b =>
                {
                    if (b == null || b.prefab == null)
                        return false;
                    var info = b.prefab.GetComponent<IEntityMonoBehaviourData>()?.ObjectInfo;
                    return info != null && info.objectID == objectID;
                });
            if (block == null)
                Debug.LogError($"[CavelingDiviningRod] No authoring prefab for {objectID}; the rod's recipe cannot be changed");
            return block?.prefab;
        }

        /// <summary>
        /// Append a CraftableObject to a vanilla workbench's canCraftObjects list,
        /// making our modded item appear in its crafting UI. Pattern lifted from
        /// the Extra Pouches mod's PouchPrefabModifier (verified 2026-06-05).
        /// </summary>
        private static void InjectCraftableObject(ObjectID station, CraftingAuthoring.CraftableObject craftable)
        {
            var authoring = GetAuthoringPrefab(station);
            if (authoring == null)
                return;
            if (!authoring.TryGetComponent<CraftingAuthoring>(out var crafting))
            {
                Debug.LogError($"[CavelingDiviningRod] {station} prefab '{authoring.name}' has no CraftingAuthoring; rod recipe not added");
                return;
            }

            if (crafting.canCraftObjects.Exists(x => x.moddedObjectID == craftable.moddedObjectID))
                return;

            // A placeholder is None with no moddedObjectID; another mod's entry is None too.
            var emptyIndex = crafting.canCraftObjects.FindIndex(x => x.objectID == ObjectID.None && string.IsNullOrEmpty(x.moddedObjectID));
            if (emptyIndex > -1)
                crafting.canCraftObjects[emptyIndex] = craftable;
            else
                crafting.canCraftObjects.Add(craftable);
            Debug.Log($"[CavelingDiviningRod] Rod recipe added to {station} ('{authoring.name}', {crafting.canCraftObjects.Count} recipes)");
        }

        /// <summary>
        /// Applies the master toggle to the rod's craftability at the Iron Workbench.
        /// When on, the rod is injected into the workbench's canCraftObjects list;
        /// when off, it is removed. Wired to the "enabled" toggle's OnChanged so it
        /// tracks the setting live (no restart).
        /// </summary>
        private static void ApplyCraftable(bool on)
        {
            if (on)
                InjectCraftableObject(
                    ObjectID.IronWorkBench,
                    new CraftingAuthoring.CraftableObject
                    {
                        objectID = ObjectID.None,
                        moddedObjectID = "CavelingDiviningRod",
                        amount = 1,
                    }
                );
            else
                RemoveCraftableObject(ObjectID.IronWorkBench, "CavelingDiviningRod");
        }

        private static void RemoveCraftableObject(ObjectID station, string moddedObjectID)
        {
            var authoring = GetAuthoringPrefab(station);
            if (authoring == null)
                return;
            if (!authoring.TryGetComponent<CraftingAuthoring>(out var crafting))
            {
                Debug.LogError($"[CavelingDiviningRod] {station} prefab '{authoring.name}' has no CraftingAuthoring; rod recipe not removed");
                return;
            }
            crafting.canCraftObjects.RemoveAll(x => x.moddedObjectID == moddedObjectID);
        }
    }
}
