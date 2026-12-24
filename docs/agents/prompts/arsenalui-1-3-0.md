# Prompt for the ArsenalUI repository: the rest of ArsenalUI 1.3.0 for Eorzea Arsenal

For the session working in `ArsenalUI` on `release/1.3.0`. Read the repository's own `CLAUDE.md` and the
foundation first; their rules apply (branching, conventional commits, docs, tests, release flow, no AI
attribution).

## Background

Eorzea Arsenal 2.0 runs every page on ArsenalUI 1.2.0. The owner went through every page in game a second
time. Most pages are now good; what is left is polish, and almost all of it sits in ArsenalUI. The owner's
rule stays: no workarounds in the plugin, ArsenalUI fixes what it gets wrong. Everything below is wanted in
1.3.0 (owner decision, 2026-12-20); the plugin ships 2.0 on it.

Items 1 to 3 of the addendum (`arsenalui-1-2-0-addendum.md`) are already done on `release/1.3.0`
(`docs/reports/eorzea-arsenal-1.3.0.md`). This prompt carries the rest of that addendum (4 to 19, same
numbers) and what the second review found (20 to 32). The owner also said the account panel and What's new
get further changes in 1.3; keep those in step with the items here.

Nothing here is plugin-specific; where a plugin page is named, it is only where it was seen. Show every
change in the gallery page "New in 1.3". Report back by extending `docs/reports/eorzea-arsenal-1.3.0.md`:
per item done / changed differently (how) / not done (why), with the public API names. This session does not
change the plugin.

## Alignment on the row's centre line (seen on almost every page, highest priority)

11. **`JobBadge` and `StageTrack` on the row centre line.** 1.2.0's A1 covers the other inline controls; next
    to a button, a segmented control or text these two sit a few pixels high (relics page, review header).
13. **`HelpMarker` after a control on the centre line.** After a segmented control, a switch or a legend the
    "?" sits at the top of the row (gear view switch, relic legend, the "?" next to "Aktualisieren").
17. **`StatusDot` and `TimeAgo` on the row centre line.** Both are sized by the text line height, so in a
    toolbar or next to a button the dot sits high and the time text does not share the controls' centre
    ("Letzte Übertragung vor 9 Std." at the toolbar's right edge; "Inventar synchronisieren vor 8 Min." beside
    its button).
7. **Centring beside a taller game icon** for state lines, plain text and grid cells: slot rows, sourcing
   steps, gear grid tiles, the "becomes" arrow between two icons. `ListItem` centres its text block on the
   icon; nothing else does.
29. **Table cells centre their content vertically.** In a table row of text, a cell with job icons sits at
    the top of the cell while the text is centred (team line-up table).

## Settings rows

20. **Child rows keep the control in the parent's column.** The 1.2.0 report (C22) says a dependent row only
    indents its name, but `DependsOn(..., indent: true)` still moves the control left by the indent and
    shortens the row's rule at the right. Visible on every settings page ("Gehilfen einbeziehen", the BiS
    "Anzeige" combo) and in ArsenalUI's own `LauncherSettings` ("Position sperren", "Position zurücksetzen"
    starts left of the switches above).
21. **`SettingAction` with a wider gap** after the row's control (the toolbar's group gap), so the action
    does not stick to the switch ("Sammlung neu abgleichen").
23. **Text setting rows**: with a short name and a long value the field stands far right in the control
    column and the row looks empty and detached ("API-Basis-URL"). Let a text setting start its field closer
    to the name or take more of the row (for example name column sized to the name, field to the end).
22. **German launcher texts.** `LauncherSettings` and the launcher menu say "Launcher-Symbol"; the German
    interface should say "Starter-Symbol" (English stays "launcher icon"). Or let the plugin pass the name.
26. **`ConsentPanel` with descriptions behind "?".** It always prints the description under the name; owner
    rule: long explanations go behind a "?" after the name, like settings rows. A mode (or default) that
    does so, with the same row layout as `SettingRow`.

## Counts and values

19. **"1 von 3" in a value slot**: only the numbers in the figure face, the word between them in the body
    face. Today the whole string goes monospace and "von" stands with wide gaps (list trailing values,
    progress values). A count helper or a `Value` overload that formats have/need.
30. **`Ingredient`**: its count reads "0/20000" with a clock, right-aligned on the item width so it runs onto
    the card's edge when the ingredient stands beside an icon. Count in the shared have/need form ("0 von
    20.000", localized number) and kept inside the card's padding.
