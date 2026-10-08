# Caveling Divining Rod — Roadmap

Points that are **deliberately cut to stand alone**, not a shopping list for a
release. The useful question is "which point next?", never "what goes into
version X" — a version collects whatever happened to be finished by then.

Each entry records what is already settled and what still has to be decided, so
picking one up does not mean re-deriving the groundwork.

## Dedicated servers — the rod's ObjectID differs from the client's

The rod's `EntityAuthoringDataBlock` is created with the overload that takes no
address (`RegisterRodDataBlock`, `CreateRuntimeInstance<…>(ModInfo.ModId)`),
which gives it a `Guid.NewGuid` address in every process. Modded ObjectIDs are
handed out by a counter in data block address order, so on a dedicated server
the rod can get a different number than on the client — and, because it sorts
at a random position, it shifts every other mod's items in the same way.

**Settled: the mechanism is measured, not inferred.** Complete Tools hit it
first: a fixed item got 32870 and 32873 on two client launches and 32874 on the
server, and crafting it on the server was refused. CoreLib's generated
workbenches have the same defect, reported upstream as [CoreLib #53](https://github.com/CoreKeeperMods/CoreLib/issues/53). Singleplayer
and player-hosted games are unaffected: one process, one numbering.

**Settled: a fixed address alone is not enough.** It pins the rod's own
position, but CoreLib's random blocks still land on either side of it. What
worked in Complete Tools is pre-seeding `ModAPIAuthoring.ObjectIDLookup` in
`EarlyInit` with a fixed ID derived from the name; the converter takes it as
the preferred index and skips the counter. Measured there: the same ID on
client and server, and crafting on the server works. Its code is the model:
`FixedObjectIds.cs`, `ObjectIdSeeder.cs` and `ObjectIdVerifier.cs` — the last
one checks the result against `API.Authoring.ObjectProperties`, because
`GetObjectID` would only echo the seed.

**To decide.** Which ID the rod gets — it needs a range that cannot collide
with Complete Tools' 50000–59999 or with the counter. Whether to keep the
random-address block or switch it to a fixed address as well, which costs
nothing and stops the rod from shifting other mods' items. And whether the
hotbar check in `DiviningRodActivePatch` is affected today: it compares the
inventory's IDs against the client's own `GetObjectID`, so on a dedicated
server the arrow ring may never appear — unchecked, worth one test before the
fix to see the symptom.

## New screenshots — the current ones show the macOS title bar

All three pictures this mod ships — `caveling-divining-rod-arrow.png`,
`-found.png` and `-recipe.png` in `sources/` — were taken as window captures
rather than as full-screen frames, and each carries the macOS title bar with
its three traffic-light buttons and the window title above the game. They need
retaking.

**Settled: it is all three, and it is measurable.** Every one of them is
4336×2804 — not 16:9 — and the bar is visible at the top edge of each. All
three were captured in the same session, so there is no good frame among them
to keep. All three are also in use: `CK_DISCORD_MEDIA` in `.envrc` names them
in order, and they are what the mod.io and Workshop galleries show — those
galleries are filled in by hand, since the publish pipeline uploads the logo
and nothing else.

**Settled: cropping is not the fix, and the repo's crop helper is the wrong
tool for it.** `../utils/crop-center-169.sh` takes the centre 16:9 slice at
*full height* — it narrows the width and leaves the bar exactly where it is.
Cutting the bar off by hand would work but leaves a window-sized frame of a
game that was running windowed, so the letterboxing inside it stays.

**To decide.** Which three moments to capture — the existing set (the arrow
pointing, a find, the recipe) is a reasonable division and worth keeping unless
there is a better one. Whether the retake also covers what has changed in the
mod since June, which needs a pass over `CHANGELOG.md` rather than a guess.
And whether the Discord thread gets the new pictures as a comment, since it
already carries the old ones.
