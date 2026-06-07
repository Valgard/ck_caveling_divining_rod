using PugMod;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Detects whether the local player currently has a Caveling Divining
    /// Rod in any hotbar slot. Polled once per frame from
    /// CavelingDiviningRodMod.Update(). Sets IsActive accordingly; the renderer
    /// and scanner gate on this.
    ///
    /// V1 uses straight polling instead of a Harmony hook on an inventory
    /// change event. The poll is O(hotbar slots), single-digit cost. If V1.1
    /// profiles show this is hot, replace with a Harmony Postfix on the
    /// inventory-mutation method (subject of a future spike).
    ///
    /// Hotbar API verified against Pug.Other.decompiled.cs:
    ///   PlayerController.hotbarStartIndex / hotbarEndIndex — public int fields
    ///   PlayerController.playerInventoryHandler — property → InventoryHandler
    ///   InventoryHandler.GetObjectData(int index) — returns ObjectDataCD
    ///   ObjectDataCD.objectID — the ObjectID in that slot (ObjectID.None = empty)
    /// </summary>
    internal static class DiviningRodActivePatch
    {
        private const string OBJECT_NAME = "CavelingDiviningRod";

        // Resolved lazily on first successful poll — until the item-prefab is
        // enumerated by CoreLib and assigned an ObjectID, this stays ObjectID.None.
        private static ObjectID _rodId = ObjectID.None;

        public static bool IsActive { get; private set; }

        public static void PollOncePerFrame()
        {
            IsActive = ProbeHotbar();
        }

        private static bool _resolveAttemptLogged;
        private static bool _lastIsActive;

        private static bool ProbeHotbar()
        {
            // Resolve the rod's ObjectID once; GetObjectID returns ObjectID.None
            // until CoreLib has processed the item prefab.
            if (_rodId == ObjectID.None)
            {
                _rodId = API.Authoring.GetObjectID(OBJECT_NAME);
                if (_rodId == ObjectID.None)
                {
                    if (!_resolveAttemptLogged)
                    {
                        _resolveAttemptLogged = true;
                        UnityEngine.Debug.Log($"[CavelingDiviningRod] _rodId not yet resolved (probing for '{OBJECT_NAME}'); will retry next frame");
                    }
                    return false;
                }
                UnityEngine.Debug.Log($"[CavelingDiviningRod] _rodId resolved: {OBJECT_NAME} → {(int)_rodId}");
            }

            var p = Manager.main?.player;
            if (p == null) return false;

            var inv = p.playerInventoryHandler;
            if (inv == null) return false;

            bool found = false;
            for (int i = p.hotbarStartIndex; i < p.hotbarEndIndex; i++)
            {
                if (inv.GetObjectData(i).objectID == _rodId) { found = true; break; }
            }
            if (found != _lastIsActive)
            {
                _lastIsActive = found;
                UnityEngine.Debug.Log($"[CavelingDiviningRod] hotbar-active state changed → IsActive={found}");
            }
            return found;
        }
    }
}
