# ArsenalUI 1.3.0: fixes from testing 1.3.0-preview.1 in Eorzea Arsenal

Eorzea Arsenal 2.0 runs on `1.3.0-preview.1` from the local feed and was looked at in game. These are the
points that belong to ArsenalUI. Please fix them on `release/1.3.0` before 1.3.0 is published, then pack
`1.3.0-preview.2` into `C:\Users\User\Documents\ClaudeCode\FF14\Dalamud\local-feed` and add the answers to
`docs/reports/eorzea-arsenal-1.3.0.md` (numbers 35 onwards continue the existing list).

## 35 MitigationTimeline: the action tooltip grows an empty area

In the vertical timeline, hovering an action icon shows the tooltip correctly for a moment. Moving the pointer
on (over the icon, or from the icon across the lane or a mechanic band) turns it into a tall frame with a large
empty area above the text; the text and the time stand at the bottom. Seen with a long text (job, name,
category, range, cast and recast, a two-line description). Possibly two tooltips begun in the same frame (a
mechanic's and an action's: ImGui then hides the first and starts a second window) or the frame drawn at last
frame's size while the content changed. Expected: the frame always fits the text, wherever the pointer moves.

## 36 ListItem: no visible hover inside a card

A `ListItem` lights up on hover with the `Card` colour. On the page background that reads well (the operator
likes it on the "still needed" rows of Gear vs BiS), but inside a `Card` (the overview's "Zu tun") the fill is
the card's own colour and nothing shows. Expected: the same visible hover in both places, for example a raised
or accent-soft fill when the row stands in a card. Same for any other row that uses the card colour for hover.

## 37 Wrapping inside words, and separators at a line end

In narrow columns long names break inside a word: "Großmeister-Kopfstüc|k", "Großmeister-Handsch|uhe",
"Königreichsmessing-B|einschienen", "Handgele|nke" (ImGui breaks a word that does not fit at any letter).
Expected for every wrapped text of the library (state lines, paragraphs, gear tile labels, grid details):

- break at spaces and after hyphens; never inside a word while a hyphen or space allows a break;
- a single word that still does not fit: cut with "…" and the full text on hover, rather than letters on the
  next line;
- a separator " · " that falls at a line break is dropped, so no line ends in "·" ("Waffe ·" / "i785" in the
  plugin's "Dein Set" grid reads "Waffe" / "i785").

## 38 FlowBlock: blocks with the same or no label share a width

A flow block remembers its width under `GetID(label)`. Two blocks without a label (or with the same label,
"Von" / "Bis" in two flows on one tab) share one remembered width, so the second is measured at the first's
width and wraps too early. The plugin works around it with an id scope per block. A label "##month" does not
help either: the empty caption still takes a line. Expected: an id parameter on `FlowBlock`, or the width kept
by the block's position within its flow; a label that is only "##id" draws no caption line.

## 39 FlowBlock: a combo or picker with width 0 takes 120 px

Inside `ar.FlowBlock(label)` a `Combo` or `Picker` with no width gets `max(120, label)`, not the width of its
widest entry, so the plugin still passes numbers (220, 320) that are wrong in another language or text size.
Expected: width 0 means as wide as the widest entry (plus the arrow), within the block's room.

## 40 Table: columns sized by their content

`Table` has weights only. The plugin's bosses table measures every drop label to weight the columns so that
"M9S" stays narrow and "Blitzimprägnierte Glasur" is not cut, with the rest of the room at the end. Expected:
a column option for "as wide as its widest cell" (and a fixed width), the leftover room going to the columns
that stretch or to the end. The plugin then drops its measuring.

## 41 MitigationTimeline: height to the bottom, and phase axis labels

- `MitTimelineOptions.Height` is a fixed height. The plugin wants the vertical timeline to reach the window's
  bottom and computes it, subtracting the library's own row of job names by copying its formula. Expected: an
  option to fill the room left (for example `Height = 0`), never below a minimum.
- With `PhaseTimes`, ticks and labels still run from the pull: a phase starting at 1:33 gets labels like 0:27
  and 0:57. Expected: ticks and labels restart at each phase's start.

## 42 Companion window

- The window id is `##companion.{id}`, but all Dalamud plugins share one ImGui context, so two plugins using
  the same id share a window. Expected: a host-specific prefix inside ArsenalUI.
- Only the anchor point is kept on the screen; with a pivot the window itself can still go past an edge.
  Expected: the whole window kept on the screen.
- `width` excludes the frame's padding, so matching another frame (the game's tooltip) means measuring it.
  Expected: an option for the outer width.

## 43 Several lines beside a taller icon

In a group beside a game icon only the first `StateLine` or `Paragraph` is centred on the icon, which pushes
the whole block down. It reads acceptably, but expected: centre the whole group on the icon, or align it to the
icon's top when it is taller than the icon.

## Not for ArsenalUI

- The unreadable submenu "Als Teamziel festlegen" is the plugin's own: it drew raw ImGui menus inside the
  library's context menu. Fixed in the plugin with `BeginSubmenu` and `MenuItem`.
- A pre-pull band with phase times is not needed (the operator decided against it).

## Added after preview 2

## 44 Legend entries from the states themselves, and any symbol

`BadgeState.Partly` draws a half-filled diamond (left half in the wait colour, right half empty) in state lines
and gear marks, but `LegendSymbol` has no such symbol, so no legend can explain it; the operator did not know
what it meant on Gear vs BiS. The cause is general: the legend keeps its own list of symbols apart from the
states the components draw, so every new state needs a new legend symbol, and it is easily forgotten (as here).
Adding more fixed symbols would only move the problem. Expected, decided with the operator:

1. **A legend entry from a state.** An entry takes a `BadgeState` (and the other states the library draws with
   their own marks, such as a stage of `StageTrack`) and draws exactly that state's mark and colour, from the same
   code the component uses. Every state, present and future, then has its legend symbol, and the line and the
   legend can never differ. This is the main part.
2. **An entry with any symbol** for what is not a state: a FontAwesome icon, a game icon by id, and as the last
   resort a drawing callback of the plugin (draw list, the symbol's box, the colour). A plugin can then put any
   symbol into a legend without a change in ArsenalUI. Document that states are explained with 1, never redrawn
   with 2, so they cannot drift apart.
3. **The existing `LegendSymbol` values stay**, so nothing breaks. Where one of them duplicates a state's mark,
   it may draw through the state's code.

Pack as `1.3.0-preview.3`. The plugin then adds a legend at the top of Gear vs BiS from the states (on BiS,
partly, wrong or empty) and moves its other legends that explain states to entries from states.
