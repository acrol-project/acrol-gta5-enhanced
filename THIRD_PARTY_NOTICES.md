# Third-party notices

Every dependency is checked for compatibility with the MIT licence before it is added, and listed here.

## Shipped with this backend

| Package | Version | Licence | Used for |
|---|---|---|---|
| NVorbis | 0.10.5 | MIT, Copyright (c) 2020 Andrew Ward | Decoding the Ogg Vorbis audio of station packs |
| Newtonsoft.Json | 13.0.3 | MIT, Copyright (c) 2007 James Newton-King | Reading station packs (through acrol-core) |

The download of ACROL has more parts, such as the .NET runtime. They are listed in [acrol-app](https://github.com/acrol-project/acrol-app/blob/main/THIRD_PARTY_NOTICES.md).

## Build and test only (not shipped)

| Package | Licence |
|---|---|
| xunit | Apache-2.0 |
| xunit.runner.visualstudio | Apache-2.0 |
| Microsoft.NET.Test.Sdk | MIT |

## Required on the user's machine, never bundled

| Tool | Used for |
|---|---|
| .NET 10 runtime (MIT, parts under the .NET Library License) | Running your own build. The download includes it |
| An ASI loader | Loading OpenRPF into the game |
| OpenRPF | Making the game load archives from the `mods` folder |
| OpenRAGE (GPL-3.0-only) | Copying `update.rpf` and making the first change in the copy. Run as a separate program; none of its code is used here |
