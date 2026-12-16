# Install ACROL for GTA V Enhanced

This guide starts from a clean game and ends with a test station on the radio wheel. Tested with game build 1.0.1158.16 on Windows 11.

> **Story Mode only.** Never start GTA Online with mods installed. [Take the mods out](#take-everything-out-again) before you go online.

ACROL never changes the game's original files. Everything it writes goes into a separate `mods` folder.

## What you need

- GTA V **Enhanced**. The Legacy edition is not supported.
- About 4 GB of free space on the game's drive.
- The programs below. They are made by others, and ACROL does not include them.

"The game folder" means the folder that contains `GTA5_Enhanced.exe`.

## 1. Make the game load mods

1. **ASI loader.** Download [Script Hook V](http://www.dev-c.com/gtav/scripthookv/) and copy only `xinput1_4.dll` from it to the game folder. ACROL does not need the rest.
2. **OpenRPF.** Download [OpenRPF](https://www.gta5-mods.com/tools/openrpf-openiv-asi-for-gta-v-enhanced) and copy `OpenRPF.asi` to the game folder. It makes the game read the `mods` folder.
3. **An empty file** named `rpf.cache.disable` in the game folder. All our tests had it; whether it is needed is not known. In PowerShell, with your own game folder:

   ```powershell
   New-Item -ItemType File "C:\path\to\game\rpf.cache.disable"
   ```

4. **BattlEye**, the anti-cheat for GTA Online, may keep mods from loading. Rockstar lets you turn it off for Story Mode: see their [BattlEye FAQ](https://support.rockstargames.com/articles/1nenwhZlVrJY6CTFeSS2Fx/grand-theft-auto-battl-eye-faq). Turn it on again before you play online.

Start Story Mode once, to see that the game still runs, then close it.

## 2. Set up OpenRAGE

ACROL uses OpenRAGE to copy one of the game's files into the `mods` folder.

1. Download [OpenRAGE](https://github.com/Two-Play/openrage/releases/latest) for Windows and unzip it somewhere you will keep it.
2. Start `openrage-gui.exe` once and let it find your game and finish its setup. Its own [getting started](https://openrage.dev/getting-started/) page has the details.

Remember where `openrage.exe` is.

## 3. Install ACROL

There is no ready-made download yet, so you build it once. Install [Git](https://git-scm.com/), the [.NET 10 SDK](https://dotnet.microsoft.com/download) and, if you want to make stations yourself, [ffmpeg](https://ffmpeg.org/download.html):

```powershell
winget install Git.Git Microsoft.DotNet.SDK.10 Gyan.FFmpeg
```

Open a **new** PowerShell window, go to a folder for the source code, and run these one by one:

```powershell
git clone https://github.com/acrol-project/acrol-core
```

```powershell
git clone https://github.com/acrol-project/acrol-gta5-enhanced
```

```powershell
dotnet publish acrol-core\src\Acrol.Cli -c Release -o "$HOME\ACROL"
```

```powershell
dotnet publish acrol-gta5-enhanced\src\Acrol.Gta5.Cli -c Release -o "$HOME\ACROL"
```

Both programs go into the same folder on purpose: `acrol` finds its GTA V part there. To be able to type `acrol` anywhere, add that folder to your PATH:

```powershell
[Environment]::SetEnvironmentVariable("Path", [Environment]::GetEnvironmentVariable("Path", "User") + ";$HOME\ACROL", "User")
```

Open a new PowerShell window again and check that this prints a list of commands:

```powershell
acrol gta5 --help
```

## 4. Add a station

Put `.radiopack` files in `Documents\ACROL\stations`. Create the folder if it does not exist.

No station at hand? Make the test station, which plays generated tones. This needs ffmpeg:

```powershell
acrol example test-station
```

```powershell
acrol build test-station
```

Then move `synthetic-fm.radiopack` into the stations folder. To make a real one, see [Make your own station](https://github.com/acrol-project/acrol-core/blob/main/docs/make-a-station.md).

## 5. Put it in the game

Close the game and run this with the place of your `openrage.exe`:

```powershell
acrol gta5 sync --openrage "C:\path\to\openrage.exe"
```

It shows what it is going to write and asks first. If it lists something under "Check before playing", fix that. The first run copies a 3 GB file. After that, `acrol gta5 sync` is enough.

Start **Story Mode**, get into a car and open the radio wheel. Your station comes after the game's own.

## Day to day

| You want to | Do this |
|---|---|
| Add, change or remove a station | Change the files in the stations folder, close the game, run `acrol gta5 sync`. To remove the last one, use `uninstall`. |
| See what is in the game and whether it is up to date | `acrol gta5 status` |
| Continue after a game update | Delete `mods\update\update.rpf` in the game folder, then run `acrol gta5 sync`. Other mods that changed that file have to be installed again. |

A game update can also stop the ASI loader or OpenRPF from working until their makers update them.

## When something is wrong

Run `acrol gta5 status` first. It finds most problems and says what to do.

| What you see | What to try |
|---|---|
| The station is not on the wheel | Check step 1, BattlEye included. Then look at the end of `%APPDATA%\Los Santos Multiplayer\OpenRPF.log`: no new lines since you started the game means the loader or OpenRPF did not load. |
| The station is there without its icon | Another HUD mod may have replaced it. Run `acrol gta5 sync` again. |
| The icon is a plain ring or a shapeless blot | The station has no usable `logoMono`. `sync` says why. |
| "OpenRAGE could not do ..." | Finish step 2 for this game. |
| Access denied | Your account may not write to the game folder. Run PowerShell as administrator. |
| The game does not start | Run `acrol gta5 uninstall`. If that is not enough, rename the `mods` folder: the game then runs on its original files. |

## Take everything out again

1. Close the game and run `acrol gta5 uninstall`. This removes the stations from the game and keeps your `.radiopack` files.
2. If you use no other mods, delete the `mods` folder to get 3 GB back.
3. **Before going online**, also remove `xinput1_4.dll`, `OpenRPF.asi` and `rpf.cache.disable` from the game folder, along with any other mods, and turn BattlEye back on.
