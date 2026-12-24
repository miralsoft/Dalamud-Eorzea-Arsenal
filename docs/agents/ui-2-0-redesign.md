# 2.0: the whole interface on ArsenalUI

Concept agreed with the operator on 2026-12-19. 2.0 is a redesign only: the plugin does what 1.3.0 does,
and every change in this version can be checked by looking. New features wait for 2.1.

## Why

- The foundation binds it since 6.0.0 (`blueprints/dalamud-plugin.md`, sections 8 and 9): a plugin with
  an interface builds it on ArsenalUI, in one main window with a navigation menu, and settings,
  notices and the release notes are pages of that window. The 6.2.0 audit lists this as findings 34
  and 35 (`foundation-compliance.md`).
- 1.3.0 has seventeen windows and about 17,000 lines of hand-drawn interface. Players move windows
  around and find them again; one window keeps one size, position, page and fold state.
- ArsenalUI 1.1.0 already carries much of what this plugin needs, partly built from a survey of it
  (ArsenalUI `docs/decisions.md`, 2026-12-13): `AccountConnect`, `SourcingSteps`, `AvailabilityGrid`,
  `MitigationTimeline`, `StageTrack`, `GearSlots`, `MateriaSlots`, `RoleSlots`, `Calendar`,
  `ConsentPanel`, `Currency`, `ItemLabel`, `ItemTooltip`, `WhatsNew`.

## Decisions (operator, 2026-12-19)

1. The page split below as proposed.
2. Theme **Arsenal** only, no player choice, **no own accent colour**.
3. The first start happens inside the main window, not in windows of its own (revised the same day;
   the first answer had been no introduction and a separate consent dialog). See "The first start".
4. 2.0 is the redesign and nothing else.

## Platform

- ArsenalUI `[1.1.0]` exact, plus `ArsenalUI.GameUi` `[1.1.0]` for the launcher's minimap anchor and the
  tooltip overlay beside the game's item tooltip. Both references in the plugin project only; the core
  stays free of Dalamud and of ArsenalUI.
- Dalamud.NET.Sdk 15 on both sides: no platform change.
- Ship ArsenalUI's `LICENSE` and `COPYING`, keep its two DLLs separate, name it in the README (LGPL-3.0).
- One `ArsenalUi` host, created in the plugin's constructor, disposed last; `ui.ClientState` set;
  `ui.SetLanguage` follows the plugin's language setting; `ui.Textures` set for game icons.

## The main window

One `ArsenalWindow` with a navigation rail:

| Page | Replaces | Content |
|---|---|---|
| Overview | `StatusWindow` (the menu) | connection, last push, open questions, quick actions |
| Gear | `BisWindow`, `AdvisorWindow`, `PreviewWindow` | tabs "BiS", "Advisor" and "Preview" |
| Review | `ReviewWindow` | its own page; the rail shows the count of open decisions |
| Goals | `GoalsWindow` | the four sections as today |
| Relics | `RelicWindow` | stages as `StageTrack` |
| Teams | `TeamsWindow`, `CalendarWindow` | today's tabs as tabs of the page, the calendar as one more tab |
| Log | `LogWindow` | the plugin's log |
| Sharing | `ConsentWindow` | what the plugin may send, each with its switch (`ConsentPanel`); the first start's second step |
| Settings | `ConfigWindow` | the five tabs as sections, with the settings search |
| What's new | `WhatsNewWindow` | `ar.WhatsNew` from `ReleaseNotes`; a dot on the entry while unread |

On every page, the toolbar under the title bar: connection state, "Push now", the main switch. Folded,
`DrawCompactStatus` shows the state in one line. A command palette (Ctrl+K) carries the actions. The
text commands and `UiBuilder.OpenMainUi` / `OpenConfigUi` open the window on the matching page, through
the same actions (blueprint section 8). A launcher icon at the minimap is new; the server info bar entry
moves onto `ui.AddServerInfoEntry`.

## The first start

Inside the main window, never in windows of its own (operator, 2026-12-19):

1. **Not connected:** the main window opens by itself once a character is logged in, and its rail shows
   only what can be used without a key: the connection (`AccountConnect`, the device flow), the language,
   What's new. Pages that need a key are not shown yet, rather than shown and empty.
