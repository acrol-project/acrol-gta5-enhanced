# Native radio findings (GTA V Enhanced)

What we have observed ourselves, in our own words. Each entry states the game build it was observed on. Anything not listed here is still a hypothesis.

## Test setup

| Item | Value |
|---|---|
| Game build | 1.0.1158.16 |
| `mods` plugin | OpenRPF 0.3 (`OpenRPF.asi`) |
| ASI loader | `xinput1_4.dll` from the Script Hook V package, placed next to the game executable. `ScriptHookV.dll` itself is not installed. |
| Anti-cheat | BattlEye disabled in the Rockstar Games Launcher |
| Archive tool | OpenRAGE 0.8.0 (GUI for edits, CLI for read-only inspection) |
| Reference pack | A community add-on radio pack (six stations), installed by hand for testing only. It is not part of this project and none of its files are stored here. |

## Questions the hand-built station must answer

| Question | Answer | Observed on |
|---|---|---|
| Does OpenRPF load a pack from `mods` on this build? | Yes. It redirects stock archives to their copies in `mods` and loads a new pack from `mods\update\x64\dlcpacks\<name>\dlc.rpf`. | 1.0.1158.16 |
| Does an add-on station appear on the wheel and play music? | Yes for the reference pack: six stations, with icons, names, and track title and artist. Not yet tested with a pack we built. | 1.0.1158.16 |
| Which audio codec and sample rate does the game accept in our pack? | At least IMA ADPCM at 32 kHz, as a two-channel multi-channel stream in 512 KB blocks. Other codecs and rates are not tested. | 1.0.1158.16 |
| Does an unencrypted archive load? | Yes for a root archive: the `mods` copy of `update.rpf` carries the `OPEN` marker in its header and loads. The reference pack itself carries the same marker value as the original `update.rpf`, so an unencrypted DLC pack is not tested yet. | 1.0.1158.16 |
| Do DJ talk-over, ads and idents work for an add-on station? | They play, but in the reference pack they are baked into one long pre-mixed stream per track list. The game choosing separate DJ, ad and ident clips for an add-on station is not tested. | 1.0.1158.16 |
| How many wheel slots are there, and how do icons attach? | Six add-on stations coexist with the stock ones. Icons and wheel layout come from replacement `hud.gfx` and `hud.ytd` files, not from the pack. Each station's settings carry a slot name of the form `RADIO_30_COMMUNITYSLOT`. The maximum is not known. | 1.0.1158.16 |
| Do engine state, muffling and NPC playback behave as for stock stations? | Engine cut-off and muffling: yes. NPC playback: not checked. | 1.0.1158.16 |
| Is there a lighter registration path than a full copy of `update.rpf`? | Open. Registration needed one line in `dlclist.xml`, which made a 3 GB copy of `update.rpf` in `mods`. | 1.0.1158.16 |

## Shape of a working add-on pack

Observed in the reference pack, described in our own words.

- **Top level:** `content.xml`, `setup2.xml`, and the folders `common` and `x64`.
- **`setup2.xml`:** gives the device name (same as the pack folder name), points to `content.xml`, and enables one change set in the startup group. Pack type is the compatibility-pack type.
- **`content.xml`:** declares four data files and enables them in one change set: the text meta file, the game audio data, the sound data, and the wave pack folder. The two audio data files are declared with a `.dat` name; the files on disk are named `.dat151.rel` and `.dat54.rel`.
- **`common/data/dlctext.meta`:** says the pack has a global text file and additional text.
- **`x64/audio/sfx/<wavepack>/`:** one `.awc` per track list. Each is a single stream of roughly an hour or more.
- **`x64/audio/<name>_game.dat151.rel`:** one station list, one settings entry per station, one or two track lists per station, one text-ID entry per track list.
- **`x64/audio/<name>_sounds.dat54.rel`:** per track list, one streaming sound (with the total duration in milliseconds) that refers to two simple sounds, one per channel. Each simple sound names the wave pack and a wave hash.
- **`x64/data/lang/<language>dlc.rpf`:** one small nested archive per language, each holding `global.gxt2` (station display names) and `trackid.gxt2` (artist and title strings).
- **Track text:** the text-ID entry is a list of pairs: a position in the stream in milliseconds and a text ID. An ID of 1 appears between songs, where no title should show.
- **Station names:** the display names in `global.gxt2` are keyed by hashes that include the hash of each station's settings entry.

## Log

- OpenRPF 0.3 ships `OpenRPF.asi` only, with no ASI loader, although its download page still describes a bundled one. With that file alone in the game folder the game boots normally and the plugin is never loaded.
- With `xinput1_4.dll` added as ASI loader, the game process lists `OpenRPF.asi` among its modules on build 1.0.1158.16, and Story Mode loads a save normally.
- OpenRPF writes its log to `%APPDATA%\Los Santos Multiplayer\OpenRPF.log`. On build 1.0.1158.16 it reports init stages 0 to 7 and "init success", with no pattern errors.
- Redirection works on build 1.0.1158.16. One station name was changed with OpenRAGE 0.8.0, which copied `update\update2.rpf` to `mods\update\update2.rpf` and edited `global.gxt2` in the copy. The radio wheel showed the new name in Story Mode. The OpenRPF log reports "redirect 'mods/update/update2.rpf'" and "successfully loaded modified root RPF". The originals in `update` kept their size and modified time.
- The stock station display names shown on the wheel on this build come from `global.gxt2` in `update2.rpf`, not from `update.rpf`.
- A community add-on pack with six stations works on build 1.0.1158.16. Install steps: pack at `mods\update\x64\dlcpacks\<name>\dlc.rpf`; one `dlcpacks:/<name>/` line in `common\data\dlclist.xml` inside the `mods` copy of `update.rpf`; replacement `hud.gfx` and `hud.ytd` in `x64\data\cdimages\scaleform_generic.rpf` inside the same copy; an empty `rpf.cache.disable` file in the game root. The OpenRPF log shows both archives redirected and loaded.
- That pack was made for the older edition of the game and uses its audio format (IMA ADPCM, 32 kHz). It plays on Enhanced unchanged.
- After OpenRAGE's edits the `mods` copy of `update.rpf` has `OPEN` in bytes 12 to 15 of its header, where the original has `FF FF EF 0F`. It is 3,295,674,368 bytes against 3,122,239,488 for the original.
- OpenRAGE's command-line tool can also write into archives (`put`, `rm`, `mkdir`, `undo`), always into `mods`. That makes automatic `dlclist.xml` registration through it plausible; not tested.
- Not tested: whether the pack works without `rpf.cache.disable`.
