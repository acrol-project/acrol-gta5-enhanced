# ACROL for GTA V Enhanced

The GTA V Enhanced backend of **ACROL** (Arkan's Custom Radio Open Loader). It compiles station packs made with [acrol-core](https://github.com/Harkansky/acrol-core) into the game's own radio data, so custom stations sit on the radio wheel and behave like the game's own.

## Story Mode only

**Never start GTA Online with this or any other mod installed.** ACROL is for Story Mode. Remove the mod files before going online.

## Status

Early development. Nothing is usable yet. Findings from in-game tests are recorded in [docs/native-findings.md](docs/native-findings.md).

## How it works

`acrol gta5 sync` compiles every built pack in your stations folder into a single add-on pack inside the game's `mods` folder. The game loads it at boot. There is no hot reload: after adding or changing stations, run `sync` again and restart the game.

ACROL never modifies the game's original files. It only writes inside the `mods` folder.

## Requirements

You install these yourself. ACROL does not bundle them:

- GTA V Enhanced (PC).
- An ASI loader and OpenRPF, which make the game load archives from the `mods` folder.

More prerequisites may be added as development progresses.

## Roadmap

- **First version:** stations with music, idents, adverts and DJ clips **between** songs, with title and artist on screen.
- **Later:** DJ talking **over** the start and end of songs. The data can be written, but the game has not played it in our tests. See [docs/native-findings.md](docs/native-findings.md).
- **Later:** custom wheel logos, automatic registration, character reactions to the music.

## Building

```
dotnet build
dotnet test
```

## Content policy

This repository contains no copyrighted audio and no Rockstar Games assets, including in its tests. The format code is written from public documentation and our own observations.

## Licence

[MIT](LICENSE). Credit is appreciated.

ACROL is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive. Grand Theft Auto is a trademark of its owner.
