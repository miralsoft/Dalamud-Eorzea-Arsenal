# Addendum to the ArsenalUI 1.2.0 prompt

Points found while reworking the plugin after `arsenalui-1-2-0.md` was handed over. Same rules as there.

1. **`WhatsNew` with older notes folded.** The plugin shows the newest note with `WhatsNew` and wraps every
   older one in a `Section` titled "1.3.0 · 29.11.2026"; the card inside repeats the version and the date.
   Let `WhatsNew` take all notes and fold the older ones itself (header with version and date, card body
   without repeating them), or let a card hide its own header.
2. **Rail entry without a selection.** The plugin keeps a page without a rail entry (the log, reached from the
   title bar) and sets `Page = -1` while it is shown, so no entry is lit. Make that a supported state
   (no entry selected; nav scroll must not jump for -1), and/or let a nav item be an action that does not
   change the selection (the plugin's "Problem melden" entry opens a window).
3. **`AccountConnect` disconnect.** Its "Trennen" is a bare text link for a far-reaching action: a real
   button with a confirmation.

## Found while adopting 1.2.0 (gear pages)

4. **`FlowBlock` sized by its content.** Today a block takes a fixed width; the plugin guesses widths for the
   German texts, so English wraps early. Let a block measure its content (last frame, like `AlignEnd`).
5. **An "owned" state** in `StateLine`, `Legend` and the gear marks (a box): "you own it, not equipped" is a
   distinct state on BiS pages; today it is shown as a filled square.
6. **A dash/neutral "already best possible" state** for `StateLine` and `Legend`.
7. **Centring beside a taller game icon** for state lines, plain text and grid cells (slot rows, sourcing
   steps, gear grid tiles, the "becomes" arrow between two icons); `ListItem` does it, nothing else does.
8. **`KeyValue` values in the figure face**, like list values and table numbers.
9. **Picker list text size**: the picker's popup ignores a page's own text scale (`FontScope`).

## Found while adopting 1.2.0 (review, goals, relics)

10. **`GearCompare`**: rows highlight and show the hand although a click does nothing (make rows
    non-interactive unless a click handler is given); a shortened item name has no full-name hover; the
    off-hand row is drawn even for jobs without an off hand (show "empty / empty" only when asked).
11. **`JobBadge` and `StageTrack` on the row centre line** (A1 covers the other inline controls).
12. **Legend and stage track agree**: the legend draws held/missing as diamonds, the stage track as circles.
13. **`HelpMarker` after a control** should sit on the row's centre line, not at its top.

## Found while adopting 1.2.0 (teams)

14. **`DateField` width**: it takes the full available width, so two dates and a note cannot stand side by
    side in a `Flow`; let it honour `SetNextItemWidth` or a width parameter.
15. **`SourceStep` with several counts**: the step shows its tick as soon as the first count is covered; it
    should tick only when every count is covered (the plugin decides this itself today).
16. **`MitigationTimeline` with phases timed from their own start**: the server counts each phase's times
    from that phase's start, so one shared timeline with bands cannot place them; a phase offset per
    `MitPhase` (or per-phase time origin) would let one timeline show all phases.

## Found in the operator's second look (on 1.2.0)

17. **`StatusDot` and `TimeAgo` on the row centre line**: both are sized by the text line height, so next to a
    button or in a toolbar the dot sits high and the time text does not share the controls' centre.
18. **`ListItem` chevron**: too small and placed at the far right edge, far from the row's text; it gets lost.
    A larger chevron and/or a maximum distance to the text (or a hover-only stronger chevron).
19. **Counts like "1 von 3" in a value slot**: only the numbers should take the figure face; the word between
    them in the body face (a count helper or `Value` that formats "{have} of {need}").
