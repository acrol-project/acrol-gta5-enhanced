# Native radio findings (GTA V Enhanced)

What we have observed ourselves, in our own words. Each entry states the game build it was observed on. Anything not listed here is still a hypothesis.

## Test setup

| Item | Value |
|---|---|
| Game build | 1.0.1158.16 |
| Loader | OpenRPF 0.3 |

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

- OpenRPF 0.3 ships `OpenRPF.asi` only, with no ASI loader. With that file alone in the game folder the game boots normally, but nothing shows that the plugin was loaded. An ASI loader is needed before this test means anything.
