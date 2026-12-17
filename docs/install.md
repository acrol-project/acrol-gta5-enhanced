# Install ACROL for GTA V Enhanced

This guide starts from a clean game and ends with a station on the radio wheel. Tested with game build 1.0.1158.16 on Windows 11.

> **Story Mode only.** Never start GTA Online with mods installed. [Take the mods out](#take-everything-out-again) before you go online.

ACROL never changes the game's original files. Everything it writes to the game goes into a separate `mods` folder.

## What you need

- GTA V **Enhanced**. The Legacy edition is not supported.
- About 4 GB of free space on the game's drive.
- Three programs made by others, which ACROL does not include. The steps below go through them.

"The game folder" means the folder that contains `GTA5_Enhanced.exe`.

## 1. Start ACROL

1. Download `ACROL-<version>-GTA5-Enhanced.zip` from the [latest release](https://github.com/acrol-project/acrol-app/releases/latest).
2. Right-click the zip, choose **Properties**, tick **Unblock** if it is there, and press OK. Otherwise Windows may refuse to start the programs.
3. Right-click it again and choose **Extract All**. Pick a folder you will keep, such as `C:\Users\<you>`. The zip has a folder `ACROL` inside.
4. Open that folder and double-click `ACROL.exe`. It needs the `app` folder next to it, so leave it where it is. To start it from your desktop, right-click it and make a shortcut.

ACROL is [not signed yet](code-signing.md). If Windows shows "Windows protected your PC", choose **More info**, then **Run anyway**, provided that you downloaded it from the page above.

The app opens on **Setup**, which lists what your game needs, with buttons for the download pages. Go back to it after each of the next steps: what is done gets a green tick.

## 2. Make the game load mods

Setup has a button **Open game folder**. If it says that the game was not found, choose the game folder there first.

1. **ASI loader.** Download [Script Hook V](http://www.dev-c.com/gtav/scripthookv/) and copy only `xinput1_4.dll` from it to the game folder. ACROL does not need the rest.
2. **OpenRPF.** Download [OpenRPF](https://www.gta5-mods.com/tools/openrpf-openiv-asi-for-gta-v-enhanced) (0.2 or newer) and copy `OpenRPF.asi` to the game folder. It makes the game read the `mods` folder.
3. **BattlEye**, the anti-cheat for GTA Online, may keep mods from loading. Rockstar lets you turn it off for Story Mode: see their [BattlEye FAQ](https://support.rockstargames.com/articles/1nenwhZlVrJY6CTFeSS2Fx/grand-theft-auto-battl-eye-faq). ACROL cannot see whether it is off, so tick the line yourself. Turn BattlEye on again before you play online.

Start Story Mode once, to see that the game still runs, then close it.

## 3. Set up OpenRAGE

ACROL uses OpenRAGE to copy one of the game's files into the `mods` folder.

1. Download [OpenRAGE](https://github.com/Two-Play/openrage/releases/latest) for Windows and unzip it somewhere you will keep it.
2. Start `openrage-gui.exe` once and let it find your game and finish its setup. Its own [getting started](https://openrage.dev/getting-started/) page has the details.
3. In ACROL's Setup, choose `openrage.exe` from the folder where you unzipped it.

## 4. Add a station

On the **Stations** page, press **Add station**, or drop a `.radiopack` file on the window.

ACROL comes without stations. To make one, open **Station maker**: two songs and a picture are enough for a first one. The station maker needs [ffmpeg](https://ffmpeg.org/) as well. This installs it:

```powershell
winget install Gyan.FFmpeg
```

## 5. Put it in the game

1. Close the game.
2. Press **Update game**. ACROL shows every file it is going to write. Nothing is written until you confirm. If Windows protects the game folder, as it does when the Rockstar Games Launcher installed the game, Windows then asks for your permission, once for each game. It lets your account change the `mods` folder and nothing else in the game.
3. Start **Story Mode**, get into a car and open the radio wheel. Your station comes after the game's own.

The first time takes longer, because a 3 GB file is copied.

## Day to day

| You want to | Do this |
|---|---|
| Add, change or remove a station | Do it on the **Stations** page, close the game, and press **Update game**. |
| See what is in the game | Look at the **Stations** page. |
| Continue after a game update | Open ACROL. It says when its copy of the game's file is outdated, and replaces it after asking. Other mods that changed that file have to be installed again. |
| Use a new version of ACROL | Unzip it to a new folder and delete the old one. Your stations and settings stay. |

A game update can also stop the ASI loader or OpenRPF from working until their makers update them.

## When something is wrong

Look at **Setup** first, then at the log on the **Settings** page.

| What you see | What to try |
|---|---|
| The station is not on the wheel | Check step 2, BattlEye included. Then look at the end of `%APPDATA%\Los Santos Multiplayer\OpenRPF.log`: no new lines since you started the game means the loader or OpenRPF did not load. |
| The station is there without its icon | Another HUD mod may have replaced it. Open ACROL: it notices, and offers **Update game**. |
| The icon is a plain ring or a shapeless blot | The station has no usable wheel icon. Its maker can change it in the station maker. |
| "OpenRAGE could not do ..." | Finish step 3 for this game. |
| Windows does not let ACROL start | Repeat the **Unblock** step on the zip and unzip it again. If Smart App Control (Windows 11) blocks it, there is no exception for a single program; we do not recommend turning it off only for ACROL. |
| Windows does not let ACROL write | Press **Update game** again and allow it when Windows asks. ACROL itself never needs **Run as administrator**. |
| Files cannot be dropped on ACROL | It runs as administrator, and Windows does not allow it then. Start it normally. |
| The game does not start | Take ACROL out, as below. If that is not enough, rename the `mods` folder: the game then runs on its original files. |

## Take everything out again

1. Close the game. In ACROL, open **Settings** and press **Take out**. This removes the stations from the game and keeps your `.radiopack` files.
2. If you use no other mods, delete the `mods` folder to get 3 GB back. The permission to change it goes with it.
3. **Before going online**, also remove `xinput1_4.dll` and `OpenRPF.asi` from the game folder, along with any other mods, and turn BattlEye back on.

To remove ACROL itself, delete its folder. Your stations are in `Documents\ACROL`, and the app's settings in `%APPDATA%\ACROL`.

## With commands instead

The `commands` folder next to `ACROL.exe` has the command `acrol`, which does everything the app does. The app and the command use the same stations.

To be able to type `acrol` anywhere, add that folder to your PATH. In PowerShell, if you unzipped ACROL in `C:\Users\<you>`:

```powershell
[Environment]::SetEnvironmentVariable("Path", [Environment]::GetEnvironmentVariable("Path", "User") + ";$HOME\ACROL\commands", "User")
```

Open a **new** PowerShell window. The first time, tell it where your `openrage.exe` is:

```powershell
acrol gta5 sync --openrage "C:\path\to\openrage.exe"
```

| You want to | Type this |
|---|---|
| Put your stations in the game | `acrol gta5 sync` |
| See what is in the game, and what is wrong | `acrol gta5 status` |
| Continue after a game update | `acrol gta5 sync --replace-copy` |
| Take ACROL out of the game | `acrol gta5 uninstall` |
| See all options | `acrol gta5 --help` |

Stations go in `Documents\ACROL\stations`. [Make your own station](https://github.com/acrol-project/acrol-core/blob/main/docs/make-a-station.md) explains how to build one with commands.
