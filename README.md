# SousaTrashBIN RDNA4 AMD Launcher

![Launcher v2.0.0 home screen](docs/launcher-v2.0.0.webp)

An **unofficial Windows community launcher** for [SousaTrashBin’s Larp AMD RDNA 4 builds](https://git.gtahub.st/sousanamain/larp).

**Runtime credit goes to SousaTrashBin and the Larp upstream contributors.** 

## Why This Launcher?

This launcher brings common quality-of-life tools into one interface: checking for new SousaTrashBin AMD/RDNA 4 builds, downloading updates, warming shaders and recorded pipelines, managing trainers, and backing up or transferring saves between installations.

It makes managing your existing Larp setup easier without replacing or modifying the underlying translator.

**Save transfers do not convert save formats.** Importing and exporting between builds works only when those builds use compatible saves. Import accepts save ZIPs exported by this launcher, or a save folder/ZIP straight from another Larp-descended launcher (e.g. Bogdy, dilih), since they share the same save container layout.


<img width="1919" height="1050" alt="image" src="https://github.com/user-attachments/assets/99bc8cf9-5451-4bf5-9647-d94f485ae9fb" />

## How to Run

1. Download and extract a compatible **FULL Windows runtime package** from [SousaTrashBin’s releases](https://git.gtahub.st/sousanamain/larp/releases).
2. Download the **launcher ZIP** from this repository’s Releases section.
3. Extract it and run **SousaTrashBIN RDNA4 AMD.exe**. No building required.
4. Under **Launcher Location**, browse to your Larp installation folder or its `bin` folder, then click **Load**.
5. For a new installation, select **Series X** or **Series S** and choose your game executable when prompted.
6. Review your settings, click **Save changes**, then **PLAY**.

**Already have Larp installed?** Start from step 2.

The launcher does not include the game or Larp runtime. Close the game before changing settings, warming shaders or installing updates and trainers.

## Features

- Automatically checks SousaTrashBin’s releases (now hosted at git.gtahub.st) at startup and every 30 minutes while the launcher is open for newer AMD/RDNA 4 runtime builds. Notifications and optional verified download/install are included; automatic checks can be disabled.
- **New in v2.0.0:** a full redesign. Home screen with Console profile, Controls (input mode + Xbox/PlayStation buttons), version and upscaler cards; **Shader and Pipeline status** cards (green Ready / amber Re-warm recommended / red Needs pre-warm) with a Pre-Warm button that changes by itself and a warning before PLAY when the cache is out of date; card-style pages with smooth collapsible sections; a redesigned Tools page; an animated IN GAME badge.
- **Intel XeSS** upscaling and XeSS frame generation (2x-4x), with an Intel XESS settings section and DLL installer. Built for SousaTrashBin's `v1.2.4-amd-full-4`.
- Home screen quick box for **AMD FSR Ray Regeneration** with its key settings (render scale, motion stability, glossy filter width) — every option explained in plain words with its default.
- One-click **Pre-Warm Shaders + Pipelines** on the Home screen.
- Collapsible side menu and quick-jump buttons for Controls, Saves and Trainers in the header.
- Settings grouped into collapsible sections (Basic, Advanced, AMD FSR, Ray Regeneration, HUD, Intel XESS; Graphics by Shadows, Textures, Lighting and more).
- Everything the launcher creates (backups, downloads, state, logs) lives in one folder, `Larp/SousaTrashBIN RDNA4 AMD/` (`Backups`, `Downloads`, `State`, `Logs`), with a **Delete launcher backups** button in Tools.
- Dashboard with console profile, installed runtime version and upscaler summary.
- Skip intro, game executable selection and Ultimate Edition runtime option.
- Series X / Series S profile selection and first-session setup.
- Shader scanning and recorded pipeline warm-up with reported progress.
- Graphics, resolution, upscaling, frame generation and input settings exposed by compatible runtimes.
- Checksum-verified runtime downloads (file size plus the `bin/larp.exe` SHA-256 from the release notes), optional installation and backups.
- Missing Agility SDK / SDL3 dependency detection and repair from a matching official FULL package.
- Save-folder locator, save ZIP export/import, checksum validation and previous-storage backups.
- Import a save folder or ZIP straight from another Larp-descended launcher (Bogdy, dilih, etc.), no manifest required.
- Menyoo DX12 and Kerosene installation, update checks and reversible trainer uninstall.

Runtime support determines which options work. The Ultimate Edition option does not include any game content or grant ownership of paid content. Runtime update checks update Larp, not the launcher itself.

## Installation

1. Obtain a compatible FULL runtime package from [SousaTrashBin’s releases](https://git.gtahub.st/sousanamain/larp/releases).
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

- **[SousaTrashBin](https://git.gtahub.st/sousanamain/larp)** — AMD/RDNA 4 runtime build and upstream release source.
- **[Larp upstream contributors](https://github.com/larpcity/larp)** — underlying compatibility layer.
- **[joeplenty / Menyoo DX12](https://github.com/joeplenty/menyoo-dx12)** — optional trainer.
- **[ACDevkit / Kerosene](https://github.com/ACDevkit/Kerosene)** — optional trainer.

Credits do not imply endorsement or an affiliation with the credited projects.

## Copyright and disclaimer

Independent, unofficial community software. Not affiliated with or endorsed by Rockstar Games, Take-Two Interactive, AMD, Microsoft or the upstream maintainers. All third-party names, marks and artwork remain the property of their respective owners. No rights to third-party trademarks are granted.

No game executables, game data, console firmware, SDK binaries or trainer binaries are distributed in this repository. Third-party downloads are governed by their own licenses. Use this software only with content you are entitled to use.

Launcher source is distributed under **GPL-3.0-or-later**; see [LICENSE](LICENSE). Artwork is excluded from that source-code license; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Software is provided without warranty to the extent stated in the license.

## Validation

Compilation, launcher self-tests, isolated save/update/trainer tests and mock Series X/S first-session flows passed during development. UI pages were checked at 1440×900 and 1100×740. This does not establish compatibility with every runtime, GPU, display scaling mode or live game session.
