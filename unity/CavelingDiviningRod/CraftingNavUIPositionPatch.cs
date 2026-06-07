using HarmonyLib;
using PugMod;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Repositions <c>CraftingCategoryNavigationUI</c> (the green up/down arrows
    /// + workbench-icon widget) when the SimpleCraftingUIContainer pool has been
    /// expanded to 4 windows by
    /// <see cref="SimpleCraftingUIPoolExpansionPatch"/>.
    ///
    /// <para>Vanilla LateUpdate has a switch with hardcoded x-positions only for
    /// 1/2/3 windows showing. At 4 the switch falls through silently and the
    /// navigation widget sticks at whatever position it had last frame —
    /// visually it ends up overlapping the rendered windows instead of sitting
    /// to their left.</para>
    ///
    /// <para>Vanilla values: count=1 → −2.8125, count=2 → −5.3125, count=3 → −7.8125.
    /// Pattern: <c>−2.5 × count − 0.3125</c>. Extrapolated count=4 → −10.3125.</para>
    /// </summary>
    [HarmonyPatch(typeof(CraftingCategoryNavigationUI), "LateUpdate")]
    internal static class CraftingNavUIPositionPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CraftingCategoryNavigationUI __instance)
        {
            if (__instance.root == null || !__instance.root.activeSelf) return;
            int count = Manager.ui.simpleCraftingUIContainer.amountOfWindowsShowing;
            if (count < 4) return; // Vanilla switch already handled 1-3 correctly.

            __instance.root.transform.localPosition = new Vector3(
                -2.5f * count - 0.3125f, 0f, 0f);
        }
    }
}
