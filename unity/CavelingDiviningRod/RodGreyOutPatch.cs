using HarmonyLib;
using PugMod;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Greys out the Caveling Divining Rod's item icon in every inventory slot
    /// while the mod is disabled (ModConfig.Instance.enabled == false), so the
    /// player sees at a glance that the rod is inert. When enabled, the icon
    /// renders with CK's own colour.
    ///
    /// Harmony postfix on InventorySlotUI.UpdateSlot() (Pug.Other, managed — no
    /// BurstDisabler; the target isn't Burst-compiled). Verified against the
    /// decompile (Pug.Other.decompiled.cs):
    ///   - InventorySlotUI.UpdateSlot()  : public override, :323370
    ///   - SlotUIBase.icon               : public SpriteRenderer, :326936
    ///     (inherited — hence the ___icon private-field injection)
    ///   - InventorySlotUI.GetObjectData(): public, returns ObjectDataCD, :323264
    ///   - SlotUIBase.slotType           : public ItemSlotsUIType, :326973
    ///
    /// CALL CADENCE — per-frame. SlotUIBase.LateUpdate() (:327129) calls
    /// UpdateSlot() every frame for every showing slot, so this postfix runs
    /// per-frame. The internal early-return at :323479 (the "dirty" gate) only
    /// skips CK's expensive body when nothing changed — it does NOT gate the
    /// postfix, which Harmony runs regardless of where the original returns.
    /// That confirmed per-frame cadence is what makes the self-correct restore
    /// below sound.
    ///
    /// LIVE-NESS — Approach 2 (self-correct in the postfix), refined:
    ///   - Disable: paint CK's native dim tint (0.8, 0.8, 0.8, 0.5) — the very
    ///     value CK uses for unaffordable buy-slots at :323501. Re-applied every
    ///     frame, so it also covers slots that only start showing later (opening
    ///     a chest, scrolling the inventory) without any extra hook.
    ///   - Re-enable: the grey would otherwise persist, because CK's body
    ///     early-returns (nothing in ITS cache changed by our toggle). Rather
    ///     than hardcoding Color.white — which would be wrong for a broken rod,
    ///     whose icon should carry Manager.ui.brokenColor (:323516) — we set
    ///     __instance.dirty = true (CK's own dirty flag, exactly what its private
    ///     MarkSlotsAsDirty does). CK's body then recomputes the correct colour
    ///     next frame. Both toggle directions settle within ~2 frames, no
    ///     restart. This keeps the whole feature in one file (no Mod.cs
    ///     coordination, no full-scene FindObjectsByType scan).
    ///
    /// BuySlot is skipped: CK paints the identical grey on unaffordable buy
    /// slots, so touching one would (a) fight CK's affordability tint and (b)
    /// risk a per-frame grey -> dirty -> recompute -> grey loop. The rod is a
    /// craft-only modded item never sold by a vendor, so this only closes a
    /// theoretical hole.
    ///
    /// The ___icon private-field injection is sandbox-safe: the reflection lives
    /// in trusted 0Harmony.dll, not mod code — no System.Reflection here.
    /// </summary>
    [HarmonyPatch(typeof(InventorySlotUI), nameof(InventorySlotUI.UpdateSlot))]
    internal static class RodGreyOutPatch
    {
        private const string OBJECT_NAME = "CavelingDiviningRod";

        // CK's native dim tint, shared with unaffordable buy-slots (Pug.Other:323501).
        private static readonly Color DimColor = new Color(0.8f, 0.8f, 0.8f, 0.5f);

        // Resolved lazily once CoreLib has enumerated the item (mirrors
        // DiviningRodActivePatch); stays ObjectID.None until then.
        private static ObjectID _rodId = ObjectID.None;

        private static void Postfix(InventorySlotUI __instance, SpriteRenderer ___icon)
        {
            if (___icon == null)
                return;

            // Leave shop buy-slots to CK: it paints the identical grey for
            // unaffordable items, so self-correcting there could loop.
            if (__instance.slotType == ItemSlotsUIType.BuySlot)
                return;

            if (_rodId == ObjectID.None)
            {
                _rodId = API.Authoring.GetObjectID(OBJECT_NAME);
                if (_rodId == ObjectID.None)
                    return;
            }

            // GetObjectData() returns default (objectID == ObjectID.None) for an
            // empty slot, so an empty slot never matches the rod.
            if (__instance.GetObjectData().objectID != _rodId)
                return;

            if (!ModConfig.Instance.enabled)
            {
                // Disabled: dim the icon. Re-applied every frame (per-frame
                // UpdateSlot), so newly-shown slots pick it up automatically.
                ___icon.color = DimColor;
            }
            else if (___icon.color == DimColor)
            {
                // Re-enabled but the icon still carries our dim tint (CK's body
                // early-returned because nothing in ITS cache changed). Force a
                // one-shot refresh so CK recomputes the correct colour — white,
                // or brokenColor for a broken rod.
                __instance.dirty = true;
            }
        }
    }
}
