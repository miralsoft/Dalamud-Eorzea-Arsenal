# 2.0: one pass for screenshots and functional tests

The operator takes the new English help screenshots and tests every function in the same pass, so nothing is
started twice. Against the **dev server**, plugin language **English** (Settings → Display → Language). Tick
each box; note anything odd with the step number, a screenshot helps.

Screenshot names: `NN-page-what.png`, window at a comfortable size (about 1100 × 760) unless a step says
"narrow" (the minimum width, 980). The DE pass is done; EN is what is checked here (cut texts, wrapping, words
that read wrong).

## 0. Before you start

- [ ] Dalamud on the dev build of the plugin (`release/v2.0.0`, ArsenalUI 1.3.0 final or the last preview).
- [ ] Settings → Connection: API base URL is the **dev** server.
- [ ] Plugin language English.
- [ ] Log detail "Normal"; the log is clean before you begin (Log → Clear).

## 1. First start without a connection

To see what a new player sees: Settings → Connection → **Disconnect** (the key is removed; the website keeps
everything).

- [ ] 01-firststart-window: the main window offers only Settings, Log and What's new; the rail says nothing
      is connected.
- [ ] 02-firststart-connect: the connect panel (third-party notice, accept switch, connect button).
- [ ] Accept the notice, connect: a device code appears. 03-firststart-code.
- [ ] Confirm the code on the website: the plugin connects by itself, every page appears.
- [ ] 04-firststart-sharing: the sharing question right after connecting (consent panel, "?" texts).
- [ ] Answer it, Save: the overview opens, "To do" no longer lists Sharing.

## 2. Title bar, toolbar, folded window, launcher

- [ ] 05-overview: the overview (state, To do, Actions).
- [ ] Push now: toolbar shows "Last push just now"; the log has one "Push OK".
- [ ] Main switch off and on again: pushes stop, then start; the state says so.
- [ ] Fold the window (^): the bar keeps the state. 06-folded. Unfold.
- [ ] Magnifier (quick search): type "rel", Enter opens Relics. 07-quicksearch.
- [ ] Launcher icon: left click opens the plugin, drag moves it, right click shows its menu. 08-launcher-menu.
      Lock position, try to drag (stays), unlock.
- [ ] Gear icon in the title bar opens Settings; gift opens What's new; bug opens Report a problem.
- [ ] Overview actions: Sync inventory and Sync checklist each run once ("just now" after them).
- [ ] To do → Teams (if something waits): opens the right team and tab.

## 3. Gear

- [ ] 09-gear-slotlist: Gear vs BiS, slot list, all sets, legend on top.
- [ ] 10-gear-grid: grid view. 11-gear-shopping: shopping list, hover an item (icon and name on top).
- [ ] Scroll fast from top to bottom: smooth, the scrollbar does not jump.
- [ ] Hover a slot (sourcing ways), left click (item link in chat), right click (menu: copy name, map, add as
      goal, set as team goal ▸ team list readable). 12-gear-menu.
- [ ] Filter: "Only incomplete", "Materia": the list follows.
- [ ] 13-advisor: Purchase advisor, recommendation (set picker, order, "Your set", legend, steps).
- [ ] Switch order (largest gain, value, cheapest): the steps follow. "My layout": 14-advisor-layout; open a
      slot's picker (chips wrap), pick another piece, the grid follows.
- [ ] 15-preview: Preview tab.

## 4. Review, goals, relics

- [ ] 16-review: Review with an open decision (if one is there), or the empty state and "set aside".
- [ ] Take a decision (or "ask again" on a set-aside one): the list follows after the next push.
- [ ] 17-goals-open, 18-goals-missing (needed-for list with icons), 19-goals-done.
- [ ] Add a goal from an item's right click (Gear), see it under Open goals; remove it again.
- [ ] Share a goal with a team and unshare it.
- [ ] 20-relics-combat, 21-relics-crafting (long tracks fold, "20 of 20" opens on a click).
- [ ] Tick a relic stage, untick it again: the website shows the same.
- [ ] Narrow: a paladin's "Next stage" wraps under the first piece, no sideways scrollbar. 22-relics-narrow.

## 5. Teams (one team with dates, polls, goals, a plan)

- [ ] 23-teams-dates: Dates with past ones shown ("Past", "Your answer").
- [ ] Answer a date Yes / Maybe / No: a toast "Saved." at the bottom; the website shows the answer.
- [ ] Open "Line-up" under a date. 24-teams-calendar: Calendar (past days dimmed), pick a past and a coming day.
- [ ] 25-teams-times: Times. Answer a poll, click the chosen answer again to take it back.
- [ ] "Not tonight" (all teams / this team) and remove it again.
- [ ] 26-teams-lineup: Line-up; create an invite link (copy confirmed in chat), close it.
- [ ] 27-teams-mit-vertical, 28-teams-mit-horizontal (Settings → Teams → top to bottom off): phases, job,
      mechanics; hover an action (values in the text, no empty area). Change plan, job, filters, switch team and
      back: the choice is kept.
- [ ] 29-teams-content: Content (boss table, resources, open an image).
- [ ] 30-teams-goals: Team goals; "Have it already" / "Not interested" react; Change quantity (toast).
- [ ] 31-teams-farm-boss, 32-teams-farm-member; right click a farm step (map menu readable).
- [ ] 33-teams-fflogs.
- [ ] 34-teams-absence: add an absence (dates, hours, note), edit it, delete it (toasts).
- [ ] Narrow: Teams tabs wrap, no sideways scrollbar; absence table shows icon buttons. 35-teams-narrow.

## 6. Sharing, settings, what's new, report, log

- [ ] 36-sharing: switches with "?", change one and back.
- [ ] 37-settings-sync, 38-settings-display, 39-settings-teams, 40-settings-characters,
      41-settings-connection.
- [ ] Search "auto": results under their tab and section names. Search "xyz": "No setting found" centred.
- [ ] Change a setting, close the game (or reload the plugin): the setting is kept.
- [ ] Connection → Test connection: "Connection OK".
- [ ] 42-whatsnew: What's new, open an older version.
- [ ] 43-report: Report a problem (topics, subject, text). Do not send, or send one test to dev.
- [ ] 44-log: Log with filters; Copy all; Clear asks "Sure?".

## 7. Small windows and the game's tooltip

- [ ] 45-bis-companion: hover a gear piece in the character window: BiS window above or below the game's
      tooltip, at the screen's edges too.
- [ ] Settings → Display → BiS placement "In the tooltip": 46-bis-in-tooltip. Back to "Both".
- [ ] 47-quantity: "Set as team goal" asks for the quantity (window fits its content).
- [ ] Image window (Content → a picture). 48-image.
- [ ] Server info bar entry (Settings → Display), on and off.

## 8. Errors on purpose

- [ ] Developer window → "Test error page": 49-errorpage. Try again (page back); Report a problem (details
      filled in, paths only as file names).
- [ ] Settings → Connection: a wrong base URL, Test connection: a clear message, nothing crashes. Put the dev
      URL back.
- [ ] A team you have left or with no plan: the empty states read well.

## 9. Afterwards

- [ ] Log: no errors from the pass (warnings for the errors provoked in 8 are fine).
- [ ] Send the screenshots and the notes; the lead then sorts them into the help and fixes what turned up.
