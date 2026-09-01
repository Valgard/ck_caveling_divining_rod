# Spike 1 — HUD render mechanics (deep-read of ItemChecklist Iter-11.5)

## Sources

- `item-checklist/unity/ItemChecklist/ui/ItemChecklistHud.cs` (read 2026-06-05)
- `item-checklist/unity/ItemChecklist/ItemChecklistMod.cs` lines 108–135 (read 2026-06-05)
- `item-checklist/docs/architecture.md § HUD Counter (Iter-11.5)` (read 2026-06-05)
- `item-checklist/docs/gotchas.md § HUD Counter (Iter-11.5)` (read 2026-06-05)

---

## ItemChecklistHud.cs — annotated (full file)

```csharp
using UnityEngine;

namespace ItemChecklist.UI
{
    // ANNOTATION: Class summary doc-comment explicitly states the three
    // load-bearing rules up front. It also names CalcGameplayUITargetScaleMultiplier
    // as deliberately NOT used — this is the canonical "mod HUD" warning.
    // UIelement is the CK/CoreLib base class every UI element inherits from.
    // This class does NOT implement IModUI — that's the marker that separates
    // non-modal HUDs from CoreLib-managed modal windows.
    public class ItemChecklistHud : UIelement
    {
        // ANNOTATION: Both fields are editor-wired (set in the prefab).
        // hudRoot is toggled active/inactive by the visibility gate — it is
        // the "container" that shows/hides the whole HUD. Toggling the component's
        // own GO would risk problems with LateUpdate still running; toggling a
        // child root avoids that.
        public GameObject hudRoot;    // the scaled/toggled container
        public PugText counterText;   // renders the "N / M (p.p%)" string

        // ANNOTATION: Static singleton ref so ItemChecklistMod.Update can check
        // whether the instance already exists before Instantiating again.
        public static ItemChecklistHud Instance { get; private set; }

        protected void Awake()
        {
            // ANNOTATION: Set Instance immediately in Awake so the lazy-
            // instantiation guard in ItemChecklistMod.Update sees it on the
            // very frame the prefab is instantiated. If this were in Start,
            // a one-frame window would let the Update loop double-instantiate.
            Instance = this;

            // ANNOTATION: Subscribe to the DiscoveredState.Changed event so
            // the counter refreshes on every new discovery — no per-frame
            // PugText.Render (Render rebuilds glyph SpriteRenderers and is
            // non-trivial; only run it on actual changes).
            DiscoveredState.Instance.Changed += Refresh;

            // ANNOTATION: Fire one initial Refresh so the counter shows the
            // correct value from the moment the HUD becomes visible (before
            // any discovery changes the state).
            Refresh();
        }

        private void OnDestroy()
        {
            // ANNOTATION: Clean up the Changed subscription on teardown
            // (theoretically the HUD is never destroyed during a session,
            // but good practice). Guard "Instance == this" so a second
            // accidental instantiation doesn't null the first instance's ref.
            DiscoveredState.Instance.Changed -= Refresh;
            if (Instance == this) Instance = null;
        }

        protected override void LateUpdate()
        {
            if (hudRoot != null)
            {
                // ANNOTATION: This is the explicit visibility gate.
                // Key facts:
                //   1. isInGame alone is not enough — it is already true on the
                //      world-load screen, before the player entity exists.
                //   2. Manager.main.player != null closes that gap (the
                //      "Iter-15 bug class").
                //   3. isAnyInventoryShowing is the CoreLib-patched aggregate
                //      getter; it covers inventory, crafting, AND any CoreLib
                //      mod UI (including the ItemChecklist window itself).
                //   4. IsAnyMenuActive covers pause/title menus.
                //   5. CalcGameplayUITargetScaleMultiplier is deliberately
                //      NOT used — see Finding 3.
                bool show = Manager.sceneHandler != null && Manager.sceneHandler.isInGame
                            && Manager.main != null && Manager.main.player != null
                            && !Manager.ui.isAnyInventoryShowing
                            && !Manager.menu.IsAnyMenuActive();

                // ANNOTATION: Only call SetActive when the state actually changes
                // to avoid the per-frame SetActive overhead (Unity logs a warning
                // for excessive SetActive calls in some versions, and it's free to
                // guard with a check).
                if (hudRoot.activeSelf != show) hudRoot.SetActive(show);
            }

            // ANNOTATION: Must call base.LateUpdate() — UIelement's base
            // implementation updates CK's UI element tracking state. Forgetting
            // this breaks input blocking and other UIelement housekeeping.
            base.LateUpdate();
        }

        // ANNOTATION: Public so ItemChecklistMod can call Refresh() from both
        // the world-load bake hook and the loc-change bake hook (two separate
        // places that produce a new catalog). Private would work for just the
        // Changed subscription, but the external-call pattern is cleaner than
        // re-subscribing from the mod class.
        public void Refresh()
        {
            if (counterText == null) return;
            var catalog = ItemChecklistMod.Catalog;
            int total = (catalog == null) ? 0 : catalog.Count;
            // ANNOTATION: ProgressFormat.Counter is a shared helper — both
            // the HUD and the window footer call the same method so the two
            // strings can never format differently.
            counterText.Render(ProgressFormat.Counter(DiscoveredState.Instance.Count, total));
        }
    }
}
```

