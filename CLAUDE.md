# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with
code in this repository.

## What this repo is

A Core Keeper mod that adds the **Caveling Divining Rod** — a craftable
Iron-tier item that, while it sits in any hotbar slot, draws a HUD arrow
ring around the player pointing at every dig spot within a 30-tile
radius. Up to the five nearest spots are shown; arrows linearly fade
and shrink with distance. Personal-use, non-commercial (Pugstorm EULA).

The parent `../CLAUDE.md` holds the mod-agnostic SDK/CrossOver guidance
shared with the sibling mods.

## Build and deploy

```bash
source .envrc           # exports UNITY_BIN, SDK_PATH, MOD_INSTALL_PATH, MOD_NAME, …
../utils/build.sh       # Unity batchmode build; on Darwin auto-runs install-macos.sh
```

Unity Editor must be closed (it locks the project). `utils/link.sh`
symlinks the repo's `unity/` mirror into `$SDK_PATH/Assets/`: one
**directory** symlink for `unity/CavelingDiviningRod/`, plus three file
symlinks for the Assets-level files beside it (`CavelingDiviningRod.asset`,
`.asset.meta`, `.meta`). `build.sh` invokes it idempotently on every run,
so worktree switches and repo moves self-heal.

No automated tests — verification is a manual in-game check: put the rod
in the hotbar, walk near a dig spot, confirm the arrow ring appears and
rotates toward the spot as you move.

## Architecture

Eight runtime classes in the `CavelingDiviningRod` namespace, plus shared
editor helpers symlinked in from `../utils/`:

