# Prompt for the ArsenalUI repository: what Eorzea Arsenal 2.0 missed

> Superseded by `arsenalui-1-2-0.md`, which carries these 18 gaps over (section D) together with the
> findings of the 2.0 review.

For a session working in `ArsenalUI` (`../ArsenalUI`). Eorzea Arsenal moved its whole interface onto
ArsenalUI 1.1.0 for its version 2.0 (`docs/agents/ui-2-0-redesign.md` in the plugin). Where a component was
missing or fell short, the plugin used stock ImGui inside the frame scope or a small workaround, named in its
code, and collected the cases below. Nothing here asks for a plugin-specific component; each is a gap another
plugin will meet too. Decide per item with the owner what ArsenalUI takes; the plugin removes its workaround
once the pinned version has the fix.

## Display and text

1. **`LogView` cuts long lines.** Each entry is one line clipped at the view's edge. Wrapping, or the full line
   on hover, would make it usable for real log messages (status, request ids).
2. **`Section` shows its title as given, `##` suffix included**, and keys its fold state by the full title. A
   plugin that wants a unique identity has to push an ID instead. Either strip the `##` part like ImGui does, or
   say in the guide that the title is shown verbatim.
3. **`ListItem` with a game icon** leaves the icon as the last item, so `IsItemHovered` and a context menu after
   it hit the icon, not the row; its title is also its id (no `##`), and its text does not wrap.
4. **No standalone state icon for a wrapping line**: `IconLabel` does not wrap and `Badge` needs text.
5. **`Callout` requires a title**; page notices often have none.

## Buttons, dialogs, menus

6. **`Button` has no icon and no description**; **`ArmButton` has no `enabled` flag**.
7. **`ConfirmDialog` cannot grey its confirm button** while the confirmed call is still running.
8. **Menus have no submenus** (`BeginContextMenu` with `BeginMenu` inside stays stock).
9. **`Combo`'s label consumes `SetNextItemWidth`**, so the width has to be pushed around it.

## Layout

10. **`Tabs` neither wraps nor scrolls**: ten tabs, longer in German, run out of a narrow window.
11. **`Carousel`** has a fixed height without scrolling (it clips a card with a comparison grid), wraps from the
    last card to the first, and its index cannot be set from outside.
12. **`BeginRichTooltip` does not lift an open `Card`'s width limit**: components that measure the available
    width (`SourcingSteps`, `Divider`) are squeezed to the card's edge inside the tooltip.

## Game pieces

13. **`GearSlots`** has no per-slot state, hover or context menu, and there is no two-set comparison (current
    against target, slot by slot, with "same", "other materia", "different").
14. **`SourcingSteps`** has no "done" state without a count, only one count per step, no "no longer
    obtainable" state, and takes the width of an auto-sizing tooltip (a width floor is needed).
15. **`Badge`** has no state for "partly" (for example other materia on the right item).
16. **`MitigationTimeline`** cannot show times before the pull, has no colour per mechanic (raidwide, tank
    buster), and its hover text does not wrap.
17. **`Calendar`**: the shown month cannot be reset or limited from outside; there is no public colour sequence
    for marks (the plugin copies the private slice order).
18. **`AvailabilityGrid`** has no read-only mode.

Constraints: the ArsenalUI repository's own rules apply (its `CLAUDE.md` and the foundation). The plugin is
not changed from that session; a fixed item is reported back so the plugin can drop its workaround.
