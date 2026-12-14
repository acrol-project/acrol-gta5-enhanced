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
| Does OpenRPF load a pack from `mods` on this build? | Partly. It redirects a stock archive to its edited copy in `mods`. A new DLC pack in `mods` is not tested yet. | 1.0.1158.16 |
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
- Redirection works on build 1.0.1158.16. One station name was changed with OpenRAGE 0.8.0, which copied `update\update2.rpf` to `mods\update\update2.rpf` and edited `global.gxt2` in the copy. The radio wheel showed the new name in Story Mode. The OpenRPF log reports "redirect 'mods/update/update2.rpf'" and "successfully loaded modified root RPF". The originals in `update` kept their size and modified time.
- The station display names shown on the wheel on this build come from `global.gxt2` in `update2.rpf`, not from `update.rpf`.
- The edited copy is larger than the original (664,019,456 bytes against 656,195,584) after a one-string change. We have not checked whether the copy is still encrypted, so "does an unencrypted archive load" stays open.
- Still unproven: that a new DLC pack placed under `mods` is loaded, and how it must be registered.
