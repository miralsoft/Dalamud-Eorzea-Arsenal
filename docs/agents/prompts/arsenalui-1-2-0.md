# Prompt for the ArsenalUI repository: ArsenalUI 1.2.0

For a session working in `ArsenalUI`. Read the repository's own `CLAUDE.md` and the foundation first;
their rules apply (branching, conventional commits, docs, tests, release flow, no AI attribution).

## Background

Eorzea Arsenal (a Dalamud plugin) moved its whole interface onto ArsenalUI 1.1.0 for its version 2.0:
one main window with a navigation rail, toolbar, command palette, launcher icon, small dialogs. The owner
then went through every page in game. Most findings share a few root causes that sit in ArsenalUI, not in
the plugin. The owner's rule: **no workarounds in the plugin; what ArsenalUI gets wrong is fixed in
ArsenalUI.** Plugin 2.0 ships only after it runs on the ArsenalUI release that fixes the points below.

Everything here is generic: another plugin meets the same problems. Nothing asks for a plugin-specific
component. Where an item names a plugin page, it is only the place the problem was seen.

Target: **ArsenalUI 1.2.0**. Prefer additive API. Where a behaviour change is the fix (cursor, alignment,
spacing), change the default rather than adding an opt-in, and list it in the release notes. Show every new
or changed piece in the Gallery.

When done, report back a list per item: done / changed differently (how) / not done (why), with the new
public API names, so the plugin can adapt. This session does not change the plugin.

## A. Foundations (affect every component)

1. **One centre line per row.** Today text, buttons, badges, switches, chips, status dots, icons and
   search fields in one row have different heights and text sits at the top of the row while fields
   are centred (seen in the toolbar, settings rows, list rows with a 40 px icon, the log's level chips
   next to its search field, a button next to a badge). Every inline component aligns to a common row
   height and centres vertically; plain text next to a framed control aligns to the control's centre
   (frame padding). Rows with a large game icon centre their text block on the icon. Interactive
   inline components of one row (button, switch, segmented control, combo, chip, search field) share
   one height.
2. **A spacing scale.** Gaps are ImGui defaults today, so pages feel cramped: buttons stick to the
   text above, a progress bar touches the list below it, section headings follow the previous row
   without air. Define a small scale (for example tight / normal / section) in the theme and use it
   inside the components: space before a section heading, between a heading and its content, between
   a button row and the text around it, under a progress bar, between cards. Plugins should get good
   spacing without adding gaps by hand.
