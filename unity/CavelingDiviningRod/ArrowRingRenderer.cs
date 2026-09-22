using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Always-on HUD arrow ring. One <see cref="SpriteRenderer"/> per dig
    /// spot in radius, positioned on a ring around the player-sprite origin,
    /// rotated to point at its spot, alpha+scale linearly lerped with
    /// distance (near→far). Structural twin of ItemChecklistHud (Iter-11.5)
    /// extended with a pooled multi-sprite path.
    ///
    /// <para>NOT routed through <c>UserInterfaceModule.RegisterModUI</c> —
    /// that path is for modal UIs (hidden on
    /// <c>TryHideAllInventoryAndCraftingUI</c>, the opposite of always-on).
    /// Instead, <see cref="CavelingDiviningRodMod.ModObjectLoaded"/> captures
    /// the prefab by GameObject name and <see cref="CavelingDiviningRodMod.Update"/>
    /// lazily instantiates it under
    /// <c>Manager.ui.chestInventoryUI.transform.parent</c> (the in-game HUD root).</para>
    ///
    /// <para>Visibility (LateUpdate gate) requires ALL of:
    /// <c>Manager.sceneHandler.isInGame</c> AND
    /// <c>Manager.main.player != null</c> (suppresses the world-load screen) AND
    /// <c>!Manager.ui.isAnyInventoryShowing</c> (inventory/crafting hides us) AND
    /// <c>!Manager.menu.IsAnyMenuActive()</c> AND
    /// <c>DiviningRodActivePatch.IsActive</c> (item in hotbar).</para>
    /// </summary>
    public class ArrowRingRenderer : UIelement
    {
        // Editor-wired in CavelingDiviningRodHUD.prefab: the empty Root GO
        // toggled by visibility gate. All arrow SpriteRenderers are parented
        // under it.
        public GameObject hudRoot;

        public static ArrowRingRenderer Instance { get; private set; }

        // Ring radius + arrow base scale moved to ModConfig (see V1 commit).
        // Kept here as nothing — both are read from ModConfig.Instance at
        // Render-time so a runtime tweak via a future config-loader applies
        // without recompile.

        // Iter-40 parity (2026-07-20): the ring-centre offset from the HUD anchor, matching CK's
        // FIXED camera look-offset so the ring sits exactly on the player-sprite. CK renders the
        // player a little above screen centre; hudRoot sits at world origin (= screen centre), so
        // a constant nudge aligns them. uiCamera world units; shared with the ItemChecklist
        // tracker (same camera → same value, calibrated in-game to 0.6). NOT a per-frame camera
        // projection: the game world (XZ) and the HUD (uiCamera XY) are separate coordinate
        // spaces with no clean WorldToViewportPoint between them (measured 2026-07-20 — only two
        // cameras exist; the uiCamera maps the player's world-Y≈0 to a constant vp.y=0.5 and
        // cannot see the game-world position).
        private const float PlayerHudOffsetX = 0f;
        private const float PlayerHudOffsetY = 0.6f;

        private readonly List<SpriteRenderer> _arrowPool = new List<SpriteRenderer>(8);
        private Sprite _arrowSprite;
        private int _hudLayer;

        protected void Awake()
        {
            Instance = this;
            _hudLayer = LayerMask.NameToLayer("HUD");
            var bundle = CavelingDiviningRodMod.AssetBundle;
            if (bundle != null)
            {
                // Pugstorm's AssetBundle path mapping is empirically inconsistent
                // across mods (some use bare names, others full paths). Try both:
                _arrowSprite =
                    bundle.LoadAsset<Sprite>("arrow")
                    ?? bundle.LoadAsset<Sprite>("Assets/CavelingDiviningRod/Art/arrow.png")
                    ?? bundle.LoadAsset<Sprite>("arrow.png");
            }
            if (_arrowSprite == null)
                Debug.LogError(
                    "[CavelingDiviningRod] arrow sprite not found in AssetBundle. "
                        + "Renderer will be blank. Tried names: 'arrow', "
                        + "'Assets/CavelingDiviningRod/Art/arrow.png', 'arrow.png'. "
                        + "EarlyInit's asset enumeration log shows the real names."
                );
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        protected override void LateUpdate()
        {
            if (hudRoot != null)
            {
                // Spike-1 Finding 3 — explicit visibility, never
                // CalcGameplayUITargetScaleMultiplier (returns (0,0,0) for
                // mod HUDs). All five conditions must hold:
                bool show =
                    Manager.sceneHandler != null
                    && Manager.sceneHandler.isInGame
                    && Manager.main != null
                    && Manager.main.player != null
                    && !Manager.ui.isAnyInventoryShowing
                    && !Manager.menu.IsAnyMenuActive()
                    && DiviningRodActivePatch.IsActive;
                if (hudRoot.activeSelf != show)
                    hudRoot.SetActive(show);
            }
            base.LateUpdate();
        }

        /// <summary>
        /// Called from <see cref="CavelingDiviningRodMod.Update"/> after the
        /// scanner refreshed its cache. Per-frame; no-op while hudRoot is
        /// inactive. Positions and rotates as many pool entries as cached
        /// spots, hides the rest.
        /// </summary>
        public void Render(float3 playerWorldPos, IReadOnlyList<float3> cachedSpots)
        {
            if (hudRoot == null || !hudRoot.activeSelf)
                return;

            EnsurePoolSize(cachedSpots.Count);

            var cfg = ModConfig.Instance;
            float radius = cfg.radius;
            float ringRadius = cfg.ringWorldRadius;
            float baseScale = cfg.arrowBaseScale;

            // Iter-40 parity: centre the ring on the player-sprite via a constant offset (see
            // PlayerHudOffsetX/Y) — NOT a per-frame camera projection (measured impossible:
            // game-world XZ and HUD XY are separate spaces). hudRoot@origin already renders ~on
            // the player; this nudge absorbs CK's fixed camera look-offset so each arrow's
            // distance-from-player stays constant regardless of the spot bearing. Masked at this
            // mod's larger ring radius, but now geometrically correct and consistent with ICL.
            Vector3 ringCenter = new Vector3(PlayerHudOffsetX, PlayerHudOffsetY, 0f);

            for (int i = 0; i < _arrowPool.Count; i++)
            {
                if (i >= cachedSpots.Count)
                {
                    if (_arrowPool[i].gameObject.activeSelf)
                        _arrowPool[i].gameObject.SetActive(false);
                    continue;
                }

                var spot = cachedSpots[i];
                float3 delta = spot - playerWorldPos;
                float distance = math.length(delta);
                float t = math.saturate(distance / radius);

                // CK's top-down world is on the XZ plane; y is height (0 for
                // ground entities). Bearing must be atan2(delta.z, delta.x),
                // NOT atan2(delta.y, delta.x) — empirically verified
                // 2026-06-07 (delta.y was always 0 → bearing always 0°/180°).
                float bearing = math.atan2(delta.z, delta.x);

                var sr = _arrowPool[i];
                if (!sr.gameObject.activeSelf)
                    sr.gameObject.SetActive(true);

                // Position on the ring (local coords; hudRoot is parented
                // under chestInventoryUI.transform.parent, sitting at the
                // HUD anchor in CK uiCamera space).
                sr.transform.localPosition = ringCenter + new Vector3(math.cos(bearing) * ringRadius, math.sin(bearing) * ringRadius, 0f);

                // Arrow sprite assumed to "point right" (+X) by default.
                sr.transform.localRotation = Quaternion.Euler(0, 0, math.degrees(bearing));

                // Linear lerp on scale + alpha — Spec § Distance encoding.
                float scale = baseScale * math.lerp(cfg.scaleNear, cfg.scaleFar, t);
                sr.transform.localScale = new Vector3(scale, scale, 1f);

                Color c = sr.color;
                c.a = math.lerp(cfg.alphaNear, cfg.alphaFar, t);
                sr.color = c;
            }
        }

        /// <summary>
        /// Hide all arrows immediately (used when the active-gate flips
        /// before LateUpdate's next pass; cheap idempotent no-op otherwise).
        /// </summary>
        public void Hide()
        {
            for (int i = 0; i < _arrowPool.Count; i++)
                if (_arrowPool[i].gameObject.activeSelf)
                    _arrowPool[i].gameObject.SetActive(false);
        }

        private void EnsurePoolSize(int needed)
        {
            while (_arrowPool.Count < needed)
            {
                var go = new GameObject($"Arrow_{_arrowPool.Count}");
                go.transform.SetParent(hudRoot.transform, false);
                go.layer = _hudLayer; // Spike-1 Finding 1 — HUD layer (27)

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _arrowSprite;
                // sortingLayer/order inherits from hudRoot's prefab values
                // (set by Phase 11 when the prefab is built). If arrows clip
                // through HUD elements, raise sr.sortingOrder on the prefab,
                // not in code.

                _arrowPool.Add(sr);
            }
        }
    }
}
