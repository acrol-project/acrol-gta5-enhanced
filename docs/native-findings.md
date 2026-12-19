# Native radio findings (GTA V)

What we have observed ourselves, in our own words. Each entry states the game build it was observed on. Anything not listed here is still a hypothesis. Everything is about Enhanced, unless it says Legacy.

## Legacy (build 1.0.3889.0)

- **A pack compiled for Enhanced works unchanged.** An ACROL station appeared on the wheel and played. `mods` was read by RageOpenV 1.0, loaded by `dinput8.dll` from the Script Hook V package.
- The game's own `hud.gfx` is the same file, byte for byte, in both editions. So wheel icons are added in the same way.
- The copy of `update.rpf` takes about 2 GB instead of 3.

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
| Does an add-on station appear on the wheel and play music? | Yes, for the reference pack and for a pack built by our own code, with track title and artist. | 1.0.1158.16 |
| Which audio codec and sample rate does the game accept in our pack? | At least IMA ADPCM at 32 kHz, as a two-channel multi-channel stream in 512 KB blocks. Other codecs and rates are not tested. | 1.0.1158.16 |
| Does an unencrypted archive load? | Yes for a root archive: the `mods` copy of `update.rpf` carries the `OPEN` marker in its header and loads. The reference pack itself carries the same marker value as the original `update.rpf`, so an unencrypted DLC pack is not tested yet. | 1.0.1158.16 |
| Do DJ talk-over, ads and idents work for an add-on station? | Ads, idents and DJ clips between songs: yes, as separate files chosen by the game. DJ lines over songs: not achieved, parked (see below). | 1.0.1158.16 |
| How many wheel slots are there, and how do icons attach? | Six add-on stations coexist with the stock ones. Icons and wheel layout come from replacement `hud.gfx` and `hud.ytd` files, not from the pack. Each station's settings carry a slot name of the form `RADIO_30_COMMUNITYSLOT`. The maximum is not known. | 1.0.1158.16 |
| Do engine state, muffling and NPC playback behave as for stock stations? | Engine cut-off and muffling: yes. NPC playback: not checked, and not planned: hearing one is a matter of chance. | 1.0.1158.16 |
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

## Names and keys

Worked out by hashing candidate names and comparing with the hashes in working files. Hashes are Joaat, case-insensitive.

| Thing | Rule |
|---|---|
| Station list entry | Always named `radio_stations_dlc`. The game's own DLC packs each carry one under that name, so it is looked up per pack. |
| Station entry | Free name, for example `radio_30_<something>`. |
| Wheel slot | The 32-byte name inside the station settings. It must be a name the installed `hud.gfx` knows. The community HUD file lists `RADIO_30_COMMUNITYSLOT` to `RADIO_35_COMMUNITYSLOT`, `RADIO_49_COMMUNITYSLOT` to `RADIO_56_COMMUNITYSLOT`, and `RADIO_59_COMMUNITYSLOT`: fifteen slots. |
| Station display name | `global.gxt2`, keyed by the slot name and by the station entry name. |
| Wave pack | `dlc_<pack>\<file>` (backslash), `<file>` being the `.awc` name without extension. |
| Wave (channel) identifier | Low 29 bits of the hash of `<file>_left` or `<file>_right`. Channels are stored in identifier order. |
| Stream sound | `dlc_<pack>_<file>`; its two channel sounds are `dlc_<pack>_<file>_<file>_left` and `..._right`. |
| Track title and artist | Keys `<number>S` (title) and `<number>A` (artist). The reference pack keeps them in its own `trackid.gxt2`; we keep them in `global.gxt2` (see the log). |
| Position of each title | Markers named `trackid` inside the `.awc`: a number (as a float) and a sample position. Number 1 means "no track". |
| Text-ID entry in the radio data | In the game's own DLC it is named `RTT_` followed by the stream sound's hash as eight hex digits. The reference pack does not follow that rule and its titles still show, so the markers seem to be enough. We write both. |

## Audio container layout (multi-channel IMA ADPCM)

- Header, then per stream a first-chunk index, a stream entry and chunk entries. Stream 0 holds the format, data and seek chunks; each channel is a further stream; markers hang off a channel.
- Data is cut into 512 KB blocks. A block starts with a 24-byte header per channel and a seek table, padded to 2,048 bytes. Then come 2,048-byte chunks, all of one channel, then all of the next.
- A chunk is a 4-byte state (step index, predictor) and 4,088 samples at 4 bits each, low nibble first. With two channels a block holds 127 chunks per channel.
- The data chunk size is stored in 28 bits, so one container holds at most 256 MB: about 2 hours 15 minutes of stereo at 32 kHz.

