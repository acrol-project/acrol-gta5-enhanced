# ACROL for GTA V

The GTA V backend of **ACROL** (Arkan's Custom Radio Open Loader). It compiles station packs made with [acrol-core](https://github.com/acrol-project/acrol-core) into the game's own radio data, so custom stations sit on the radio wheel and behave like the game's own. It supports both PC editions, **Enhanced** and **Legacy**. The repository is named after the one it started with.

## Story Mode only

**Never start GTA Online with this or any other mod installed.** ACROL is for Story Mode. Remove the mod files before going online.

## Download

This tool comes with the [ACROL app](https://github.com/acrol-project/acrol-app/releases/latest), which runs it for you. Follow the [install guide](docs/install.md).

## Status

Early development. `acrol gta5 sync` compiles and installs stations with songs, idents, adverts and DJ clips between songs. Findings from in-game tests are recorded in [docs/native-findings.md](docs/native-findings.md).

## Guides

- [Install ACROL](docs/install.md), from a clean game to a station on the wheel.
- [Make your own station](https://github.com/acrol-project/acrol-core/blob/main/docs/make-a-station.md)

## How it works

`acrol gta5 sync` compiles every built pack in your stations folder into a single add-on pack inside the game's `mods` folder. The game loads it at boot. There is no hot reload: after adding or changing stations, run `sync` again and restart the game.

Put your `.radiopack` files in `Documents\ACROL\stations`, close the game, then run:

```
acrol gta5 sync --openrage "C:\path\to\openrage.exe"
```

The location of OpenRAGE is needed once; after that, `acrol gta5 sync` is enough.

If you have both editions, the commands work on Enhanced unless you add `--edition legacy`. `acrol gta5 games` shows what you have. Both use the same stations folder, and the compiled stations are the same for both.

It shows what each station will get, compiles everything, and asks before writing to the game folder. `--dry-run` only looks. `--output <file>` compiles without touching the game. Run `acrol-gta5 --help` for all options.

`sync` writes two files, both in the game's `mods` folder:

- `mods\update\x64\dlcpacks\acrol\dlc.rpf`: your stations.
- `mods\update\update.rpf`: a copy of the game's own file (3 GB, or 2 GB for Legacy), made the first time. ACROL adds one line to its `dlclist.xml`, so that the game loads the stations, and one icon per station to its `hud.gfx`.

**No administrator rights needed.** The Rockstar Games Launcher makes the game folder read-only for normal programs. When that is so, `sync` asks Windows once, after you agreed to the changes, to let your account change `mods`. Nothing else in the game folder is opened up, but from then on other programs you run can change `mods` too.

To see which stations are in the game, which have changed since, and whether anything in the setup is missing or outdated:

```
acrol gta5 status
```

It changes nothing.

To take ACROL out of the game:

```
acrol gta5 uninstall
```

This removes the stations, and restores both files inside the copy of `update.rpf`. The copy itself stays, because other mods may use it. Your `.radiopack` files stay too.

**After a game update**, `status` and `sync` tell you that the copy is outdated. Run `acrol gta5 sync --replace-copy`: after asking, it deletes the old copy and makes a new one. Changes by other mods in that copy have to be installed again.

Sound is brought to the level of the game's own stations, which is louder than that of a built pack. An author's `gainDb` still counts.

Each station keeps its place on the wheel: the places are remembered in `gta5-enhanced.json` and `gta5-legacy.json` in the stations folder, and you can edit that file.

The wheel icon is made from the station's `logoMono`: light parts become a white shape on a black disc, like the game's own icons. The icon is round, so anything in the corners of the logo is cut off. Without a `logoMono`, the colour logo is used, which rarely looks good. The wheel may show only about 12 added stations. See [docs/hud-limits.md](docs/hud-limits.md).

Do not share the files that `sync` makes: they contain your stations' music and parts of the game. Share `.radiopack` files you have the rights to instead.

Not supported yet: scheduling wishes (`rotation`, `weight`), and DJ clips about one particular song.

ACROL never modifies the game's original files. It only writes inside the `mods` folder.

## Requirements

You install these yourself. ACROL does not bundle them. The [install guide](docs/install.md) goes through them one by one.

- GTA V Enhanced or Legacy, on PC.
- The .NET 10 runtime, only if you build ACROL yourself. The download includes it.
- [OpenRAGE](https://github.com/Two-Play/openrage), which `sync` uses to copy the game's `update.rpf`. Start its program once first, so that it sets itself up for your game.
- An ASI loader and RageOpenV. Together they make the game load archives from the `mods` folder. OpenRAGE can fetch RageOpenV for both editions, and the loader for Legacy. OpenRPF 0.2 or newer (Enhanced) works too.
- About 4 GB of free space on the game's drive.

You do not need a community HUD file.

## Roadmap

- **Done (0.1.0):** stations with music, idents, adverts and DJ clips **between** songs, with title and artist on screen.
- **Done (0.2.0):** the [ACROL app](https://github.com/acrol-project/acrol-app), with a station maker.
- **Done (0.3.0):** GTA V Legacy, and switching between games in the app.
- **Done (0.4.0):** changing a station you added, also one that someone else made.
- **Later:** DJ talking **over** the start and end of songs. The data can be written, but the game has not played it in our tests. See [docs/native-findings.md](docs/native-findings.md).
- **Later:** a pleasant starter station as an optional download, made only of music free to share (CC0), with the source of every song listed.
- **Later:** character reactions to the music.

## Building

This repository holds only what is about GTA V. What every game needs, such as asking before changes, status and the command line, comes from `Acrol.Backends` in acrol-core.

[acrol-core](https://github.com/acrol-project/acrol-core) must be in a folder next to this one, named `acrol-core`.

```
dotnet build
dotnet test
```

To use your own build, publish both programs into one folder. `acrol` finds its GTA V part there:

```
dotnet publish ../acrol-core/src/Acrol.Cli -c Release -o ACROL-folder
dotnet publish src/Acrol.Gta5.Cli -c Release -o ACROL-folder
```

Releases are made in [acrol-app](https://github.com/acrol-project/acrol-app), from this repository and the two others.

## Content policy

This repository contains no copyrighted audio and no Rockstar Games assets, including in its tests. The format code is written from public documentation and our own observations.

## Code signing policy

Releases are not signed yet. How we plan to sign them, who approves it, and our privacy statement: [Code signing policy](docs/code-signing.md).

## Licence

[MIT](LICENSE). Credit is appreciated.

ACROL is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive. Grand Theft Auto is a trademark of its owner.
