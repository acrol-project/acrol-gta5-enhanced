# The radio wheel and the community HUD: what is possible

Looked at on game build 1.0.1158.16, with the community `hud.gfx` and `hud.ytd` that add slots for extra stations. "Read" means read from the files, "reported" means said by other modders, "open" means nobody here has tested it.

## How it works

- `hud.gfx` is a Flash movie. It holds one exported clip per station, named like the slot in the station's settings, for example `RADIO_49_COMMUNITYSLOT`. (read)
- Each clip shows one tile of 128x128 pixels from a texture in `hud.ytd`. There are five textures of 512x512, 16 tiles each. (read)
- The game sends the wheel a list of station names. The wheel's script looks up the clip with each name and places it on the circle. (read)
- The script that draws the wheel is the same in the community file as in the game's own. Only icons were added. (read)

## What we can do

| | How | State |
|---|---|---|
| Replace the icon of a slot | Draw on its tile | Done by `sync`, not yet seen in the game |
| Use colour | Tiles hold colour; mods with coloured wheels exist | Works in the file; flat white fits the other icons best |
| Use more than our 15 slots | The file has 79 station names, most of them reserved for other mods' stations. One of a mod that is not installed could be borrowed | Possible, but collides when that mod is installed later. Not planned |
| Add new slots | Add clips to the movie and a sixth texture. The format has plenty of room: numbers go to 65,535 and about 1,800 are used | Possible, not built. Our pack would then have to replace `hud.gfx` too |
| Change how the wheel looks or moves | Change the script in the movie | Possible in principle, but every change of the game's own HUD would mean doing it again. Not planned |

The HUD's author says on its download page that everyone may use the file without asking. ACROL still does not ship it.

## Known limits

- **15 slots for ACROL today:** 49 to 56, 59 and 30 to 35. The last six are used by a known radio pack, so they are handed out last.
- **Number of icons on the wheel.** The script has no maximum (read). One player with about 57 stations reported seeing only 40 icons, "off" included. If that holds, the limit is in the game's own code, where we cannot change it. (reported, open on Enhanced)
- **Icons shrink when there are many.** The circle has a fixed size. Calculated from the script, in pixels on a 720-line screen:

  | Stations | Icon size |
  |---|---|
  | up to about 20 | 64 (full) |
  | 24 | 57 |
  | 30 | 47 |
  | 40 | 36 |
  | 60 | 25 |

- **Sharpness.** A tile is 128 pixels wide and a full-size icon covers 64 pixels of 720 lines. That is exact at 1440 lines and somewhat soft at 2160.
- **Fine detail is lost.** The texture format allows four shades along one colour line in every 4x4 pixels. Simple shapes look right; photos do not.
- **One HUD at a time.** Two mods that replace `hud.ytd` cannot both win. `sync` draws on whatever HUD is in the player's `mods` copy of `update.rpf`, so run it again after changing that HUD.
- **Names:** a station whose slot is not in the movie has no icon, and modders report that it can disturb the wheel.

## How `sync` installs the icons

It reads `hud.gfx` to find the tile of each slot, draws the logos on a copy of `hud.ytd`, and puts that copy in ACROL's own pack, declared as an overlay. The player's `update.rpf` is only read.

The game's own packs load archives in the same way, but we have not found one that replaces the HUD like this. **Whether the game accepts it for the HUD is open.** If it does not, the other way is to change `hud.ytd` in the `mods` copy of `update.rpf`, as HUD mods do.

`sync --no-logos` leaves the wheel alone.

## Sources

- [Community hud.gfx for add-on radio stations](https://www.gta5-mods.com/tools/community-hud-gfx-for-add-on-radio-stations), by WildBrick142: free slots, permission, and the comment about 40 icons.
- [Colored Radio Wheel](https://www.gta5-mods.com/misc/colored-radio-wheel-w-blonded-and-lsur): coloured icons, and stations without an icon.
- Our own reading of the installed files.