- **`CavelingDiviningRodMod` (`IMod`)** — bootstrap. EarlyInit captures the
  AssetBundle handle (arrow sprite lives there), registers the rod's
  `EntityAuthoringDataBlock` under a fixed address, pre-seeds the rod's ObjectID
  (`ObjectIdSeeder`, see the gotcha below), and loads CoreLib's
  `UserInterfaceModule` and `EntityModule`. Init registers the Mod settings
  section, binds the setting handles (`ModConfig.Bind`), and injects the rod
  into Iron Workbench's `canCraftObjects` list via `ApplyCraftable`
  (pattern lifted from Extra Pouches' `PouchPrefabModifier`) while the `enabled`
  toggle is on — replacing it live with a placeholder when the toggle flips off
  (wired to `enabled.OnChanged`; see the gotcha below).
  `ModObjectLoaded` captures the HUD prefab by GameObject name. `Update` first
  polls `ObjectIdVerifier`, then lazy-instantiates the HUD prefab under
  `Manager.ui.chestInventoryUI.transform.parent` once the UIManager hierarchy is
  ready (same pattern as ItemChecklist Iter-11.5), then polls the active-state
  and re-renders (skipping the whole render path while the mod is toggled off).
- **`ModConfig`** — the settings adapter. Four player-facing knobs — an
  `enabled` master toggle plus `radius` (Slider 10-60), `maxArrows` (Stepper
  1-15), `arrowBaseScale` (Slider 0.5-2.0) — are **live in-game settings**
  driven by the Mod Settings Menu framework: `Init` registers them and binds
  their `SettingHandle`s here (`ModConfig.Bind`) so the getters return the live
  values (field -> property, so the scanner + renderer are unchanged). The
  framework persists them (via CoreLib) to
  `mods/CavelingDiviningRod/config.cfg`; the setting label/hint strings live in
  `localization/localization.yaml` (EN/DE), generated into TextDataBlock assets
  at build. The remaining fields stay hardcoded — `alphaNear/Far`,
  `scaleNear/Far` (distance-lerp endpoints), `ringWorldRadius` (ring placement),
  and `scanIntervalFrames` (scan throttle) — fine cosmetic/perf tuning, not menu
  material. The mod's own code still touches no `System.IO` (sandbox-blocked).
- **`ObjectIdSeeder` / `ObjectIdVerifier`** — the fixed-ObjectID mechanism
  ported from Complete Tools: the seeder writes the rod's id and its vanilla
  ingredient names into `ModAPIAuthoring.ObjectIDLookup` and derives the data
  block's address; the verifier checks the converted database once and logs
  `[CavelingDiviningRod] ObjectID CavelingDiviningRod = 60001` only when
  confirmed.
- **`DiviningRodActivePatch`** — polled once per frame from
  `CavelingDiviningRodMod.Update`. Resolves the rod's `ObjectID` lazily
  on first successful poll (via `API.Authoring.GetObjectID("CavelingDiviningRod")`),
  then iterates `PlayerController.hotbarStartIndex..hotbarEndIndex` and
  checks `inventoryHandler.GetObjectData(i).objectID` against the rod's
  ID. The renderer + scanner gate on the resulting `IsActive` flag.
- **`DigSpotScanner`** — singleton; per-frame entry point throttled to
  one ECS scan every `scanIntervalFrames` frames (default 15). Probes
  `World.All` once on init to find the world with the most `DiggableCD`
  entities and pins to it; if the pinned world goes empty for ~30
  consecutive scans it re-probes and re-pins. The query archetype is
  `DiggableCD + ObjectDataCD + LocalTransform`; results are filtered to
  the six dig-spot variants by `ObjectID`, distance-filtered to
  `ModConfig.radius` (XZ-plane only — `y` is height), sorted by squared
  distance, and capped to `maxArrows` entries.
- **`ArrowRingRenderer` (`UIelement`)** — structural twin of ItemChecklist's
  `ItemChecklistHud` (Iter-11.5) extended with a pooled multi-sprite path.
  `LateUpdate` toggles the HUD-root active based on five conditions
  (`sceneHandler.isInGame`, `Manager.main.player != null`,
  `!isAnyInventoryShowing`, `!IsAnyMenuActive`,
  `DiviningRodActivePatch.IsActive`). `Render(playerPos, spots)` is called
  per-frame from `CavelingDiviningRodMod.Update`: positions one SpriteRenderer
  per cached spot on a ring around the player-sprite origin and lerps
  alpha+scale linearly with distance.
- **`RodGreyOutPatch`** — Harmony postfix on `InventorySlotUI.UpdateSlot`
  (managed, not Burst). While `ModConfig.Instance.enabled` is false it dims
  the rod's icon in every inventory slot to CK's native buy-slot grey
  `(0.8, 0.8, 0.8, 0.5)`; when re-enabled it sets `__instance.dirty` so CK
  recomputes the correct colour next frame. Both directions settle within
  ~2 frames, no restart. Buy-slots are skipped (CK paints the identical
  grey for unaffordable items). The `___icon` private-field injection is
  sandbox-safe (reflection lives in trusted `0Harmony.dll`).
- **Shared editor helpers** (`../utils/CLIBuildHelper.cs`,
  `CLIPublishHelper.cs`, `LocalizationGenerator.cs`, namespace
  `CoreKeeperModUtils`) — symlinked into `unity/CavelingDiviningRod/Editor/`
  by `utils/link.sh`. They compile into the editor-only
  `CavelingDiviningRod.Editor` asmdef. The `.cs` symlinks and their
  Unity-generated `.meta` are gitignored.

`unity/` is the canonical source — a 1:1 mirror of the SDK's `Assets/`
tree holding every file the Unity Editor generates for the mod: the
`.cs` sources, both `.asmdef` files, the ModBuilderSettings `.asset`,
the item Prefab, the Localization generator outputs (under
`Localization/Generated/`, gitignored — produced from
`localization/localization.yaml`), and all `.meta` files. The SDK
clone's `Assets/CavelingDiviningRod` is a **directory symlink** into
`unity/CavelingDiviningRod/` so any file the Editor adds is captured
automatically.

The runtime `CavelingDiviningRod.asmdef` is the SDK wizard's output with
`CoreLib` and `ModSettingsMenu` added to the assembly reference list. Game-DLL
refs (`Pug.Other.dll`, `0Harmony.dll`, `PugMod.SDK.Runtime.dll`, etc.) come
from the wizard unchanged.

Patch targets and ECS schemas were identified by decompiling the SDK's bundled
game DLLs with `ilspycmd` (see the project-level
`reference_ck_decompile_checkout` memory).

## Mod-specific gotchas

- **Since CK 1.3 the rod needs an `EntityAuthoringDataBlock`** — the object
  database is built from those blocks alone. Without one the rod is never
  converted and, unless its name is seeded, gets no `ObjectID`. A fourth
  crafting window opens at the Iron Workbench all the same, because vanilla's
  check for it reads on into the next category's entries; the window stays empty
  and nothing can be crafted. (Until 2026-12-20 this read the open window as
  proof of an `ObjectID`.) `RegisterRodDataBlock` creates the block in
  `EarlyInit` (runtime blocks are refused once ScriptableData loading has
  started) and takes the prefab from `LoadedMod.Assets` —
  `AssetBundle.LoadAsset` finds an asset in an SDK-built bundle by its full path
  only, never by its bare name. That is true of the arrow sprite too: of the
  three names `ArrowRingRenderer` tries, the path is the one that works.
- **The rod's ObjectID is fixed at 60001 — never change it, never rename the
  object.** A craft sends the ObjectID, and modded ids come from a counter in
  data-block address order, which CoreLib's random-address blocks reshuffle per
  process; a dedicated server therefore numbered the rod differently from the
  client and refused the craft (measured in Complete Tools, CoreLib issue #53).
  An id already in `ModAPIAuthoring.ObjectIDLookup` before the conversion
  becomes the preferred index and bypasses the counter, so `ObjectIdSeeder`
  seeds it in `EarlyInit`. 60001 sits above Complete Tools' reserved
  50000–59999 and far beyond the counter (from 32768, one per modded object).
  Saved rods survive the move off a counter id: saves remap modded objects by
  name. The data block also gets a fixed, name-derived address, so the rod no
  longer shifts other mods' counter ids either.
- **Verify the id against `API.Authoring.ObjectProperties`, not
  `GetObjectID`.** `GetObjectID` reads the lookup we seeded and echoes the seed
  whatever the conversion did; `ObjectProperties` holds each object's `"name"`
  at the index the converter used. The `ObjectID CavelingDiviningRod = <id>`
  line is therefore evidence, and comparing it between client and server logs
  is the multiplayer check. `DiviningRodActivePatch` and `RodGreyOutPatch`
  still use `GetObjectID` unchanged — with the seed it returns the same id in
  every process, which is what makes the hotbar check work on a server.
- **The recipe's ingredients are seeded too.** The managed `ObjectInfo`
  snapshot is taken before the conversion has added vanilla names to the
  lookup, so a seeded item's ingredients would resolve to `ObjectID.None` there
  (Item Browser crashed on exactly that in Complete Tools). `ObjectIdSeeder`
  maps each ingredient name to its enum value first.
- **The toggle never removes an entry from the middle of the Iron Workbench
  list.** Other mods append after the rod (Complete Tools' Iron window), and a
  removal shifted all of them until a restart. Off writes a placeholder
  (`default` `CraftableObject`) into the rod's slot and remembers the index; on
  writes the rod back there, appending only if the slot was taken meanwhile.
  Only a rod that is the list's last entry is removed, because a trailing
  placeholder can show as an empty crafting window.
- **Harmony targets must be declared on the named type** — `PlayerController`
  stopped overriding `OnOccupied` in 1.3, so the scanner starts from `OnSpawn`.
  `nameof` is no guard: it compiles through an inherited member, while Harmony
  resolves only declared ones, and one failing patch class aborts every class
  after it.
- **CK is XZ-plane, not XY** — `LocalTransform.Position.y` is height
  (=0 for ground entities). Bearing math for the HUD arrows must use
  `atan2(delta.z, delta.x)`. Using `delta.y` produces a constant
  0°/180° because `delta.y` is always 0. See the
  `project_corekeeper_xz_plane_coords` memory.
- **HUD layer is 27, not 5/UI** — Layer 5 is rendered by the uiCamera only for
  modal UI; always-on mod HUDs need Layer 27 so `CameraManager.ShowHUD` toggling
  cullingMask works the same way as Vanilla HUD does. `ArrowRingRenderer.Awake`
  assigns `gameObject.layer = LayerMask.NameToLayer("HUD")` on every pooled
  arrow.
- **HUD prefab z=10** — same as ItemChecklist's Iter-11.5 HUD:
  the IngameUI parent sits at world z=-10 and CoreLib's modal-UI path
  uses `initialInterfacePosition.z=10`. Our HUD prefab follows the
  same convention; otherwise SR.isVisible flips to false because the
  prefab sits outside the uiCamera frustum.
- **`atan2` + `cos`/`sin` for arrow rotation** — `localRotation = Euler(0, 0,
  degrees(bearing))`, `localPosition = (cos(bearing) * ringRadius, sin(bearing)
  * ringRadius, 0)`. The arrow sprite is authored pointing right (+X) at 0°.
- **PNG sprite asset import is fragile** — the item icon and the arrow
  PNG must have their `.meta` set to `textureType: 8 + spriteMode: 1`
  (Sprite, single). Default `textureType: 0` (Texture2D) makes
  `LoadAsset<Sprite>` return null. See the `project_pugstorm_modbuilder_sprite_meta`
  memory for context.
- **Localisation: address convention `Items/<objectName>`** — we use `objectName
  = "CavelingDiviningRod"` (plain, no `<ModID>:` prefix), matching the Extra
  Pouches convention. The colon-prefixed form is only needed by mods that rely
  on CoreLib's `SupportsCoreLib.ModID = name.Split(':')[0]` grouping; we don't,
  and the bare form is also Windows-NTFS-safe. See
  `localization/localization.yaml` for the source format; the build pipeline
  runs `LocalizationGenerator` (symlinked from `../utils/`) to produce native
  `TextDataBlock` `.asset` files under
  `unity/CavelingDiviningRod/Localization/Generated/`.
- **PugFont ASCII-only** — never use U+2026 (ellipsis) or U+2014 (em-dash) in
  localisation YAML. CK's PugFont crashes with `IndexOutOfRange`. Use `...` and
  `-`. German umlauts are fine.

## Sandbox-safe patterns used here

Pugstorm's RoslynCSharp sandbox blocks `System.IO.*`, all of
`System.Diagnostics.*` and `System.Reflection.*` (full list:
`../docs/ck/sandbox.md`). Calls through `Manager.saves.*` are *not* blocked —
an earlier version of this file said they were. Patterns this mod relies on that
*are* sandbox-allowed:

- All ECS queries via `World.EntityManager.CreateEntityQuery(...)` +
  `GetComponentData<T>(entity)` (sandbox-safe even on flagged classes —
  reflection lives inside `0Harmony.dll`, which is trusted).
- `Manager.main.player`, `Manager.sceneHandler`, `Manager.ui.*`,
  `Manager.menu.*` property reads — these are *not* under `saves.*`
  and pass verification.
- Harmony attributes on patch classes — auto-discovered by the loader,
  no manual `Harmony.PatchAll()` call. None of our patch targets are
  Burst-compiled, so no `BurstDisabler` needed.

## Not yet built

`docs/roadmap.md` holds the open points. The one left is not code: all three
screenshots in `sources/` were taken as window captures and carry the macOS
title bar, so they need retaking.

## macOS / CrossOver

The mod is deployed through the fake-mod.io workaround (see parent
`../CLAUDE.md`). This mod's fake mod.io ID is **`9999996`**; every sibling uses
a distinct one, and the IDs already taken are the `FAKE_MOD_ID` lines in the
sibling `*/.envrc.example` files — the same source `../utils/new_mod.py` reads
to allocate the next. Do not open the in-game Mods menu while a fake-ID install
is active; re-run `../utils/build.sh` after any visit to it, because merely
opening it unregisters the install even though its files stay.

**Required dependencies:** all declared in `unity/CavelingDiviningRod.asset`'s
`dependencies:` list (each `required: 1`) and, for the two that provide C# types,
in the runtime asmdef `references`:
- `SimpleCraftingPoolExtender` — without it, Iron Workbench's 4th tab (the one
  carrying our rod) can't render because vanilla
  `SimpleCraftingUIContainer.simpleCraftingUIs` is fixed to 3 entries.
  Pool-Extender's Awake-Postfix grows the pool to 5 entries once the container
  spawns.
- `ModSettingsMenu` (+ `CoreLib`) — the in-game settings section (radar tuning).
  `Init` registers the section against the framework; the loader refuses to load
  the mod without them.

## Publishing to mod.io

`../utils/upload.sh` publishes this mod. It runs the shared Editor class
`CoreKeeperModUtils.CLIPublishHelper.PublishVerified` (symlinked in from `../utils/`,
alongside `CLIBuildHelper`) via Unity batchmode. The publish reads
`MOD_REPO_ROOT` (set in `.envrc`) to locate `CHANGELOG.md`.

- `Editor/CavelingDiviningRod.Editor.asmdef` references the mod.io plugin DLL
  via `overrideReferences: true` + `precompiledReferences:
  ["modio.UnityPlugin.dll"]`.
- The published version comes from the topmost `## [x.y.z]` entry of
  `CHANGELOG.md`; bump it before publishing.
- The profile logo is `unity/CavelingDiviningRod/Editor/logo.png`
  (readable, uncompressed; min 512×288).
- The real mod ID lives in
  `unity/CavelingDiviningRod/Editor/CavelingDiviningRod_modio.asset`
  after the first successful publish.
- One-time: log in via the SDK window's "Log in" tab before the first
  publish.

**Dependency ordering:** `SimpleCraftingPoolExtender` must be published
to mod.io first so its real mod-ID exists before subscribers install
this mod. Until that's done, `dependencies:` in `.asset` carries the
modName only — the loader resolves it at install time.

## Conventions

- Commit messages: short imperative subject, no emoji, body wrapped ~75 chars.
- Documentation files (`CLAUDE.md`, `README.md`, `docs/`) are English; chat
  answers are German.
- The user prefers `git commit --amend` / `git reset --soft` over fix-up commits
  on a personal branch, and `git rebase` over `git merge`.