---

## ItemChecklistMod.cs — relevant excerpt (lines 108–135)

```csharp
// hudPrefab is captured here; NOT registered with CoreLib (that's the key
// routing difference from modal windows).
private static GameObject hudPrefab;

public void ModObjectLoaded(Object obj)
{
    if (obj is GameObject go)
    {
        // Name-based routing: the HUD prefab has a known GameObject name.
        // Everything else is a modal window and goes through CoreLib.
        if (go.name == "ItemChecklistHUD")
            hudPrefab = go;     // captured for our own lazy instantiation
        else
            UserInterfaceModule.RegisterModUI(go);  // modal: CoreLib owns it
    }
}

public void Update()
{
    // Lazy instantiation: wait until the UIManager hierarchy exists.
    // The HUD is parented under chestInventoryUI.transform.parent — the
    // IngameUI root that holds CK's health/hotbar HUD and all CoreLib
    // modal windows. One persistent instance (never destroyed).
    if (hudPrefab != null
        && ItemChecklist.UI.ItemChecklistHud.Instance == null
        && Manager.ui != null
        && Manager.ui.chestInventoryUI != null)
    {
        Object.Instantiate(hudPrefab, Manager.ui.chestInventoryUI.transform.parent);
    }
    // ... rest of Update (snapshot, keybind poll) ...
}
```

Key observations:

- `hudPrefab` field is `private static` — the prefab reference is held in the mod class,
  not the HUD class.
- The instantiation guard checks `ItemChecklistHud.Instance == null` — which the HUD's
  `Awake` sets. This is a single-frame-safe pattern (no double-instantiation risk).
- Parent is `chestInventoryUI.transform.parent` — the `IngameUI` root. This is the
  canonical mount point for both modal and non-modal mod UIs.
- `Object.Instantiate` (not `UserInterfaceModule.RegisterModUI`) — CoreLib never
  sees this instance.

---

## Architecture doc summary — § HUD Counter (Iter-11.5)

> "CoreLib has no always-on HUD API."

The architectural key from this section:

- Modal windows use `RegisterModUI` and `OpenModUI` — CoreLib controls their lifecycle.
  They render on layer 5 and CoreLib moves them to `initialInterfacePosition` (z = 10)
  when shown.
- Always-on HUD does NOT use `RegisterModUI`. It bypasses `UserInterfaceModule` entirely
  and is self-managed.
- **Why the same parent works for both:** `chestInventoryUI.transform.parent` is the
  `IngameUI` root. CoreLib mounts modal UIs there too. The difference is not the parent
  but the layer (5 vs 27) and how the object is activated.
- The parent-transform choice matters for z: `IngameUI` sits at world z = −10, so a
  child at local z = 10 lands at world z = 0.

---

## Finding 1 — Unity Layer 27 (HUD), not Layer 5 (UI)

