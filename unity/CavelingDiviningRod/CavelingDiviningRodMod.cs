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
    /// Editor-built prefab (Assets/CavelingDiviningRod/Prefab/
    /// CavelingDiviningRod.prefab); CoreLib auto-enumerates it. The only
    /// runtime item-registry work is appending the item to IronWorkBench's
    /// canCraftObjects list — handled in C2.2.
    /// </summary>
    public sealed class CavelingDiviningRodMod : IMod
    {
        // AssetBundle reference — captured in EarlyInit. Used by
        // ArrowRingRenderer (HUD arrow sprite) and the HUD prefab's lazy
        // instantiation. The item-prefab's icon/smallIcon are wired by the
        // Editor at build time and don't need a runtime LoadAsset call.
        public static AssetBundle AssetBundle { get; private set; }
        public static LoadedMod ModInfo { get; private set; }

        public void EarlyInit()
        {
            Debug.Log("[CavelingDiviningRod] EarlyInit");

            // Create scanner singleton early so the Harmony init-patch can
            // find it when PlayerController.OnOccupied fires.
            DigSpotScanner.Create();

            // Grab our AssetBundle handle (HUD arrow sprite lives here).
            ModInfo = API.ModLoader.LoadedMods.FirstOrDefault(m => m.Handlers.Contains(this));
            if (ModInfo != null && ModInfo.AssetBundles != null && ModInfo.AssetBundles.Count > 0)
                AssetBundle = ModInfo.AssetBundles[0];
            else
                Debug.LogWarning("[CavelingDiviningRod] AssetBundle not available");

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
                // — CoreLib auto-enumerates item prefabs separately.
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
        /// PlayerController.OnOccupied has fired). Pattern from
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
        /// Append a CraftableObject to a vanilla workbench's canCraftObjects list,
        /// making our modded item appear in its crafting UI. Pattern lifted from
        /// the Extra Pouches mod's PouchPrefabModifier (verified 2026-06-05).
        /// </summary>
        private static void InjectCraftableObject(ObjectID station, CraftingAuthoring.CraftableObject craftable)
        {
            var prefab = DatabaseConversionUtility.GetPrefabList(Manager.ecs.pugDatabase).First(p => p.ObjectInfo.objectID == station);
            var authoring = prefab.ObjectInfo.prefabInfos[0].ecsPrefab;
            if (!authoring.TryGetComponent<CraftingAuthoring>(out var crafting))
                return;

            if (crafting.canCraftObjects.Exists(x => x.moddedObjectID == craftable.moddedObjectID))
                return;

            var emptyIndex = crafting.canCraftObjects.FindIndex(x => x.objectID == ObjectID.None);
            if (emptyIndex > -1)
                crafting.canCraftObjects[emptyIndex] = craftable;
            else
                crafting.canCraftObjects.Add(craftable);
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
            var prefab = DatabaseConversionUtility.GetPrefabList(Manager.ecs.pugDatabase).First(p => p.ObjectInfo.objectID == station);
            var authoring = prefab.ObjectInfo.prefabInfos[0].ecsPrefab;
            if (!authoring.TryGetComponent<CraftingAuthoring>(out var crafting))
                return;
            crafting.canCraftObjects.RemoveAll(x => x.moddedObjectID == moddedObjectID);
        }
    }
}
