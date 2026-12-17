# Changelog

All notable changes to this mod are documented in this file. The format is
loosely based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), without strict adherence — entries describe
what shipped per release, not every commit. The topmost `## [x.y.z]` entry is
the current published version.

## [1.3.0]

Works with Core Keeper 1.3.1. Since that update the mod still loaded, but the
game dropped the rod itself, so there was nothing to craft or to hold.

### Changed

- **Requires Core Keeper 1.3.1.** This version does not run on 1.3.0 any more;
  stay on 1.2.1 for a 1.3.0 game.

### Fixed

- **The rod is back** at the Iron Workbench. If you opened a world on 1.3.1 with
  an older version of this mod, the game may have removed the rods in it. They
  have to be crafted again.

## [1.2.1]

### Fixed

- **Works on dedicated servers.** The rod now has the same item number on the
  server as on your game, so crafting it on a dedicated server is no longer
  refused. Rods you already own keep working.
- **Switching the rod off no longer moves other mods' items.** Turning the rod
  off in Mod Settings used to shift other mods' recipes at the Iron Workbench
  (Complete Tools' Iron window, for one) until a restart. The rod now leaves an
  empty slot behind and returns to it when switched back on.

## [1.2.0]

Works with Core Keeper 1.3. The update had stopped the mod from loading at all,
so the rod could not be crafted and the radar never appeared.

### Changed

- **Requires Core Keeper 1.3.** This version does not run on 1.2 any more; stay
  on 1.1.1 for a 1.2 game.

## [1.1.1]

### Fixed

- **The arrow ring now centres on your character.** The dig-spot arrows are drawn
  around the player instead of sitting slightly off to the side, so their
  direction reads correctly at a glance.

### Changed

- **Refreshed rod and arrow artwork.**

## [1.1.0]

### Added

- **Enabled toggle** under Options → Mod Settings. Turn the divining rod off
  without uninstalling: the arrow-ring radar stops and the rod is removed from
  the Iron Workbench recipe (a rod already in your inventory stays). Applies
  live — no restart.
- **The rod icon greys out while the mod is off** — a rod kept in your inventory
  or a chest clearly reads as inactive at a glance.

## [1.0.0]

First stable release — the dig-spot radar is now configurable in-game.

### Added

- **In-game settings** under Options → Mod Settings (via the Mod Settings Menu
  framework): tune the radar live — detection range (10-60 tiles), maximum arrows
  shown (1-15), and arrow size.

### Changed

- Now also requires the **Mod Settings Menu** mod (alongside the existing CoreLib
  and Simple Crafting Pool Extender), which hosts the settings screen.

## [0.9.0] - 2026-06-07

First public release — a deliberate pre-1.0 version. The functional scope is
complete.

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
- **Configurable visuals** via a `ModConfig.cs`:
  `radius`, `maxArrows`, `alphaNear/Far`, `scaleNear/Far`, `ringWorldRadius`,
  `arrowBaseScale`, `scanIntervalFrames`. Singleton API shape preserved for a
  future safe-IO config-loader.