**Symptom if ignored:** `SpriteRenderer.isVisible` reports `true` but nothing draws
during gameplay. The uiCamera only draws layer 5 ("UI") when CoreLib's modal open-path
activates it; during ordinary gameplay layer 5 is not in the camera's culling mask.

**Fix:** Set every GameObject in the HUD prefab to Unity layer 27 (CK's "HUD" layer). In
the prefab, this is the `m_Layer` field; at runtime `gameObject.layer =
LayerMask.NameToLayer("HUD")` (= 27 in stock CK).

**Why it's free:** being on layer 27 means `CameraManager.ShowHUD(false)` automatically
culls the HUD element together with the rest of the gameplay HUD — no extra mod code
needed to suppress it on cutscenes or loading.

**Source quote (verbatim from `gotchas.md § HUD Counter (Iter-11.5)`):**

> "**Unity layer.** The uiCamera draws the **HUD layer (27)** during gameplay (`CameraManager.ShowHUD` toggles `1 << ObjectLayerID.HUD` in its `cullingMask`); layer 5 ("UI") is only drawn for modal UIs that CoreLib's open-path activates. Put **every** GameObject in the HUD prefab on layer 27."

---

## Finding 2 — Local z = 10, not 0

**Symptom if ignored:** `SpriteRenderer.isVisible == false`. The `IngameUI` parent sits
at world z = −10; a child at local z = 0 is at world z = −10, which is outside the
uiCamera frustum. The camera never renders it.

**Fix:** Set the HUD content's local z = 10. This brings it to world z ≈ 0, the plane
the uiCamera actually renders. This matches the z CoreLib moves modal UIs to via
`initialInterfacePosition.z = 10`.

**Diagnostic method:** if a HUD element is active and on the correct layer but
invisible, log `sr.transform.position.z` and `sr.isVisible`. `isVisible == false` means
culled (wrong layer or outside frustum), not occluded.

**Source quote (verbatim from `gotchas.md § HUD Counter (Iter-11.5)`):**

> "**Z plane.** `IngameUI` sits at world z = -10; CoreLib repositions modal UIs to `initialInterfacePosition` (z = 10 → world z ≈ 0) when opening. A static element left at the parent origin (world z = -10) is outside the uiCamera frustum. Give the content local z = 10."

---

## Finding 3 — Explicit visibility gate, never `CalcGameplayUITargetScaleMultiplier`

**Symptom if ignored:** HUD always invisible.
`Manager.ui.CalcGameplayUITargetScaleMultiplier()` is CK's own idiom for scaling HUD
elements (the vanilla health bar and similar elements set `localScale =
CalcGameplayUITargetScaleMultiplier()` each frame). For a mod HUD mounted under
`IngameUI`, it returns `(0, 0, 0)` — used as a scale source it scales the element to
nothing.

**Fix:** Never call `CalcGameplayUITargetScaleMultiplier` on a mod HUD. Instead, toggle
the HUD root active/inactive by an explicit boolean gate:

```csharp
bool show = Manager.sceneHandler != null && Manager.sceneHandler.isInGame
            && Manager.main != null && Manager.main.player != null
            && !Manager.ui.isAnyInventoryShowing
            && !Manager.menu.IsAnyMenuActive();
if (hudRoot.activeSelf != show) hudRoot.SetActive(show);
```

Each term explains itself:
- `isInGame` — only show while a world is loaded
- `player != null` — suppresses the world-load screen (where `isInGame` is already `true`)
- `!isAnyInventoryShowing` — hides during inventory/crafting/any mod window
  (CoreLib-patched aggregate)
- `!IsAnyMenuActive()` — hides during pause/title menus

**Source quote (verbatim from `gotchas.md § HUD Counter (Iter-11.5)`):**

> "`CalcGameplayUITargetScaleMultiplier()` returns (0,0,0) for a mod HUD
> CK's own HUD elements set
> `localScale = Manager.ui.CalcGameplayUITargetScaleMultiplier()` each frame, but for
> a mod HUD mounted as above it returns `(0,0,0)` — used as a scale source it makes
> the element invisible. Drive visibility explicitly instead (toggle the root active
> on `isInGame && Manager.main.player != null && !Manager.ui.isAnyInventoryShowing &&
> !Manager.menu.IsAnyMenuActive()`)."

---

## Routing differences — ItemChecklist → CavelingDiviningRod

| Aspect | ItemChecklist | CavelingDiviningRod |
|---|---|---|
| HUD prefab name | `"ItemChecklistHUD"` | `"CavelingDiviningRodHUD"` |
| `ModObjectLoaded` routing key | `go.name == "ItemChecklistHUD"` | `go.name == "CavelingDiviningRodHUD"` |
| Registered with CoreLib | No — bypasses `RegisterModUI` | No — same bypass |
| Parent transform | `Manager.ui.chestInventoryUI.transform.parent` | Same (`IngameUI` root) |
| Instance class | `ItemChecklistHud.Instance` | `ArrowRingRenderer.Instance` |
| Refresh trigger | `DiscoveredState.Changed` event | `ArrowRingRenderer.Refresh()` called from `DigSpotCompassMod.Update` — per-frame, since arrow positions change every frame |
| Visibility extra gates | none beyond the standard four | `&& DiviningRodActivePatch.IsActive` (hotbar-presence gate wired in C4) |

Both HUDs are NON-modal and bypass `UserInterfaceModule.RegisterModUI`. Both parent
under `Manager.ui.chestInventoryUI.transform.parent` (the `IngameUI` root).

---

## Adapted skeleton — ArrowRingRenderer

The adapted class below extends the single-sprite ItemChecklistHud pattern to a
pool of N child `SpriteRenderer`s — one per directional arrow. The three findings
(layer 27, z = 10, explicit visibility) are preserved verbatim; the new element is
the per-frame sprite pool update.

**This is illustrative code in a research spike — not a committed C# file.** The
production implementation lives in C5.

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Always-on HUD that renders a ring of directional arrows pointing toward
    /// nearby dig spots. This is NOT a CoreLib mod UI — it bypasses
    /// UserInterfaceModule.RegisterModUI entirely (non-modal HUD).
    ///
    /// Layer 27, local z = 10, and explicit visibility gate are required;
    /// see docs/research/spike-1-hud-render-api.md for the rationale.
    /// </summary>
    public class ArrowRingRenderer : UIelement
    {
        // ─── Editor-wired fields (set in CavelingDiviningRodHUD.prefab) ────────
        public GameObject hudRoot;          // toggled container (visibility gate)
        public SpriteRenderer arrowTemplate; // disabled prefab child to clone from

        // ─── Pool ──────────────────────────────────────────────────────────────
        private readonly List<SpriteRenderer> _pool = new List<SpriteRenderer>();

        // ─── Singleton ─────────────────────────────────────────────────────────
        public static ArrowRingRenderer Instance { get; private set; }

        // ─── Awake ─────────────────────────────────────────────────────────────
        protected void Awake()
        {
            // Set singleton immediately so the lazy-instantiation guard in
            // DigSpotCompassMod.Update sees it on the same frame as Instantiate.
            Instance = this;

            // No event subscription here — dig spot positions change every frame,
            // so the update loop calls Refresh() directly rather than using an event.
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ─── LateUpdate — visibility gate ──────────────────────────────────────
        protected override void LateUpdate()
        {
            if (hudRoot != null)
            {
                // Identical visibility gate from ItemChecklistHud.LateUpdate
                // (Finding 3), plus one additional term: the divining rod must
                // be in the player's hotbar (wired from DiviningRodActivePatch
                // in task C4). Without this gate, arrows draw even when the rod
                // is not equipped.
                bool show = Manager.sceneHandler != null && Manager.sceneHandler.isInGame
                            && Manager.main != null && Manager.main.player != null
                            && !Manager.ui.isAnyInventoryShowing
                            && !Manager.menu.IsAnyMenuActive()
                            && DiviningRodActivePatch.IsActive;  // C4 gate

                if (hudRoot.activeSelf != show) hudRoot.SetActive(show);
            }

            base.LateUpdate();
        }

        // ─── Per-frame arrow update ─────────────────────────────────────────────
        /// <summary>
        /// Called from DigSpotCompassMod.Update every frame the HUD is relevant.
        /// <paramref name="directions"/> is the list of unit-vectors pointing from
        /// the player toward each nearby dig spot (C5.2 will build this list).
        /// </summary>
        public void Refresh(IReadOnlyList<Vector2> directions)
        {
            EnsurePool(directions.Count);

            for (int i = 0; i < _pool.Count; i++)
            {
                if (i < directions.Count)
                {
                    var sr = _pool[i];
                    sr.enabled = true;

                    // Position the arrow on the ring — unit circle scaled to the
                    // desired ring radius (determined during C5.2 visual calibration).
                    // localPosition stays in-plane (z remains at the prefab value;
                    // the root GO is already at local z = 10 per Finding 2).
                    float ringRadius = 2.5f;  // world units; tune in C5.2
                    sr.transform.localPosition = new Vector3(
                        directions[i].x * ringRadius,
                        directions[i].y * ringRadius,
                        0f);

                    // Rotate the sprite so it points outward.
                    float angle = Mathf.Atan2(directions[i].y, directions[i].x) * Mathf.Rad2Deg;
                    sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);

                    // Optional: alpha/scale lerp for distance-based fade.
                    // Cross-reference C5.2 for the full lerp math.
                    sr.color = Color.white;  // placeholder; C5.2 adds distance lerp
                }
                else
                {
                    _pool[i].enabled = false;
                }
            }
        }

        // ─── Pool management ────────────────────────────────────────────────────
        private void EnsurePool(int requiredCount)
        {
            while (_pool.Count < requiredCount)
            {
                // Clone the template arrow to grow the pool.
                // arrowTemplate is a disabled child of the HUD prefab root;
                // cloning it inherits the correct sprite, material, sorting layer
                // (GUI), sorting order, and layer 27 — no hand-setting needed.
                var go = Instantiate(arrowTemplate.gameObject, hudRoot.transform);
                go.SetActive(true);
                _pool.Add(go.GetComponent<SpriteRenderer>());
            }
        }
    }
}
```

### Notes on the multi-sprite extension

1. **Pool grow, never shrink.** The pool only ever grows (`EnsurePool` is called each
   `Refresh`). Surplus arrows are disabled (`sr.enabled = false`), not destroyed. This
   mirrors ItemChecklist's row pool pattern.

2. **`arrowTemplate` carries all render config.** The template is a prefab child on
   layer 27 with the correct sorting layer ("GUI"), material (Sprites-Default), and
   sprite. `Instantiate(arrowTemplate.gameObject)` inherits everything — no runtime
   layer or material assignment in C#.

3. **No z manipulation in `Refresh`.** Arrow `localPosition.z` stays at the
   prefab-default value (0). The HUD root itself is at local z = 10 (Finding 2); child
   positions are in-plane relative to the root.

4. **Ring radius is a constant.** Calibrated visually during C5.2 builds. Not read from
   a config — the RoslynCSharp sandbox blocks `System.IO`, so runtime config files are
   not an option.

---

## Open questions

- **Pool initial size.** Start at 0 and grow on demand, or pre-warm to 4 (the typical
  maximum)? Pre-warming avoids one-frame pops at spawn time. Resolve in C5.2.
- **Distance-based fade / scale lerp.** The plan mentions `alpha/scale lerp`; the exact
  curve (linear, sigmoid, cutoff distance) is a visual calibration question for C5.2.
- **Arrow sprite.** Which CK sprite to use as the arrow glyph? A custom PNG, or an IB/CK
  atlas sub-sprite? Resolve in C5.2 (art) — does not affect the HUD render mechanics
  documented here.
- **Multiple dig spots vs. single indicator.** When N > 1, do arrows overlap at short
  distances? A minimum angular separation might be needed. Cross-reference C5.2.
- **`DiviningRodActivePatch.IsActive` null-safety.** Before C4 is implemented,
  `DiviningRodActivePatch` may not exist. The skeleton above references it; during C5
  development it can be stubbed as `true` until C4 lands.
