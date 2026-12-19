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

| Today | 2.0 | Why |
|---|---|---|
| `DevWindow` | small `ArsenalWindow` | developer build only, never part of a player's window |
| `BisTooltip` / `GameTooltipBis` | `ArsenalOverlay` with `AddonAnchor` beside `ItemDetail` | sits beside a game window |
| `GoalQuantityWindow` | dialog in the main window | a single question |
| `ReportWindow` | drawer of the main window, opened from the bug button in its title bar | a form started from any page, labelled with that page |
| `ImageWindow` | image view inside the Teams page | belongs to the logs tab |
| `GoalContextMenu` | unchanged | game logic, not interface |

These are recorded here as the reasons blueprint section 8 asks for. (The first draft had a "History" page
for `ReportWindow` and `LogWindow`; `ReportWindow` is the problem report form, not a history, so the page
is the log alone and the form goes into a drawer.)

## How the pages host the 1.x windows meanwhile (step 2)

`MainWindow` holds each 1.x window of a page without registering it with the window system, and draws it
as the page's content. In `PreOpenCheck`, every frame and also while closed, it opens the hosted window of
the page shown (`IsOpen = true`, then its own `OnOpen`) and closes every other (`OnClose`), so the reads
that hang on opening a view still happen. A hosted window that sets its own `IsOpen` while its page is not
shown is taken as a request for its page: every existing `Open()` keeps working unchanged. One that clears
it while shown has finished (a reconciliation done, the consent question answered) and the window returns
to the overview. The rail is rebuilt when what is offered or the language changes, and the page is stored
by name, because positions on the rail move. Step 3 replaces each hosted window by the page's own drawing.

## Step 3 progress

A page is an `IMainPage` (`Draw(ArFrame)`, `OnShow`, `OnHide`); a 1.x window still shown is wrapped in
`HostedWindowPage`, which maps its `IsOpen` onto the request and finish signals.

| Page | State | Notes |
|---|---|---|
| What's new | done (`WhatsNewPage`) | library note cards; newest open, older folded; our four kinds as its sections |
| Log | done (`LogPage`) | library log view; copied from our thread-safe buffer on the draw thread when its `Version` moves |
| Relics | done (`RelicPage`) | `StageTrack` with the stage text as its hover, `JobBadge`, callouts; the next stage as a link |
| Settings | done (`SettingsPage`) | one `SettingRow` per setting, the hint behind a `HelpMarker` beside the control (as 1.3.0 had it), `DependsOn` for dependent rows, search over all tabs, `AccountConnect` and `SecretField` for connecting, `ArmButton` for "restore defaults" |
| Overview | done (`OverviewPage`) | status card, notices as callouts, a "to do" card only when something waits, actions; the 1.x menu's navigation is the rail's |
| Goals | done (`GoalsPage`) | a card per goal with its game icon, costs as `Ingredient`, remove with `ArmButton`, share in a popover, "remove done" behind `ConfirmDialog`; the team widgets are still 1.x drawing until Teams |
| Gear (BiS, Advisor, Preview), Review | open | |
| Teams (with Calendar) | open | |

ArsenalUI gaps found so far (for a prompt to the ArsenalUI repository, not worked around here):
- `LogView` draws each entry on one line and cuts long ones at the view's edge; our log lines are often
  longer. Wrapping, or the full line on hover, would fix it. Until then "Copy" carries the full text.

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
