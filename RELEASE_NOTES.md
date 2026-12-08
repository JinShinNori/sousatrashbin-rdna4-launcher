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