## How a base-game station is built (Enhanced, build 1.0.1158.16)

Read with OpenRAGE from the installed game, described in our own words. Example: the classic rock station.

- **Station settings** refer to five track lists, not one. Their names follow `<station>_music`, `<station>_music_new`, `<station>_idents`, `<station>_djsolo`; the fifth is a list of 100 entries with category 0 whose name we did not find (very likely the shared adverts).
- **Track list category** is the byte right after the flags: 0 for the 100-entry list, 1 idents, 2 music, 5 DJ solo. The rest of the list has the same bytes as in the add-on pack.
- **Each song is its own audio file**, as are idents (`id_NN`) and DJ solo clips (`mono_solo_NN`). Two larger files, `intro` and `general`, look like banks of DJ lines; not examined.
- **Sound definitions for a song are identical in shape to what we write**: a streaming sound with the same flags and category, and two channel sounds panned 307 and 53.
- **Audio format differs from ours**: 48,000 Hz, codec number 7, container flags `0xFF0C` instead of `0xFF05`, and the data chunk is not readable as stored (OpenRAGE shows a decoded view). No table of first-chunk indexes. Block headers have a different layout from the ADPCM one.
- **Songs carry four kinds of markers**: `trackid` (text number), `beat` (a number, probably tempo), `dj` with the values `intro_start`, `intro_end`, `outro_start`, `outro_end` (hashed), and `rockout` with `start` and `end` (hashed). The `dj` markers are the windows a DJ may talk over; `rockout` presumably drives character reactions to the music.
- Station flags on that station are `0xAA800A54`; working add-on stations use `0xAAA809AA`. Meaning of the bits not known.

## Game-scheduled stations (build 1.0.1158.16)

Third game test: four stations from generated audio in one pack.

- **Separate lists work for an add-on station.** With a music list (three songs), an idents list (three clips) and a DJ solo list (two clips), each clip in its own file, the game plays songs in varying order and sometimes plays an ident or a DJ clip between songs.
- **The game overlaps items.** The next item starts shortly before the song ends, not strictly after. A very short ident can therefore let two songs overlap; idents should be at least a few seconds long.
- **48 kHz ADPCM plays at correct pitch and speed.**
- **Station flags matter.** With the flags of a base-game station (`0xAA800A54`) a stock news segment was heard on our station; with the add-on flags (`0xAAA809AA`) none was heard in the same session. Not a controlled comparison: listening time was short.
- Four add-on stations of ours and six from the reference pack coexisted: no crash, silence or missing wheel entry.

Fourth game test: six stations, each changing one thing from the scheduled control.

- **Stock news confirmed** on the control with base-game flags (`0xAA800A54`), a second time.
- **Stock adverts work on an add-on station.** Referring to the base game's adverts list by its hash (`0xBFEE598E`) from our station settings made real adverts play, with news still present. The adverts are played from the player's own game; nothing of them is in our pack.
- **Our own adverts list works** (category 0): our clip played between a song and an ident.
- **`dj` markers alone change nothing audible.** With intro and outro windows of six seconds marked on every song, idents and DJ solo clips overlapped songs no more than without. So these markers do not move idents or solo clips; whatever uses them (presumably the per-song DJ lines of stock stations) is something we do not write yet.
- **Scheduled stations at 48 kHz** behave like those at 32 kHz.
- Six of our stations plus six from the reference pack coexisted without a crash, silence or missing wheel entry.

### DJ lines over songs (parked: never heard in the game)

