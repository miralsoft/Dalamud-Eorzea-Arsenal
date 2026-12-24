# ADR 0007: The interface on ArsenalUI, in one main window

- **Status:** Accepted
- **Date:** 2026-12-19

## Context

Up to 1.3.0 the plugin drew its interface by hand with ImGui: seventeen windows and about 17,000 lines. Every window
had its own idea of colours, spacing and states, and players had to find and place each one. The foundation asks a
plugin with an interface to build it on the house's library ArsenalUI, in one main window with a navigation menu
(`blueprints/dalamud-plugin.md`, sections 8 and 9).

## Decision

2.0 draws the whole interface with ArsenalUI. One `ArsenalWindow` with a navigation rail holds every page
(`IMainPage`); only the goal quantity, the problem report, the image view and the developer window stay small windows
of their own. The theme is Arsenal, without a choice for the player.

- The library is referenced by the plugin project only. `EorzeaArsenal.Core` stays free of Dalamud, ImGui and ArsenalUI.
- The version is pinned exactly. The look changes when that line changes, not when a restore runs.
- Something the library gets wrong is fixed in the library. The plugin carries no workaround for it.
- ArsenalUI is LGPL-3.0-or-later and embeds fonts under the SIL OFL. Its two DLLs stay separate files, and the licence
  texts ship under `licences/ArsenalUI/`, taken from the restored package so they match the pinned version.

## Consequences

- Pages describe what they show; spacing, states, wrapping, tables and dialogs come from one place and look alike.
- A fault in the library reaches every page at once, and a fix needs a release of the library first.
- A page that fails to draw shows the library's error page; the rest of the window stays usable.
- The packaging script has to add the licence texts to the archive, because the packager would drop or misplace them.
