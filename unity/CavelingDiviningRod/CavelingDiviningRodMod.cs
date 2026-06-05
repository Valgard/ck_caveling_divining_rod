using System.Linq;
using CoreLib;
using CoreLib.Submodule.UserInterface;
using PugMod;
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
            // C2.2 inserts: InjectCraftableObject(ObjectID.IronWorkBench, …);
        }

        public void ModObjectLoaded(Object obj) { }

        public void Shutdown() { }

        public void Update()
        {
            // C3.5 inserts: scanner.Tick + active-gate; C5.3 inserts: renderer.Render;
            // C6.3 inserts: lazy HUD-prefab instantiation.
        }
    }
}