2. **Just connected:** the window moves on to the Sharing page, which asks once what the plugin may send
   (today's consent question). Confirming it unlocks the full rail.
3. **Afterwards:** Sharing stays an entry of the rail, so every switch of it can be turned on and off
   again later, as the settings allow today.

The automatic opening follows the same comparison that decides it today (not connected, or the consent
question not yet answered), and is held back before a login, as ArsenalUI does for windows that open by
themselves (`ui.ClientState`).

## What stays a window of its own, and why

| 1.x | 2.0 | Why |
|---|---|---|
| `DevWindow` | small `ArsenalWindow` | developer build only, never part of a player's window |
| `BisTooltip` / `GameTooltipBis` | its own overlay drawn in the theme (`ui.BeginFrame()`), positioning unchanged | sits beside the game's item tooltip |
| `GoalQuantityWindow` | small `ArsenalWindow` | opened from the game's context menu, where the main window is usually closed |
| `ReportWindow` | `ArsenalWindow`, opened from the bug button in the main window's title bar | a form started from any page, labelled with that page, kept beside it |
| `ImageWindow` | `ArsenalWindow` | an image looked at beside the team page, at a size the player chooses |
| `GoalContextMenu` | unchanged | game logic, not interface |

These are recorded here as the reasons blueprint section 8 asks for. The concept first had the quantity
question as a dialog, the report form as a drawer and the image inside the Teams page; each became a small
themed window for the reason in its row. (The first draft also had a "History" page for the report form and
the log; the form is not a history, so the page is the log alone.)

## How the pages hosted the 1.x windows meanwhile (step 2)

`MainWindow` held each 1.x window of a page without registering it, drew it as the page's content, and
opened and closed it with its page in `PreOpenCheck`, so the reads that hang on opening a view still happened.
A hosted window that set its own `IsOpen` while hidden asked for its page; one that cleared it while shown had
finished. The rail is rebuilt when what is offered or the language changes, and the page is stored by name,
because positions on the rail move. Since step 3 every page draws itself and the wrapper is gone; the same two
signals live on `IMainPage` (`Requested`, `Finished`), and each page offers its own `Open()`/`Request()`.

## Step 3 and 4: done

A page is an `IMainPage` (`Draw(ArFrame)`, `OnShow`, `OnHide`, `Requested`, `Finished`).

| Page | Class | Notes |
|---|---|---|
| Overview | `OverviewPage` | status card, notices as callouts, a "to do" card only when something waits, actions |
| Gear | `BisPage`, `AdvisorPage`, `PreviewPage` | `GameTile`, state marks with their own icons (`GearMarks`), `SourcingSteps` for where an item comes from; the slot grids stay stock tables (gap 3) |
| Reconciliation | `ReviewPage` | one decision at a time with `Pagination` and "3 of 8"; the two sets compared in a stock table with `GameTile` and a `Badge` per differing slot |
| Goals | `GoalsPage` | a card per goal, costs as `Ingredient`, remove with `ArmButton`, share in a popover, "remove done" behind `ConfirmDialog` |
| Relics | `RelicPage` | `StageTrack`, `JobBadge`, callouts |
| Teams | `TeamsPage` (partials), `TeamsCalendarTab`, `TeamsTimesTab`, `TeamGoalParts` | ten tabs with `ar.Tabs`, `MitigationTimeline`, `Calendar`, the line-up in `ar.Table`; the calendar opened from outside through its own request |
| Log | `LogPage` | the library's log view, copied from our buffer on the draw thread |
| Sharing | `SharingPage` | the library's consent panel |
| Settings | `SettingsPage` | `SettingRow`s with the hint behind a `HelpMarker`, search over all tabs, `AccountConnect`, `SecretField`, `ArmButton` |
| What's new | `WhatsNewPage` | the library's note cards |

Step 4: a toolbar on every page (state, "Push now", the main switch), the state in the folded bar, a command
palette (Ctrl+K), a launcher icon (`LauncherLayout` in the config, a switch on the display tab) and the server
info bar entry on the library's `ServerInfoEntry`. The launcher has no minimap anchor yet: that needs the
optional `ArsenalUI.GameUi` package, left for a later version.

Changed on purpose by the move: the "mit display" setting is gone (the timeline always shows icons with the
name on hover); "Not tonight" asks in a `ConfirmDialog`; the 1.15 and 1.2 text scales of single windows are
gone (the advisor's and the events' own scale settings stay); zebra rows in the event list are gone.

## ArsenalUI gaps

Collected while converting, for a prompt to the ArsenalUI repository (`docs/agents/prompts/arsenalui-gaps-2-0.md`);
each was solved here with stock ImGui inside the frame or a workaround named in the code, never a look-alike:

1. `LogView` cuts long lines at its edge (no wrap, no full line on hover).
2. `Section` shows its title as given, `##` suffix included; the identity has to go on the ID stack.
3. No per-slot state, hover or context menu in `GearSlots`, and no two-set comparison.
4. `BeginRichTooltip` does not lift an open card's width limit; `SourcingSteps` has no "done" state without a
   count, only one count per step, no "no longer obtainable", and takes an auto-sizing tooltip's width.
5. `ListItem` with a game icon leaves the icon as the last item (hover and right-click hit it), its title is its
   id, and its text does not wrap; no standalone state icon for a wrapping line.
6. Menus have no submenus; `Combo`'s label eats `SetNextItemWidth`.
7. `Carousel` has a fixed height without scrolling, wraps from last to first, and its index cannot be set.
8. `Button` has no icon or description; `Badge` has no "partly" state; `ConfirmDialog` cannot grey its confirm
   button while a call runs; `ArmButton` has no `enabled`; `Callout` requires a title.
9. `Tabs` neither wraps nor scrolls (ten German tabs on a narrow window).
10. `MitigationTimeline` cannot show times before the pull, has no colour per mechanic, and its hover does not wrap.
11. `Calendar`'s month cannot be reset or limited from outside; no public colour sequence for marks.
12. `AvailabilityGrid` has no read-only mode.
## How

By ArsenalUI's `guide/migrating.md`, one step per commit, the plugin building, loading and reloading
after each:

0. **Frame cost before the first change** (operator, Dalamud's plugin statistics, the same views open
   before and after), recorded here. Foundation finding 16; the first ArsenalUI migration skipped it.
1. `release/v2.0.0` from `main`; package references, host, licence files, README. Nothing looks
   different yet.
2. The main window with its rail; the existing draw code of each window moves in as a page unchanged,
   and the old windows go one at a time.
3. Page by page onto components, smallest first: What's new, History, Relics; then Settings, Overview,
   Goals; then Gear and Review; Teams last.
4. Launcher, server info bar entry, tooltip overlay, command palette.
5. Configuration: a new `WindowState`, the per-window settings dropped, version bumped and migrated.
   A test that finds language keys nobody uses (foundation finding 33), because a move like this leaves
   them behind. Release notes for 2.0, docs, the frame cost after.
6. New help screenshots for the website: the set taken in November shows the 1.x windows.

What ArsenalUI lacks is not rebuilt in the plugin: it becomes a prompt for the ArsenalUI repository,
and any stopgap here is recorded with a pointer to that open item (blueprint section 9).

## Frame cost

Before the first change, 2026-12-19, plugin 1.3.0 (dev build), Dalamud's plugin statistics, draw times
of Eorzea Arsenal in milliseconds:

| View | Last | Average |
|---|---|---|
| No window open | 0.0102 | 0.0136 |
| Menu (status window) open | 0.1415 | 0.1502 |
| Teams window open | 0.3146 | 0.2773 |
| Gear vs BiS open | 0.4355 | 0.5021 |

"Longest" read 122.3422 ms in all four, one spike from before the measurement (most likely loading); it
is not a per-view figure. After 2.0 the same four views are read again: no window, Overview, Teams, Gear.

After, 2026-12-24, plugin 2.0.0 (local build with the developer tools, ArsenalUI 1.3.0-preview.18):

| View | Last | Average |
|---|---|---|
| No window open (launcher icon drawn) | 0.1032 | 0.0873 |
| Overview | 0.2740 | 0.2652 |
| After clicking through every page, Reconciliation open | 0.6015 | 0.4307 |

"Longest" read 174.6 ms after clicking through every page. The log shows such a frame once at the first opening of the
window after a load (210 to 297 ms) and once more later (150 to 175 ms), and none after that; 1.3.0 had 122 ms. Likely
the first use of the drawing code, not proven. Teams and Gear vs BiS were not read one by one.
