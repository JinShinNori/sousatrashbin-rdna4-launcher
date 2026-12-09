# Launcher v2.0.0

A full overhaul of the launcher. Made for SousaTrashBin's [`v1.2.4-amd-full-4`](https://github.com/SousaTrashBin/larp/releases/tag/v1.2.4-amd-full-4). Includes everything from v1.2.0 (Intel XeSS, AMD FSR Ray Regeneration, render scale, tidy launcher folder).

![Launcher v2.0.0](docs/launcher-v2.0.0.webp)

**Added**
- **Shader status and Pipeline status** cards on Home and Tools, read from the game's own startup log (e.g. "19,362 from cache, 0 missing"):
  - **green ✔ Ready**: everything is cached;
  - **amber ↻ Re-warm recommended**: the game had to build some while loading last time;
  - **red ⚠ Needs pre-warm** (glowing): the cache is empty, Larp was updated, or your AMD driver was updated.
- The **Pre-Warm button changes by itself**: "⚠ Pre-Warm Now" (highlighted), "↻ Re-Warm (recommended)" or "✔ Warmed up • Re-warm".
- **Warning before PLAY** when the cache needs a pre-warm: pre-warm now, play anyway, or cancel.
- **Controls card on Home**: Input mode (Auto / Keyboard & mouse / Controller) and which controller buttons the game shows (Auto-detect / Xbox / PlayStation). Saves instantly.
- **Animated IN GAME badge**: green pulsing dot with a radar ping and a soft glow while the game runs; calm violet otherwise.

**Changed**
- Home is now two rows of cards: Console profile, Controls, Version, Upscaler; then Ultimate Edition, AMD FSR Ray Regeneration and Pre-Warm.
- Every page uses glass cards. Setting sections open and close with a smooth slide and a rotating chevron.
- Tools is split into three cards: Cache, Files & Logs, Launcher.
- The header's Controls button is gone (Controls now live on Home); Saves and Trainers stay.

# Launcher v1.2.0

Made for SousaTrashBin's [`v1.2.4-amd-full-4`](https://github.com/SousaTrashBin/larp/releases/tag/v1.2.4-amd-full-4).

![Launcher v1.2.0](docs/launcher-v1.2.0.webp)

**Added**
- **Intel XeSS support (first public release with XeSS).** Pick `xess` as the Upscaler and/or as the Frame generator (2x, 3x or 4x) on Display & FSR. A new **Intel XESS** section explains how to use it in plain steps, shows the installed XeSS runtime version on the Home screen, and can fetch the XeSS DLLs into the `bin/xess` folder if they are missing (SousaTrashBin's build 4 already ships them).
- **AMD FSR Ray Regeneration** on the Home screen: one tick box plus a smooth "Settings (click to open)" panel with Render scale, Motion stability and Glossy filter width. Each setting says in plain words what it does and what its default is. Changes save instantly (with a backup) and apply on the next launch. The full set (sharper denoiser, side-by-side compare) is on Display & FSR.
- **Render scale override** (`upscaler_scale` in options.ini): render at full resolution (1.0) for sharper reflections and shadows, or 0.77 as a middle ground.
- **FSR frame generation version** picker (4.0.2 or 3.1.6) with what each one trades.
- **Pre-Warm Shaders + Pipelines** card on the Home screen.
- Header quick-jump buttons: Controls, Saves, Trainers.
- Collapsible side menu (☰) with a smooth slide.
- **Delete launcher backups** and **Open launcher folder** in Tools.

**Changed**
- Display & FSR is split into collapsible sections: Basic, Advanced (Exposure at the bottom), AMD FSR, AMD FSR Ray Regeneration, HUD Settings, Intel XESS.
- Graphics and Experimental pages are grouped into Shadows, Reflections/Water/Ray Tracing, Textures, Lighting & Atmosphere, Detail & Draw Distance, Image & Effects.
- Everything the launcher writes now lives in one folder: `Larp/SousaTrashBIN RDNA4 AMD/` (with `Backups`, `Downloads`, `State` and `Logs` inside). Old scattered `launcher-backups` folders and loose `.bak` files are moved there automatically.
- Buttons use the violet-to-pink sunset gradient; the Home screen cards are more compact.
- "Current version" shows the build number (e.g. `v1.2.4-amd-full-4`).

**Removed**
- NVIDIA Reflex and NVAPI CVV (this launcher is AMD only).
- The incorrect streaming budget VRAM advice: values above the game's own budget (~6236 MB) are ignored, so default is recommended.

# Launcher v1.1.1

**Added**
- Cross-launcher save import on the Saves page: pick a save folder or a save ZIP straight from
  another Larp-descended launcher (Bogdy, dilih, etc.) and import it directly — no export manifest
  from this launcher required, since they share the same save container layout.
- Both new import paths search recursively for the actual save containers (`Player~`, `SARC####~`,
  `SettingsProfileSettings~`), so picking an outer folder, or a ZIP that wraps everything in extra
  directories, still works instead of erroring.
- The folder pickers (the main installation "Browse" button, and "Import save folder") now use the
  modern Explorer-style folder dialog — address bar, pasteable path, sidebar shortcuts — instead of
  the old tree-only browser. Falls back to the old dialog if the native one can't be created.

**Changed**
- The Saves page is now two clearly separated, bordered sections side by side — "This launcher's own
  saves" (Export/Import ZIP) and "From another launcher" (Import save folder / Import save ZIP) —
  instead of one long vertical list of buttons.

**Fixed**
- Config file backups (`options.ini`, `dashboard.ini`, `sousa-update-state.xml`,
  `trainer-install-state.xml`) now go into `launcher-backups/config/` instead of piling up loose
  `.bak` files directly in the install root.

Every import path still moves the current save data to `launcher-backups/` before replacing it.

Runtime credit: [SousaTrashBin and Larp contributors](https://github.com/SousaTrashBin/larp). Game and runtime are not bundled. See README for features, credits, requirements and validation limits.

# Launcher v1.0.0

Initial community launcher release. Includes graphics and input settings, Series X/S first-session setup, runtime updates and repair, save export/import, trainer management, redesigned interface and supplied logo icon.

Runtime credit: [SousaTrashBin and Larp contributors](https://github.com/SousaTrashBin/larp). Game and runtime are not bundled. See README for features, credits, requirements and validation limits.
