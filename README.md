# SousaTrashBIN RDNA4 AMD Launcher

An **unofficial Windows community launcher** for [SousaTrashBin’s Larp builds](https://github.com/SousaTrashBin/larp).

**Runtime credit goes to SousaTrashBin and the Larp upstream contributors.** This repository contains the separate launcher interface maintained by [JinShinNori](https://github.com/JinShinNori). It does not claim authorship of the runtime or modify its translator.

## Features

- Dashboard with console profile, installed runtime version and upscaler summary.
- Series X / Series S profile selection and first-session setup.
- Graphics, resolution, upscaling, frame generation and input settings exposed by compatible runtimes.
- Skip intro, game executable selection and Ultimate Edition runtime option.
- Shader scanning and recorded pipeline warm-up with reported progress.
- Runtime update checks, checksum-verified downloads, optional installation and backups.
- Missing Agility SDK / SDL3 dependency detection and repair from a matching official FULL package.
- Save-folder locator, save ZIP export/import, checksum validation and previous-storage backups.
- Menyoo DX12 and Kerosene installation, update checks and reversible trainer uninstall.
- Configuration backups, full-window artwork, readable panels and short UI transitions.

Runtime support determines which options work. The Ultimate Edition option does not include any game content or grant ownership of paid content. Runtime update checks update Larp, not the launcher itself.

## Installation

1. Obtain a compatible FULL runtime package from [SousaTrashBin’s releases](https://github.com/SousaTrashBin/larp/releases).
2. Download and extract this launcher’s release ZIP.
3. Run `SousaTrashBIN RDNA4 AMD.exe`.
4. Browse to your existing Larp installation or its `bin` folder, then click **Load**.
5. Review **First Time Setup**, select your game executable and console profile, then use **Save changes** and **PLAY**.

The game, runtime, SDK DLLs and trainer binaries are not bundled. Close the game before changing settings, importing saves, repairing dependencies or installing trainers. Back up important saves; compatibility between runtime builds is not guaranteed.

## Build

Windows with .NET Framework WPF and the Framework C# compiler is required. From the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1
```

Output: `src/build/SousaTrashBIN RDNA4 AMD.exe`.

## Credits

- **[SousaTrashBin](https://github.com/SousaTrashBin/larp)** — AMD/RDNA 4 runtime build and upstream release source.
- **[Larp upstream contributors](https://github.com/larpcity/larp)** — underlying compatibility layer.
- **[joeplenty / Menyoo DX12](https://github.com/joeplenty/menyoo-dx12)** — optional trainer.
- **[ACDevkit / Kerosene](https://github.com/ACDevkit/Kerosene)** — optional trainer.
- **JinShinNori** — launcher project maintenance and supplied visual design.
- Background and logo supplied by the maintainer with permission to publish.

Credits do not imply endorsement or an affiliation with the credited projects.

## Copyright and disclaimer

Independent, unofficial community software. Not affiliated with or endorsed by Rockstar Games, Take-Two Interactive, AMD, Microsoft or the upstream maintainers. All third-party names, marks and artwork remain the property of their respective owners. No rights to third-party trademarks are granted.

No game executables, game data, console firmware, SDK binaries or trainer binaries are distributed in this repository. Third-party downloads are governed by their own licenses. Use this software only with content you are entitled to use.

Launcher source is distributed under **GPL-3.0-or-later**; see [LICENSE](LICENSE). Artwork is excluded from that source-code license; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Software is provided without warranty to the extent stated in the license.

## Validation

Compilation, launcher self-tests, isolated save/update/trainer tests and mock Series X/S first-session flows passed during development. UI pages were checked at 1440×900 and 1100×740. This does not establish compatibility with every runtime, GPU, display scaling mode or live game session.
