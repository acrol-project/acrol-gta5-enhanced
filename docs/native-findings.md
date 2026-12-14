# Native radio findings (GTA V Enhanced)

What we have observed ourselves, in our own words. Each entry states the game build it was observed on. Anything not listed here is still a hypothesis.

## Test setup

| Item | Value |
|---|---|
| Game build | 1.0.1158.16 |
| `mods` plugin | OpenRPF 0.3 (`OpenRPF.asi`) |
| ASI loader | `xinput1_4.dll` from the Script Hook V package, placed next to the game executable. `ScriptHookV.dll` itself is not installed. |
| Anti-cheat | BattlEye disabled in the Rockstar Games Launcher |

## Questions the hand-built station must answer

| Question | Answer | Observed on |
|---|---|---|
| Does OpenRPF load a pack from `mods` on this build? | Open | |
| Does an add-on station appear on the wheel and play music? | Open | |
| Which audio codec and sample rate does the game accept in our pack? | Open | |
| Does an unencrypted archive load? | Open | |
| Do DJ talk-over, ads and idents work for an add-on station? | Open | |
| How many wheel slots are there, and how do icons attach? | Open | |
| Do engine state, muffling and NPC playback behave as for stock stations? | Open | |
| Is there a lighter registration path than a full copy of `update.rpf`? | Open | |

## Log

- OpenRPF 0.3 ships `OpenRPF.asi` only, with no ASI loader, although its download page still describes a bundled one. With that file alone in the game folder the game boots normally and the plugin is never loaded.
- With `xinput1_4.dll` added as ASI loader, the game process lists `OpenRPF.asi` among its modules on build 1.0.1158.16, and Story Mode loads a save normally.
- OpenRPF writes its log to `%APPDATA%\Los Santos Multiplayer\OpenRPF.log`. On build 1.0.1158.16 it reports init stages 0 to 7 and "init success", with no pattern errors.
- Still unproven: that the game actually reads an archive placed in `mods`. The `mods` folder was empty during these runs.