8. **`KeyValue` values in the figure face**, like list values and table numbers.

## Layout

4. **`FlowBlock` sized by its content.** A block takes a fixed width today; the plugin guesses widths for the
   German texts, so English wraps early and a wide window still wraps ("Reihenfolge" in the advisor's bar).
   Measure the content (last frame, like `AlignEnd`).
14. **`DateField` width**: it takes the full available width, so two dates and a note cannot stand side by
    side in a `Flow`; honour `SetNextItemWidth` or take a width.
24. **Windows that fit their content.** A small dialog opens too small and shows a scrollbar or cuts its
    buttons ("Menge ändern", the problem report). A window option: size to the content within limits (minimum,
    maximum share of the screen), re-fitted when the content grows, still resizable if allowed.
27. **Calendar on a background of its own.** At its new size the month sinks into the dark page; give the
    calendar a card or panel behind it (or an option), so days and marks read.
28. **One fold style and nothing lost at the far right.** `TreeNode` (small triangle, count at the far right)
    and `Section` (large chevron) look different on one page; a count or summary at the far right of a long
    header gets lost (relics "Fertige Jobs  17", farm "1 fehlt" on a member heading). One fold look, and
    counts/summaries close to the title or in a badge.
18. **`ListItem` chevron**: too small and at the far right edge, far from the row's text, so it gets lost
    ("Zu tun" on the overview). Larger, and/or at a bounded distance from the text, stronger on hover.
25. **Log view "Leeren"** stretches to fill the rest of the button row in the danger colour: heavy for a rare
    action that asks twice anyway. Normal width.

## States, legends, symbols

5. **An "owned" state** in `StateLine`, `Legend` and the gear marks (a box): "you own it, not equipped" is its
   own state on BiS pages; today it is a filled square.
6. **A neutral "already best possible" state** (a dash) for `StateLine` and `Legend`.
12. **Legend and stage track agree**: the legend draws held/missing as diamonds, the stage track as circles;
    a legend for a stage track shows the track's own marks.
15. **`SourceStep` with several counts** ticks as soon as the first count is covered; tick only when every
    count is covered.

## Components

10. **`GearCompare`**: rows highlight and show the hand although a click does nothing (non-interactive unless
    a click handler is given); a shortened item name has no full-name hover; the off-hand row is drawn for
    jobs without an off hand (draw "empty / empty" only when asked).
9. **Picker list text size**: the picker's popup ignores the page's own text scale (`FontScope`).
16. **`MitigationTimeline` with phases timed from their own start.** The server counts each phase's times from
    that phase's start, so one shared timeline with bands cannot place them; the plugin draws one timeline per
    phase. A per-phase time origin (or offset per `MitPhase`) would let one timeline show all phases.
31. **Mitigation timeline: a clearly visible phase boundary.** Two phases one above the other (vertical) or
    one after the other read as one; the boundary needs a visible band, rule or header that separates them,
    in both orientations.
32. **A frame for a plugin window beside game UI.** The plugin shows a BiS window right above the game's item
    tooltip, placed by the plugin every frame next to the game tooltip, not dragged. Drawn with the theme
    colours but without ArsenalUI's 1.2.0 tooltip/popover frame (traced corners, shadow, title style) it does
    not look like the rest. `ArsenalOverlay` is for player-placed overlays (drag, lock); a "companion" frame
    (or a rich-tooltip frame usable for a plugin-placed window) would fit.

## Added after the prompt was handed over (2026-12-20)

33. **`SourcingSteps` count column in the shared have/need form.** It writes "2/4" for every count; the plugin
    writes "2 von 4" everywhere else (owner rule: one count form). Format the count column as "{have} of {need}"
    in the host language (numbers in the figure face, the word in body text, see 19), for `Have/Need` and for
    each `SourceCount`. The plugin keeps feeding the column and does not write its own counts into the text.
34. **`SegmentedControl` that can be cleared.** A yes / maybe / no answer can be taken back; today clicking the
    chosen segment does nothing, so the plugin adds a small "take back" button after the control. An option
    (nullable index, or "click the chosen segment again to clear") would make that button unnecessary.

## Done means

- Each item answered in the report; gallery shows each change; tests and docs per the repository's rules.
- Behaviour that changes by default (centre lines, child rows, fit-to-content as an opt-in, fold look)
  listed in the 1.3.0 release notes.
- Released as 1.3.0 on nuget.org once the owner gives the go (the plugin pins the exact version).
