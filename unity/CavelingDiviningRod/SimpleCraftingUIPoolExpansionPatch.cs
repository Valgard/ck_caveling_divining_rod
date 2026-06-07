using HarmonyLib;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Expands the editor-fixed 3-slot pool in <c>SimpleCraftingUIContainer</c>
    /// to 4 entries, so Iron Workbench's now-19-item canCraftObjects can render
    /// in 4 windows (3 × 6 + 1 × 1) instead of overflowing.
    ///
    /// <para>The Vanilla container has a public List&lt;SimpleCraftingUI&gt;
    /// populated in the Unity Editor; <c>Awake()</c> only iterates existing
    /// entries (no .Add anywhere in the decompile). When canCraftObjects grows
    /// past 18 (as ours does at slot 18), <c>ShowCraftingUI()</c> logs
    /// "Not enough SimpleCraftingUIs..." and silently drops the overflow window
    /// — which is exactly where our rod sat.</para>
    ///
    /// <para>This Postfix clones the last SimpleCraftingUI in the pool and
    /// appends it. The clone inherits all child UI (recipeUI, outputUI, title,
    /// SpriteRenderers, masking); ShowCraftingUI re-positions all windows on
    /// every open via <c>localPosition.x = -2.5f + 5f * i</c>, so the layout
    /// auto-corrects when the 4th window activates.</para>
    ///
    /// <para>Side-effect: any Simple-Crafting workbench whose ECS recipe-buffer
    /// grows past 18 entries will now render 4 windows instead of erroring.
    /// In Vanilla CK no workbench does — only mod-added items trigger this.</para>
    /// </summary>
    [HarmonyPatch(typeof(SimpleCraftingUIContainer), "Awake")]
    internal static class SimpleCraftingUIPoolExpansionPatch
    {
        private const int TARGET_POOL_SIZE = 4;

        [HarmonyPostfix]
        private static void Postfix(SimpleCraftingUIContainer __instance)
        {
            if (__instance.simpleCraftingUIs == null) return;
            // Idempotent: don't grow past the target size, don't run twice.
            if (__instance.simpleCraftingUIs.Count >= TARGET_POOL_SIZE) return;
            // Safety: need at least one template to clone from.
            if (__instance.simpleCraftingUIs.Count == 0) return;

            // Clone the last existing SimpleCraftingUI as our template. The
            // child UI tree (recipeUI, outputUI, title, masking-children) is
            // deep-cloned by UnityEngine.Object.Instantiate; internal Inspector
            // references re-wire onto the clone's own children.
            var template = __instance.simpleCraftingUIs[__instance.simpleCraftingUIs.Count - 1];
            if (template == null) return;

            var cloneGO = Object.Instantiate(template.gameObject, template.transform.parent);
            var cloneUI = cloneGO.GetComponent<SimpleCraftingUI>();
            if (cloneUI == null)
            {
                Object.Destroy(cloneGO);
                return;
            }

            // SimpleCraftingUI.Init() is idempotent (gated by `inited`) — but
            // Instantiate copies the `inited`-state, so we end up with
            // inited == true on the clone (which is wrong because the clone's
            // children have not actually been initialised). Call Init anyway —
            // it short-circuits on the bool, but if any future SDK version
            // separates the gate from the body, this future-proofs the wire.
            cloneUI.Init();

            __instance.simpleCraftingUIs.Add(cloneUI);

            Debug.Log(
                $"[CavelingDiviningRod] Expanded SimpleCraftingUIContainer pool " +
                $"from {__instance.simpleCraftingUIs.Count - 1} → " +
                $"{__instance.simpleCraftingUIs.Count} simpleCraftingUIs");
        }
    }
}
