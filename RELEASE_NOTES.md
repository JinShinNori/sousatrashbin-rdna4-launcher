# Launcher v2.0.2 (hotfix)

- **Fixed:** the launcher could stay stuck on the "First Run" screen even after the game had been played. Some Larp setups save the game's settings in `%LOCALAPPDATA%\larp\data` instead of the Larp folder, and the launcher only looked in the Larp folder. It now checks both.
- **Added:** launcher version at the top: shows your version and the latest one. If a newer launcher is out, the button turns into "Get vX" and opens the download page.
- **Added:** the First Run screen shows which Larp installation was found, warns you if it isn't SousaTrashBin's AMD build, and says where your settings are kept.

# Launcher v2.0.1 (hotfix)

- **Fixed:** "The remote server returned an error: (403) Forbidden" when checking for updates. GitHub limits update checks to 60 per hour per internet connection (shared Wi-Fi, VPNs, or clicking Check a few times). The launcher now remembers the last result and reads Sousa's public releases page when GitHub blocks the check.

# Launcher v2.0.0

A full overhaul of the launcher since v1.1. Made for SousaTrashBin's [`v1.2.4-amd-full-4`](https://github.com/SousaTrashBin/larp/releases/tag/v1.2.4-amd-full-4).

![Launcher v2.0.0](docs/launcher-v2.0.0.webp)

**Added**
- **Intel XeSS support (first public release with XeSS).** Pick `xess` as the Upscaler and/or the Frame generator (2x, 3x or 4x). The **Intel XESS** section explains it in plain steps, the Home screen shows the installed XeSS version, and the launcher can fetch the XeSS DLLs into `bin/xess` if they are missing (build 4 already ships them).
- **AMD FSR Ray Regeneration** (RX 9000, experimental): a tick box on Home with a smooth "Settings (click to open)" panel for Render scale, Motion stability and Glossy filter width. Every setting says what it does and its default. The full set (sharper denoiser, side-by-side compare) is on Display & FSR.
- **Render scale override** (`upscaler_scale`): render at full resolution (1.0) for sharper reflections and shadows, or 0.77 as a middle ground.
- **FSR frame generation version** picker (4.0.2 or 3.1.6), explaining what each trades.
- **Shader status and Pipeline status** cards on Home and Tools, read from the game's own startup log (e.g. "19,362 from cache, 0 missing"):
  - **green ✔ Ready**: everything is cached;
  - **amber ↻ Re-warm recommended**: the game had to build some while loading last time;
  - **red ⚠ Needs pre-warm** (glowing): the cache is empty, Larp was updated, or your AMD driver was updated.
- **Pre-Warm Shaders + Pipelines** on Home, with a button that changes by itself: "⚠ Pre-Warm Now", "↻ Re-Warm (recommended)" or "✔ Warmed up • Re-warm".
- **Warning before PLAY** when the cache needs a pre-warm: pre-warm now, play anyway, or cancel.
- **Controls card on Home**: Input mode (Auto / Keyboard & mouse / Controller) and the controller buttons the game shows (Auto-detect / Xbox / PlayStation). Saves instantly.
- **Animated IN GAME badge**: a green pulsing dot with a radar ping and soft glow while the game runs; calm violet otherwise.
- **Collapsible side menu** (☰) with a smooth slide, and header quick-jump buttons for Saves and Trainers.
- **Delete launcher backups** (shows the size and asks first) and **Open launcher folder** in Tools.

**Changed**
- Home is two rows of cards: Console profile, Controls, Version, Upscaler; then Ultimate Edition, AMD FSR Ray Regeneration and Pre-Warm.
- Every page uses glass cards; setting sections open and close with a smooth slide and a rotating chevron.
- Display & FSR is split into Basic, Advanced (Exposure at the bottom), AMD FSR, AMD FSR Ray Regeneration, HUD Settings and Intel XESS. Graphics and Experimental are grouped into Shadows, Reflections/Water/Ray Tracing, Textures, Lighting & Atmosphere, Detail & Draw Distance, and Image & Effects.
- Tools is split into three cards: Cache, Files & Logs, Launcher.
- Everything the launcher writes now lives in one folder: `Larp/SousaTrashBIN RDNA4 AMD/` (with `Backups`, `Downloads`, `State` and `Logs` inside). Old scattered `launcher-backups` folders and loose `.bak` files are moved there automatically.
- Buttons use the violet-to-pink sunset gradient.
- "Current version" shows the build number (e.g. `v1.2.4-amd-full-4`).

**Removed**
- NVIDIA Reflex and NVAPI CVV (this launcher is AMD only).
- The Controls header button (Controls now live on Home).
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
