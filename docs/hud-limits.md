# The radio wheel: how ACROL adds stations, and the limits

Looked at on game build 1.0.1158.16. "Read" means read from the files, "seen" means confirmed in the game, "reported" means said by other modders, "open" means nobody here has seen it in the game yet.

## How the wheel works

- `hud.gfx`, inside `update.rpf`, is a Flash movie. It holds one exported clip per station, named like the station's entry in the radio data, for example `RADIO_01_CLASS_ROCK`. (read)
- The game sends the wheel a list of station names. The wheel's script looks up the clip with each name and places it on the circle. (read)
- The game's own clips show a piece of a texture from `hud.ytd`, white on solid black, cut to a full circle. A clip may show a vector shape just as well; the HUD has many of those in other places. (read)

## What ACROL does

For each station, `sync` adds one clip to the player's own `hud.gfx`, named `RADIO_100_ACROL`, `RADIO_101_ACROL` and so on. The clip shows a white vector shape traced from the station's `logoMono`, on a black disc the size of the game's own icons. Everything else in the movie stays as it is, byte for byte, and `uninstall` restores the file exactly.

- No community HUD and no texture change is needed.
- If another mod's HUD is in the `mods` copy, ours is added to that one. Both keep working.
- The file is made on the player's machine from their own game. ACROL does not ship any part of it.

State: the game accepts the changed movie, names of our own, and vector icons (seen). The black disc was added after that test: checked in the files, open in the game.

## Where it is written

Into the copy of `update.rpf` in the `mods` folder, never into the original. Carrying HUD files in our own pack as an overlay was tried first and does not work: the pack loaded, but the game kept showing the HUD from `update.rpf`.

The original archive is encrypted. ACROL does not decrypt it; the player's own OpenRAGE makes the copy. From then on ACROL changes the copy itself:

- The file around `hud.gfx` is 83 MB, and OpenRAGE moves all of it each time `hud.gfx` grows. The archive would reach its maximum of 4 GB after about ten changes. So `sync` has the HUD stored once with 400 KB to spare, and later replaces it in place.

## Known limits

- **Number of icons on the wheel.** The script has no maximum (read). One player with about 57 stations reported seeing only 40 icons, "off" included. If that holds, the limit is in the game's own code, where we cannot change it. The game has 27 stations, so about 12 of ours would be visible; `sync` says so when there are more. (reported, open on Enhanced)
- **Icons shrink when there are many.** The circle has a fixed size. Calculated from the script, in pixels on a 720-line screen:

  | Stations | Icon size |
  |---|---|
  | up to about 20 | 64 (full) |
  | 24 | 57 |
  | 30 | 47 |
  | 40 | 36 |
  | 60 | 25 |

- **Round.** The corners of the logo are cut off, as on the game's own icons.
- **One colour.** Icons are plain white on black, like the game's. Pixels of the logo count as light or dark, with nothing in between. Shades and colours are lost.
- **Detail.** Outlines are limited to 400 corners; the game's own shapes have up to about 200. For very busy logos the smallest parts are dropped. Very small parts (under about 1.5 pixels of 128x128) are always dropped.
- **After a game update** the copy is outdated. `sync` notices and asks for it to be deleted; the next `sync` makes a new one.
- **After installing another HUD mod**, run `sync` again.

## Sources

- [Community hud.gfx for add-on radio stations](https://www.gta5-mods.com/tools/community-hud-gfx-for-add-on-radio-stations), by WildBrick142: the comment about 40 icons. ACROL used this file's slots in its first tests.
- Our own reading of the installed files.
