# ACROL for GTA V Enhanced

The GTA V Enhanced backend of **ACROL** (Arkan's Custom Radio Open Loader). It compiles station packs made with [acrol-core](https://github.com/Harkansky/acrol-core) into the game's own radio data, so custom stations sit on the radio wheel and behave like the game's own.

## Story Mode only

**Never start GTA Online with this or any other mod installed.** ACROL is for Story Mode. Remove the mod files before going online.

## Status

Early development. `acrol gta5 sync` compiles and installs stations with songs, idents, adverts and DJ clips between songs. Findings from in-game tests are recorded in [docs/native-findings.md](docs/native-findings.md).

## How it works

`acrol gta5 sync` compiles every built pack in your stations folder into a single add-on pack inside the game's `mods` folder. The game loads it at boot. There is no hot reload: after adding or changing stations, run `sync` again and restart the game.

Put your `.radiopack` files in `Documents\ACROL\stations`, close the game, then run:

```
acrol gta5 sync
```

It shows what each station will get, compiles everything, and asks before writing to the game folder. `--dry-run` only looks. `--output <file>` compiles without touching the game. Run `acrol-gta5 --help` for all options.

Sound is brought to the level of the game's own stations, which is louder than that of a built pack. An author's `gainDb` still counts.

Each station keeps its place on the wheel: the places are remembered in `gta5-enhanced-slots.json` in the stations folder, and you can edit that file. There are 15 places.

A station's `logoMono` (or else its small colour logo) is drawn on its place on the wheel. For that, `sync` reads the HUD textures in your `mods` copy of `update.rpf` and puts a changed copy in ACROL's pack. This is new and not yet confirmed in the game; `--no-logos` turns it off. See [docs/hud-limits.md](docs/hud-limits.md).

The compiled pack contains your stations' music and a copy of your HUD textures, so do not share it. Share `.radiopack` files you have the rights to instead.

Not supported yet: scheduling wishes (`rotation`, `weight`), and DJ clips about one particular song.

ACROL never modifies the game's original files. It only writes inside the `mods` folder.

## Requirements

You install these yourself. ACROL does not bundle them:

- GTA V Enhanced (PC).
- An ASI loader and OpenRPF, which make the game load archives from the `mods` folder.
- A copy of `update.rpf` in `mods\update`, whose `common\data\dlclist.xml` has the line `<Item>dlcpacks:/acrol/</Item>`. You add it once, with a tool such as OpenRAGE, and again after each game update.
- The community HUD files with extra wheel slots, in that same copy.

More prerequisites may be added as development progresses.

## Roadmap

- **First version:** stations with music, idents, adverts and DJ clips **between** songs, with title and artist on screen.
- **Later:** DJ talking **over** the start and end of songs. The data can be written, but the game has not played it in our tests. See [docs/native-findings.md](docs/native-findings.md).
- **Later:** automatic registration, character reactions to the music.

## Building

[acrol-core](https://github.com/Harkansky/acrol-core) must be in a folder next to this one, named `acrol-core`.

```
dotnet build
dotnet test
```

## Content policy

This repository contains no copyrighted audio and no Rockstar Games assets, including in its tests. The format code is written from public documentation and our own observations.

## Licence

[MIT](LICENSE). Credit is appreciated.

ACROL is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive. Grand Theft Auto is a trademark of its owner.
