# Caveling Divining Rod

A Core Keeper mod that adds a craftable dowsing rod. Hold it in your hotbar and
a HUD arrow ring shows you the direction to the nearest **dig spots** within a
30-tile radius (adjustable in-game) — the gold-coloured arrows fade and shrink
with distance so closer opportunities stand out.

No clicking, no use-action — the rod works passively while held.

## Features

- **Craftable in Iron Workbench.** Recipe: 4× Copper Bar, 1× Iron Bar, 1×
  Mechanical Part, 5× Slime. Iron-tier balanced.
- **HUD arrow ring.** Up to 5 nearest dig spots within 30 tiles get an arrow
  pointing toward them, positioned on a ring around the player.
- **Distance encoding.** Arrows linearly fade (alpha 1.0 → 0.4) and shrink
  (scale 1.0 → 0.6) from near to far edge — the closest spot's arrow is
  brightest and biggest.
- **Passive while held.** No mouse-click activation; the rod works whenever it
  sits in any hotbar slot.
- **Auto-hides during inventory / menus / load screens** — never overlaps the
  Vanilla UI.
- **Configurable in-game.** Open **Options → Mod settings** to tune the radar
  live — detection range, arrow count, and arrow size — or switch the rod off
  entirely (its radar and Iron Workbench recipe disappear; a rod you already
  have stays, shown greyed out). No config files.
- **English and German.** Tooltip name + description follow the in-game
  language.

## Requirements

- Core Keeper 1.3.1 (verified on 1.3.1.3); version 1.2.1 is the last for 1.3.0,
  1.1.1 the last for 1.2
- [CoreLib](https://mod.io/g/corekeeper/m/corelib) — required dependency (item registry + entity mapping)
- *Simple Crafting Pool Extender* — required dependency. Lets workbenches
  show a 4th+ tab when mods (this one or others) add new items to a vanilla
  recipe list.
- *Mod Settings Menu* — required dependency. Hosts the in-game settings
  screen (Options → Mod settings) where the radar is tuned.

## Installation

Subscribe in-game through the **Mods** menu (or on the mod.io website) and
restart the game. CoreLib, the Pool Extender, and the Mod Settings Menu must
all be installed alongside this mod.

## How to use

1. Build / be near an **Iron Workbench**.
2. Open the workbench UI and find the rod's recipe.
3. Craft the rod with the materials above.
4. Put it in any **hotbar slot** (1–10). It does not need to be the actively
   selected slot — any slot counts.
5. Walk around. Once a dig spot is within 30 tiles, its arrow appears on the
   ring around you. The arrow rotates to point at the spot and brightens as
   you get closer.

## Known Limitations

- **No multi-icon dig-spot variants.** All six vanilla dig-spot variants
  (`DiggingSpot`, `…Nature`, `…Sea`, `…Desert`, `…Lava`, `…Excavation`) share
  one arrow sprite. A per-biome arrow variant is a 1.x candidate.
- **Singleplayer focus.** Tested in singleplayer; multiplayer behaviour has not
  been verified end-to-end. The ECS-side query picks the world with the most
  dig-spot entities, which should work on both client and dedicated server, but
  corner cases may exist.
- **No save-game / inventory state.** The rod does not remember which spots
  you've dug — it shows whatever is currently spawned in the world.

## Localisation

The mod ships **English and German** and follows the in-game language.
Translations to other Core Keeper languages are welcome — open an issue or
pull request on the source repository.

## License

Personal-use, non-commercial — Pugstorm Core Keeper EULA. Built against the
official `CoreKeeperModSDK`. Source on GitHub; contributions and translations
welcome.
