using System.Linq;
using CoreLib;
using CoreLib.Submodule.UserInterface;
using PugMod;
using Unity.Entities;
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

            // Grab our AssetBundle handle (HUD arrow sprite lives here).
            ModInfo = API.ModLoader.LoadedMods.FirstOrDefault(m => m.Handlers.Contains(this));
            if (ModInfo != null && ModInfo.AssetBundles != null && ModInfo.AssetBundles.Count > 0)
            {
                AssetBundle = ModInfo.AssetBundles[0];
                Debug.Log($"[CavelingDiviningRod] AssetBundle loaded with {AssetBundle.GetAllAssetNames().Length} assets");
            }
            else
            {
                Debug.LogWarning("[CavelingDiviningRod] AssetBundle not available");
            }

            // CoreLib's UserInterfaceModule is needed for the HUD prefab
            // mounting pattern (ItemChecklist Iter-11.5). Item-registry is
            // deklarativ via the prefab — NO EntityModule submodule load.
            CoreLibMod.LoadSubmodule(typeof(UserInterfaceModule));
        }

        public void Init()
        {
            Debug.Log("[CavelingDiviningRod] Init");

            // Add our item to Iron Workbench's craftable list. The item itself
            // (with its recipe materials) is the Editor-built prefab — no runtime
            // item registration needed; CoreLib auto-enumerates it.
            //
            // Note the IronWorkBench camelCase with capital B — ObjectID enum
            // naming, not the in-game display name "Iron Workbench". See
            // Pug.Base.dll ObjectID line 583 (= 4010).
            InjectCraftableObject(
                ObjectID.IronWorkBench,
                new CraftingAuthoring.CraftableObject
                {
                    objectID = ObjectID.None,
                    moddedObjectID = "CavelingDiviningRod:CavelingDiviningRod",
                    amount = 1,
                });

            Debug.Log("[CavelingDiviningRod] Added rod to IronWorkBench canCraftObjects");
        }

        public void ModObjectLoaded(Object obj) { }

        public void Shutdown() { }

        public void Update()
        {
            // C3.5 inserts: scanner.Tick + active-gate; C5.3 inserts: renderer.Render;
            // C6.3 inserts: lazy HUD-prefab instantiation.
        }

        /// <summary>
        /// Append a CraftableObject to a vanilla workbench's canCraftObjects list,
        /// making our modded item appear in its crafting UI. Lifted from
        /// /tmp/extra-pouches/Scripts/Modifiers/PouchPrefabModifier.cs:91-103
        /// (verified 2026-06-05).
        /// </summary>
        private static void InjectCraftableObject(ObjectID station, CraftingAuthoring.CraftableObject craftable)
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
    }
}
