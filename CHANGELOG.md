# Changelog

All notable changes to this mod are documented in this file. The format is
loosely based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
without strict adherence — entries describe what shipped per release, not
every commit. The topmost `## [x.y.z]` entry is the version `upload.sh`
publishes.

## [0.9.0] - 2026-06-07

First public release — a deliberate pre-1.0 version. The functional scope is
complete; what remains for 1.0 is polish: per-biome dig-spot arrow variants
and multiplayer verification.

### Added

- **Caveling Divining Rod item.** Craftable in the Iron Workbench with 4× Copper
  Bar, 1× Iron Bar, 1× Mechanical Part, 5× Slime. Iron-tier balanced.
- **HUD arrow ring.** While the rod sits in any hotbar slot, a ring of gold
  arrows appears around the player, each pointing at one of the **5 nearest dig
  spots** within a 30-tile radius. Arrows linearly fade (alpha 1.0 → 0.4) and
  shrink (scale 1.0 → 0.6) with distance so closer opportunities stand out.
- **Passive operation.** No mouse-click, no use-action — the rod works the
  moment it enters the hotbar.
- **Auto-hide.** The arrow ring hides automatically while an inventory, menu,
  or world-load screen is open. Pause-menu also hides it (intended).
- **English and German localisation** for the item display-name and tooltip
  description. Adding more languages is a 3-line YAML diff (see README).
- **Configurable visuals** via `unity/CavelingDiviningRod/ModConfig.cs`:
  `radius`, `maxArrows`, `alphaNear/Far`, `scaleNear/Far`, `ringWorldRadius`,
  `arrowBaseScale`, `scanIntervalFrames`. Singleton API shape preserved for a
  future safe-IO config-loader.

### Known issues / 1.0 candidates

- **No per-biome arrow variants.** All six dig-spot variants
  (`DiggingSpot`, `…Nature`, `…Sea`, `…Desert`, `…Lava`, `…Excavation`) share
  one arrow sprite.
- **Singleplayer focus.** Multiplayer behaviour is not yet verified end-to-end
  on a dedicated server.