3. **Hand cursor on everything clickable, hover only on what is clickable.** Today `ButtonKind.Text`
   (used as a link) shows its animated underline but the arrow cursor, buttons show the arrow,
   hand-made links show the hand. Owner decision: every clickable element shows the hand cursor:
   buttons of all kinds, text buttons/links, tabs, segmented controls, chips, nav items, list items
   that act, title bar buttons, the clear "x" in search fields, calendar days, stage-track steps.
   Nothing that is not clickable may react to hover (a legend's symbols currently do).
4. **Link with icon.** Links appear everywhere ("open on the website", "help", "report", Discord).
   Owner rule: no link without an icon. Provide a link component (or a text button option) with a
   leading icon, the underline animation and the hand cursor; a built-in external-link variant (globe
   or arrow-out icon) and a help variant. One colour for all links (a content link was blue while
   every other link was teal).
5. **Font size.** Body text follows Dalamud's default size; `SmallSize`, `HeadingSize`, `TitleSize`
   are fixed pixels in `ThemeStyle` (`Drawing/FontSet.cs`). Small text is too small to read in many
   places (field labels, hints, dates, "last reported" lines). Add a theme-level scale for body text
   and derive small/heading/title from the body size, with a readable minimum for small text. The
   built-in Arsenal theme should come out a little larger than today. One size for all pages; no
   per-page font scaling.
6. **Value text style.** Numbers are monospace in some places ("55 %", "6/11", "x3") and in the body
   font right next to them in others. Add a "value" text style (numeric font, digits of equal width)
   and use it consistently in components for numbers that stand as a value: progress percent,
   "have/need" counts, counts in rows and tables, log times. Numbers inside a sentence stay in the body
   font.
7. **Max text width.** Long paragraphs (release notes, descriptions) run across the full width of a
   wide window, well over 100 characters per line. Components that render running text (what's new,
   callouts, descriptions) cap their line length at a readable width.

## B. Window shell

8. **Scrollbar and frame.** The vertical scrollbar ignores the bevelled corner of the window frame: it
   runs about a pixel past the frame and does not follow the cut corner. With a scrollbar shown, the
   resize grip in the bottom right corner (which glows green on hover) is covered. The scrollbar must
   stay inside the frame, follow the bevel, and stop short of the resize corner.
9. **Horizontal scrollbar.** Wide content (a row of 20 stage circles, a table with a long last
   column, a mit timeline) can be scrolled sideways with the mouse but shows no horizontal scrollbar.
   Show one, styled like the vertical one, whenever content is wider than the view.
10. **Window icon.** A diamond is hard-coded in front of the title (`WindowChrome.cs`, `.Compact.cs`,
    `.Fold.cs`). Let a window (or the host) set its own icon (a texture, for example the plugin icon),
    used in the open title bar, the folded bar and the compact bar; diamond as the default.
11. **Unfold button.** In the folded/compact bar the unfold button is a filled "play" triangle
    (`WindowChrome.Compact.cs`), while the fold button of the open window is a chevron. A play symbol
    reads as "start something". Use the matching chevron.
12. **Title case.** The title style upper-cases everything; a window titled with a file name
    ("eorzea-arsenal.png") shows "EORZEA-ARSENAL.PNG". Allow a title to keep its case (per window).
13. **"More" menu optional.** Every window gets the three-dot window menu, also a one-question dialog
    where it has no use. Let a window turn it off.
14. **Command palette veil.** Opening the palette lays a light, milky veil over the game, the window
    and the palette itself, so the part to work in is washed out too. The dim layer belongs under the
    palette, should darken (not whiten), and should cover the window, not the whole game screen.
15. **Command palette list.** Entries past the visible height were not visible and nothing hinted at
    more; make the list scroll with a visible scrollbar (or grow). Show an entry's keyboard shortcut
    at its right when it has one.
16. **Navigation rail groups.** `NavItem` has a label, an icon and a count only. Add group headings
    (small caps label above a group of items, like a website sidebar: an ungrouped first item, then
    groups such as "Charakter", "Gruppe", "Plugin"). Define how groups look when the rail is folded
    (for example a thin rule between groups).
17. **Toolbar layout.** The toolbar band is a plain child region. Give it layout help: items centred
    on one line (A1), group spacing, and a way to push the following items to the right edge (for
    example `ToolbarEnd()`), robust against language and font size changes.

## C. Components

18. **Themed tooltip.** `Tooltip`/`HelpMarker` (`Components/Feedback.cs`) and rich tooltips look like
    stock ImGui tooltips. Give them the ArsenalUI look (frame, padding, typography, max width with
    wrapping) everywhere, including the help markers in settings and long content tooltips (a step
    list "Kaufen ... · Aufwerten ...").
19. **Themed context menu.** One menu component used by the launcher's right-click menu and the window
    menu (and available to plugins): bevelled frame like the windows, optional small header (icon and
    name), an icon per entry, hover row with the accent bar like the nav rail, separators, hand cursor,
    disabled entries. Submenus (gap 8 below).
20. **`Section` titles.** The title is shown verbatim, `##` suffix included ("NOCH NÖTIG FÜR DIESES
    SET##NEEDS10"). Honour ImGui's convention: show the part before `##`, use the whole string as id.
21. **Clickable `ListItem`.** A list item that opens something gives no sign that it is clickable.
    When it acts: chevron at the right, hover highlight, hand cursor, optional count badge. Also the
    older `ListItem` gaps (gap 3 below).
22. **Settings rows.**
    - Help marker directly after the label text, not after the control (owner decision): the control
      column stays clean at the right edge and nothing is clipped. Today wide controls (combo, slider,
      text field) take the full width and push the "?" past the edge.
    - Child rows (a setting that depends on another) may indent their label, but the row rule and the
      control stay in the same column as the parent's.
    - Text fields as settings rows with the label on the left like every other row (today a tiny label
      above the field), with a hint text.
    - Sliders show their value; all sliders of a page start at the same x.
    - A row can carry an attached action (a button belonging to that setting) on the row itself,
      not below its rule.
23. **Settings search.** `SettingsSearch` hides non-matching rows but leaves everything else: empty
    section headings, buttons, text fields, connection blocks, notices. While searching, show only
    matching rows (and blocks registered as searchable with keywords), hide empty sections, show a
    "nothing found" state. The clear "x" gets the hand cursor.
24. **Log view.** `LogView` today: oldest first, no selection, lines clipped at the edge, the level only
    as a thin bar, level chips whose on/off state is hard to read, no hint in the search field.
    Wanted: optional newest-first order; selecting lines (click, shift-click, drag) and copying them
    with Ctrl+C next to "copy all"; wrapping (or a horizontal scrollbar); warnings and errors clearly
    coloured; chips with an obvious on/off state; search hint text; "clear" as a confirmable action.
25. **Legend.** A small legend component (symbol + label pairs) with a quiet frame so it reads as a
    legend, never interactive, sized to its content. Shows the real symbols (check, clock, cross,
    filled/outlined step), not colour names in words.
26. **Progress with value.** `ProgressMeter` puts the label/value on its own line above the bar. Allow
    the value at the right of the bar on the same line, with the width of the widest value ("100 %")
    reserved so the bar does not jump.
27. **Date field.** `DateField` shows "30 Dezember 2026": German format needs "30. Dezember 2026" (the
    day with a period). Format dates per the host language.
28. **Calendar size.** `Calendar` draws a small fixed month even on a wide page. Let it fill the
    available width (bigger day cells, room for several marks per day), responsive, with a sensible
    maximum. Marks that a legend explains by colour must actually be coloured. Also gap 17 below.
29. **Mitigation timeline.**
    - A vertical orientation (time running down, jobs as columns) besides today's horizontal one;
      the plugin will offer both as a setting.
    - Phases clearly separated (a band or header per phase), so it is obvious where P1 ends and P2
      starts.
    - Mechanic labels must not overlap each other or the time labels, and must not be cut at the edge
      (stagger them in lanes, truncate with a tooltip).
    - Horizontal scrollbar per B9. Also gap 16 below (pre-pull times, colour per mechanic type,
      wrapping hover text).
30. **Picker with search.** Long combos (an item per gear slot from a list of dozens, a gearset out of
    40) are hard to use. A picker component: opens a popover or small window with a search field,
    optional filter chips, rows with icon and subtitle, keyboard navigation; returns the choice.
31. **Wrapping block layout.** Filter bars (set choice, view switch, order combo, filter combo) stack
    vertically and waste space. A flow layout that places labelled blocks side by side and wraps them
    to the next line when the window is narrow, with even gaps.
32. **Dialog button pair.** Dialogs end with a primary and a secondary action. Provide the pair (primary
    `Fill`, secondary as a real quiet button, not a text link) and use it in `ConfirmDialog`; same order
    and spacing in every dialog.
33. **`ArmButton` without layout shift.** The arm-to-confirm pattern ("click again to confirm") is liked,
    but today the element changes kind and width on the first click and pushes its neighbours. Keep the
    size and position; show the armed state inside the same box. Also gap 6 below (`enabled`).
34. **Launcher icon.** The launcher's standard behaviour is the same in every plugin, so ArsenalUI ships
    it:
    - `LauncherState` gets a `Locked` flag (saved like X/Y/Hidden/Anchored); locked means it cannot be
      dragged.
    - Standard right-click entries in ArsenalUI's own DE/EN texts, in the themed context menu (C19):
      open, lock/unlock position, reset position, hide. Plugin entries (`LauncherMenuItem`, with an
      optional icon) are added above the standard ones.
    - Hiding shows a short notice how to get it back (where the setting is).
    - A ready-made settings block (show, lock, reset position) a plugin drops into its settings page.
35. **Segmented control.** Keep `SegmentedControl` as the standard for a choice among a few options
    (the owner likes it). Align its height with buttons and switches (A1).

## D. Earlier gaps, still open

From the first report (Eorzea Arsenal 2.0, against 1.1.0). Take them into 1.2.0 unless already done:

1. `LogView` cuts long lines (covered by C24).
2. `Section` shows `##` (covered by C20).
3. `ListItem` with a game icon leaves the icon as the last item (hover and context menu hit the icon,
   not the row); its title is its id; its text does not wrap.
4. No standalone state icon for a wrapping line (`IconLabel` does not wrap, `Badge` needs text).
5. `Callout` requires a title; page notices often have none.
6. `Button` has no icon and no description; `ArmButton` has no `enabled` flag.
7. `ConfirmDialog` cannot grey its confirm button while the confirmed call is still running.
8. Menus have no submenus.
9. `Combo`'s label consumes `SetNextItemWidth`.
10. `Tabs` neither wraps nor scrolls (ten tabs, longer in German, overflow a narrow window).
11. `Carousel`: fixed height without scrolling, wraps from last to first, index not settable from
    outside.
12. `BeginRichTooltip` does not lift an open `Card`'s width limit (components measuring the available
    width are squeezed inside the tooltip).
13. `GearSlots`: no per-slot state, hover or context menu; no two-set comparison (current against
    target, slot by slot: same / other materia / different).
14. `SourcingSteps`: no "done" without a count, one count per step only, no "no longer obtainable",
    takes the width of an auto-sizing tooltip (needs a width floor).
15. `Badge`: no "partly" state.
16. `MitigationTimeline`: no pre-pull times, no colour per mechanic type, hover text does not wrap.
17. `Calendar`: shown month cannot be reset or limited from outside; no public colour sequence for
    marks.
18. `AvailabilityGrid`: no read-only mode.

## Done means

- Each item above done, or answered with a reason, in the report back.
- Gallery shows every new or changed component and the shell changes (rail groups, window icon,
  scrollbars, palette, launcher menu, settings rows and search, log view).
- Tests where the repository tests behaviour; docs and release notes for 1.2.0 per the repository's
  rules.
- Released as 1.2.0 on nuget.org once the owner gives the go (the plugin pins the exact version).