- A base-game station keeps its DJ lines in bank files next to the songs: `intro` (69 short clips for a station of about 38 songs), `general` (43), `time` and `to`. These are not streams: one file holds many separate named clips (container flags `0xFF0A`).
- Idents are two-channel streams; DJ solo clips are one-channel streams. Ours are all two-channel and work.
- **Clip names follow the song.** In the `intro` bank a clip is named `<song file name>_01`, `_02`, ...; in `general` it is `general_NN`; in `time`, `morning_NN` and `evening_NN`; in `to`, `to_ad_NN` and `to_news_NN`. Clip identifiers are the low 29 bits of the name's hash.
- **Bank clips are plain MP3 frames** (codec 7) with a 24-byte format chunk, a seek table and one further small chunk. Unlike the song streams, their data is readable as stored.
- **DJ lines go through the game's speech system.** The base speech table (`speech2.dat4.rel`) names the four banks of each station and has voices called `DJ_<station>_INTRO`, `_GENERAL`, `_TIME` and `_TO`.
- **Speech table layout** (type 4): one-byte entries are voices; eight-byte entries are banks (a type byte, three bytes, the bank path's hash); three-byte entries are one per voice-and-context pair: number of variations, then the bank's position in the name table as 16 bits. For the classic rock intro bank there are 35 such entries totalling 69 variations, matching its 69 clips. The file ends with a table of the positions of the bank hashes.
- **How a line is found.** Take the hash of the voice name and the hash of the context name, combine them with exclusive or, write the result in upper-case hexadecimal without leading zeros, and hash that text. The result is the key of the three-byte entry. Found by studying the speech table of a community station (Vice City FM by WildBrick142), then checked against the game's own table: all 15 general, time and "what comes next" keys we tested match, and so do the song introductions of the classic rock station.
- **Clip lengths.** A second entry, named after the same text plus `_VD`, holds the hash of a third entry: the number of clips, then one byte per clip with its length in tenths of a second, rounded, plus one. Presumably this is how the game picks a line that fits the DJ markers.
- **Contexts.** A song's context is the file name of its audio. The others seen on base-game stations are `general`, `morning`, `evening`, `to_ad` and `to_news`. The voice name contains the name stored in the station's settings, which for our stations is the wheel slot name (our reading; not confirmed in the game).
- **Table order.** Unlike the other audio data files, a speech table's index is sorted by the hash alone.
- **Registration.** An add-on pack lists its table in `content.xml` with the type `AUDIO_SPEECHDATA`.
- The community station's four time-of-day keys do not follow the rule. We follow the game's own data.
- **First game test: no DJ voice.** Songs, idents, adverts and news played on both test stations, but no line was heard over a song, with either set of station flags.
- **What that test got wrong compared with working stations.** We then read the official add-on stations that have DJ lines (RADIO_34_DLC_HEI4_KULT, RADIO_37_MOTOMAMI) and the base-game ones. Their speech tables have the same structure as ours, and 28 official packs register `AUDIO_SPEECHDATA` the same way. Differences: (1) the entry name and the stored slot name are the same on every station; ours differed. (2) In 28 add-on songs no intro window starts at zero (0.12 s at the earliest, usually 4 to 5 s) and the outro window normally closes before the song ends; ours touched both ends. (3) Their songs are far longer than our 45 s.
- The game's executable contains the texts `DJ_%s_%s` and `%X_VD`, which agrees with the voice and key rules above, and five DJ line kinds: intro, outro, general, time, to.
- **Second game test: still no DJ voice**, on any of four stations. J: markers and song length corrected. K: J with matching names. L: K with base-game songs and our lines. M: K with our songs and base-game DJ clips. So none of markers, song length, names, song files or clip format is the only cause. Not established in that test: whether the DJ of a base-game station was heard talking over songs in the same session.
- **Ruled out by comparison.** Station record layout, genre, track list settings and the per-track context value (always zero) agree with official DJ stations. Types, order and options in `content.xml` agree with the community DJ station, and its speech table and clip banks have the same structure as ours. The order of speech data and wave packs varies between official packs.
- The game's code is encrypted on disk, so the condition that lets a DJ talk cannot be read from it. We do not work around that protection.
- **A later pack can redefine lines.** Several official packs carry speech keys that already exist in the base table, pointing to their own banks.
- **Third game test: the base-game classic rock DJ still speaks with its own voice** over songs, with a pack loaded that redefines all its lines (39 existing entries, plus four songs that have none). So base-game DJs do talk on this setup, and the game did not use our lines there.
- **Our clip banks were marked as encrypted but are not.** Up to then we wrote container flags `0xFF03`, copied from the community DJ station. In the game's own banks we sampled, flags `0xFF0A` and `0xFF0B` go with encrypted clips and `0xFF01` with clips in the clear. OpenRAGE decrypted our clips into noise because of that bit; read without decryption they match the recordings. We now write `0xFF01`, and both OpenRAGE and a separate decoder return the recorded lines. The community station has the same mismatch, and it was made for the older edition of the game, so it is no proof that Enhanced accepts it.
- This does not explain by itself why the base-game voice was heard rather than silence or noise. Not known: whether the game looks in the base table first, or does not use our table at all.
- **First four bytes of the data block** grow with each official release, so they are probably a build number. Ours was lower than that of every official speech table made since the DJ clip lengths exist. Speech tables now carry the value of an official pack with DJ lines. No proof that the game checks it: two older official tables have lower values.
- **Fourth game test: our voice was not heard on any station.** The pack had corrected clips and build number, replaced the classic rock DJ, and carried stations K (our songs), L (base-game songs) and M (our songs, base-game DJ clips), all with the community DJ station's flags. The loader log shows that pack loaded. The clip fault was real but was not the only cause.

**Decision: parked.** Four test rounds without one line heard. DJ clips play between songs instead, which works. What is known when someone picks this up again:

- Works: the key rule, table layout and clip banks read back correctly and match the game's own data in shape.
- Best remaining guess, not proven: the game does not use an add-on pack's speech table for radio DJs on this build, or looks at it only under a condition we have not found. It would explain both the silent stations and the unchanged classic rock DJ.
- Not tried: a community station with a talking DJ installed unchanged on this build. If its DJ is silent too, the limit is in the game and not in our files. This is the cheapest next test.
- Not tried: compressed clips (codec 7) as in the game's own banks; a speech table in a copy of a base-game archive instead of an add-on pack.
- The writers stay in the code, with their tests: `SpeechTable`, `AwcBankWriter`, `RadioStation.DjLines`.

## Loudness

First station made with `acrol build` and `acrol gta5 sync` (three songs, one DJ clip): it works in the game on build 1.0.1158.16, but was clearly quieter than the stock stations.

- **Cause: the level of the audio itself.** Measured from the decoded files with ffmpeg, as integrated loudness: 27 base-game songs from seven stations lie between -6.1 and -11.5 LUFS, mostly around -9.3, with true peaks around 0 dB. Stereo idents are mostly between -9 and -12. Our songs were at -16, the level of a built pack.
- **DJ clips and many adverts are one-channel files** at about -13 LUFS (DJ clips from -9.5 to -15.3). Their two channel sounds play the same wave on the left and on the right, which adds 3 dB, so they reach about -10 as heard.
- **No volume setting is involved.** In 15 lists of three stations, the first sound has the same settings as ours, and no volume field. Adverts differ in one flag value (`0xAA90A6AA`). Station records differ from ours in their flags only. The reference pack has our station flags, and its audio lies between -8.5 and -11.9 LUFS.
- **Headroom field** of the audio format chunk: ours is 0. Base-game files hold values from about -200 to 415, probably hundredths of a decibel. Whether the game uses it is not known; it is too small to explain the difference.
- **Fix:** `sync` brings everything to -9.5 LUFS plus the author's `gainDb`, -6 at most, with a limiter at -1 dB. The first station's songs then measure -9.7. Confirmed by ear in the game: the volume matches the stock stations.

## Wheel icons

- The community `hud.ytd` holds five 512x512 sheets (BC1, one mip level) named `gtav_radio_stations_texture_512` and `..._texture02_512` to `..._texture05_512`. Each is a grid of 4 by 4 icons of 128x128, white on black. The free slots are tiles with the text `COMMUNITY SLOT NN`.
- Tiles are opaque: white on solid black, pixel data in plain order, no tiling.
- `hud.gfx` links each slot name to its tile: exported clip, then shape, then a picture fill whose position gives the tile.
- **An overlay does not work.** We put a changed `hud.ytd` in our own pack as an overlay archive (`RPF_FILE`), the way the game's packs load others. Tested on build 1.0.1158.16: the loader log shows that the pack loaded, but the wheel still showed the old icon, so the HUD in `update.rpf` wins.
- **Now:** `sync` adds clips with vector shapes to `hud.gfx` in the `mods` copy of `update.rpf`, under names of our own (`RADIO_100_ACROL`). Checked outside the game: OpenRAGE verifies the whole archive without errors, all other bytes of the movie are unchanged, and the shape read back matches the logo. Confirmed in the game on build 1.0.1158.16: the station and its logo show without the community HUD.
- **Black disc.** The first vector icons had no background and were harder to read than the stock ones. All 27 stock icon shapes are a full circle, 1280 units wide, filled with a piece of a white-on-black texture. Ours now have a black disc of the same size under the white shape. Confirmed in the game: the icon looks like the stock ones.
- A test with a copy of the untouched game archive: one `sync` gives a complete setup in 16 seconds. A second one leaves the archive as it is. `uninstall` restores `hud.gfx` and `dlclist.xml` exactly. The same holds for a copy that has the community HUD.
- Possibilities and limits: [hud-limits.md](hud-limits.md).

## Our own writers

- The tests below used a temporary command, `spike-pack`, which built test stations from generated tones with our own code: archive, audio container, sound data, radio data and text. `acrol gta5 sync` has replaced it; commit `4312f1c` is the last one that has it.
- OpenRAGE 0.8.0 reads the result without errors (`verify`), lists the expected entries, and decodes the audio to the tones we generated, with left and right as intended.
- First game test, build 1.0.1158.16, with the reference pack also installed: the station is on the wheel under its name, the slot 49 icon is white text reading "COMMUNITY SLOT 49", audio plays with correct stereo, the stream loops, engine cut-off and muffling work, and the reference pack's six stations are unaffected. This also shows an unencrypted DLC pack loads.
- In that test the share prompt appeared during tracks and not between them, so the `trackid` markers are read. Title and artist did not show. Track text was only in the pack's `trackid.gxt2`, with numbers from 31000.
- The game's own DLC packs carry no `trackid.gxt2`; their track text is in the base game's table.
- Second game test, same build, reference pack still installed. Each track stored its text in a different table. Title and artist showed for the track with text in both tables and for the track with text in `global.gxt2` only. They did not show for the track with text in `trackid.gxt2` only. The reference pack's titles kept showing. So with two add-on packs that each carry a `trackid.gxt2`, ours was not read, while every pack's `global.gxt2` is.
- Decision: our packs store track text (`<number>S`, `<number>A`) in `global.gxt2`, carry no `trackid.gxt2`, and declare no additional text. That last variant (no `trackid.gxt2` at all) is built but not yet tried in the game.
- Track text numbers from 31000 work.

## A station as an OpenIV package (.oiv): tried and set aside

In December 2026 we built an export of one station as an `.oiv` package, for players who use a mod manager and not ACROL. It was tested with OpenRAGE 0.9.0 and in the game (Enhanced 1.0.1158.16), and then dropped: a package cannot bring a wheel icon, and a package's station did not play next to ACROL's own pack. The code was not released. What was learned:

**The package**

- **The pack must be described file by file.** A package that carries a finished `dlc.rpf` as one file is installed into the game folder itself. A package with `<archive path="update\x64\dlcpacks\<name>\dlc.rpf" createIfNotExist="True" type="RPF7">` and one `<add>` per file, the language archives nested the same way, is built in `mods`.
- The line in `dlclist.xml` is an XML addition (`<add xpath="/SMandatoryPacksData/Paths" append="Last">`) inside `update\update.rpf`, the form OpenRAGE's own `dlc new --oiv` writes. The player's other entries stay.
- The archive OpenRAGE builds from such a package is unencrypted (`OPEN`), like the ones we write, and its files are byte for byte those of the package.
- On a copy of the Legacy files, the package and our own pack left each other's files alone: `sync` and `uninstall` kept the package's pack and its line, and the package kept `hud.gfx` and our line.
- Nobody hands out names to packages, so every name followed from a hash of the station's id: the pack `acrol_<start of the id>_<6 hex digits>`, the station `RADIO_99_<PACK>`, text numbers in a block of 1000 from 100,000 up, and a wheel order from 200,000.

**In the game**

- A pack built by the installer loads, and alone its station plays, also next to a community radio pack.
- Title and artist show with text numbers far above 65,535.
- **A station whose name the HUD does not know leaves a gap on the wheel.** Pointing at the gap selects it, and its name and song show in the middle, but nothing lights up. A package cannot carry an icon: the HUD is the game's own file.
- **First test, next to our own pack.** Our pack had `acrol_game.dat151.rel` and `acrol_sounds.dat54.rel`, the package `acrol_emo_redn_fecf2e_game…` and `…_sounds…`. Our own station was missing from the wheel. The package's station was there, showed title and artist for a moment, and stayed silent.
- **Second test.** The package's data files were renamed to have no underscore before `_game` and `_sounds` (`acrolemorednfecf2e_game…`), and its sounds no longer shared file names with ours. Our own station was back on the wheel and played. The package's station still did not play.
- **Our reading of the first test:** the game tells radio and sound data apart by the part of the file name before the first underscore, so both packs were `acrol` and the later one took the place of the earlier. The game's own 37 packs fit: 35 have no underscore there (`dlctuner_game`, although the wave pack is `dlc_tuner`), the two that have one are from 2023 and start differently (`dlcmp2023_1`, `dlc23_2`), and since 2024 the names have a hyphen (`dlc24-1`, `dlc24-2`). The same data name does appear in two of the game's packs where one updates the other (`dlcthelab`).
- **Open: why the package stayed silent in the second test.** What the two packs still shared was the start of the wave pack name: `dlc_acrol` and `dlc_acrol_emo_redn_fecf2e`. If the game finds a wave pack by the start of its name, the package's sounds were looked up in ours. Not tested. Against it: the game has `dlc_tuner` next to `dlc_tuner_music`, and three more such pairs, though each pair is in one pack.
- For any future pack of ours next to `acrol`: share neither the start of the data file names nor the start of the wave pack name.

## Log

- RageOpenV 1.0 works on Enhanced 1.0.1158.16 in place of OpenRPF, with `xinput1_4.dll` from Script Hook V as ASI loader: stations on the wheel with their icons, sound plays (18 December 2026). OpenRAGE 0.9.0 fetched it with **Download and install**.
- The same button on Legacy 1.0.3889.0, with neither file in the game folder, installs Ultimate ASI Loader 10.1.2 as `dinput8.dll` and RageOpenV 1.0. That works.
- On Enhanced without a loader, the button also installs that `dinput8.dll`. The game then crashes about 20 seconds into loading, twice out of two starts. `GTA5_Enhanced.exe` itself does not ask Windows for `dinput8.dll` (its import table names `XINPUT1_4.dll`, `VERSION.dll` and `WINMM.dll`, among others), but the crash dumps list the file as loaded late, after the Social Club library. `RageOpenV.asi` is not among the loaded modules at the crash, which is a call to address 0. We did not try the same loader under the name `xinput1_4.dll`.
- OpenRPF 0.3 ships `OpenRPF.asi` only, with no ASI loader, although its download page still describes a bundled one. With that file alone in the game folder the game boots normally and the plugin is never loaded.
- With `xinput1_4.dll` added as ASI loader, the game process lists `OpenRPF.asi` among its modules on build 1.0.1158.16, and Story Mode loads a save normally.
- OpenRPF writes its log to `%APPDATA%\Los Santos Multiplayer\OpenRPF.log`. On build 1.0.1158.16 it reports init stages 0 to 7 and "init success", with no pattern errors.
- Redirection works on build 1.0.1158.16. One station name was changed with OpenRAGE 0.8.0, which copied `update\update2.rpf` to `mods\update\update2.rpf` and edited `global.gxt2` in the copy. The radio wheel showed the new name in Story Mode. The OpenRPF log reports "redirect 'mods/update/update2.rpf'" and "successfully loaded modified root RPF". The originals in `update` kept their size and modified time.
- The stock station display names shown on the wheel on this build come from `global.gxt2` in `update2.rpf`, not from `update.rpf`.
- A community add-on pack with six stations works on build 1.0.1158.16. Install steps: pack at `mods\update\x64\dlcpacks\<name>\dlc.rpf`; one `dlcpacks:/<name>/` line in `common\data\dlclist.xml` inside the `mods` copy of `update.rpf`; replacement `hud.gfx` and `hud.ytd` in `x64\data\cdimages\scaleform_generic.rpf` inside the same copy. The OpenRPF log shows both archives redirected and loaded.
- That pack was made for the older edition of the game and uses its audio format (IMA ADPCM, 32 kHz). It plays on Enhanced unchanged.
- After OpenRAGE's edits the `mods` copy of `update.rpf` has `OPEN` in bytes 12 to 15 of its header, where the original has `FF FF EF 0F`. It is 3,295,674,368 bytes against 3,122,239,488 for the original.
- OpenRAGE's command-line tool can also write into archives (`put`, `rm`, `mkdir`, `undo`), always into `mods`. `sync` uses `put` for the first change to `dlclist.xml` and `hud.gfx`.
