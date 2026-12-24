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

## Added after preview 3: the full walk-through (items 45 to 54)

The operator walked through every page of the plugin on `1.3.0-preview.3`. These points belong to ArsenalUI.
Pack as `1.3.0-preview.4` and answer in the report as before.

## 45 Buttons of one width

The overview's actions are two buttons under each other ("Inventar synchronisieren", "Checkliste
synchronisieren"), each with a status after it. The buttons have their labels' widths, so the statuses after them
start at different places. `Button` takes no width. Expected: a way for buttons under each other to share the
widest one's width (a width parameter, or an equal-width button column), so what follows them starts on one line.

## 46 ListItem: the chevron at the far right again

Item 18 kept the chevron of an opening row within a readable line of the text. Now that the whole row lights up
on hover (item 36), the operator wants the chevron back at the row's right end, as the end of the lit area.

## 47 Picker: the filter chips wrap

In a `Picker` with source chips (the plugin's "Mein Layout" piece picker: Alle, Raid, Relikt, Tome+, Extrem,
Steine, Handwerk+, Handwerk, Sonstige, Dungeon, Ultima...) the chips run past the popup's right edge and the
last ones are cut. Expected: the chips wrap onto a second line within the popup.

## 48 StageTrack when the room is short

A relic tool has 14 and more stages; the track runs past the window's right edge and the whole page scrolls
sideways (job names, headings and bars move with it). Decided with the operator, in this order:

1. shorten the connectors between the stages down to a small minimum;
2. collapse the leading run of done stages (held or ticked) into one element ("1-10" with a tick), the open stages
   after it as single circles; a click on the element expands the full track for that row (single stages can be
   taken back there as today), the hover says so. A track with every stage done collapses to one element
   ("14 von 14" with a tick, the count in the interface language) that expands the same way. An option decides
   whether a track may collapse (the plugin turns it on per row) and from how many done stages (e.g. 3);
3. shrink the stages down to about 22 px, not smaller (two-digit numbers stay readable);
4. only then the track alone scrolls sideways, never the page. No wrapping onto a second line.

Inside the collapsed element held and ticked are not told apart (both are done); the hover and the expanded track
still show it.

## 49 Table: fitted columns never overlap

With `Fit` columns whose widths together are more than the room (a narrow window), the cells overlap
("Ohrrin|Hals", "Blitzimprägnier|Blitzimprägnierte"). Expected: never overlap; either the table scrolls sideways
within itself, or fitted columns shrink down to a minimum and cut their text with "..." (full text on hover). The
operator prefers cutting over overlapping and over a page that scrolls sideways.

## 50 Table: buttons in a cell stay inside it

Cells with several buttons (the plugin's "Habe ich schon" / "Kein Interesse", "Bearbeiten" / "Löschen") run past
the cell and the table on a narrow window. Expected: the buttons of a cell wrap onto a second line inside the
cell, never past its edge (the row grows).

## 51 Settings search: keep the context

While searching, every `Heading` outside a setting row is left out (`SuppressedBySearch`), so the results stand
without their tab and section names; `Gap`/`Space` and `HelpMarker` are not left out, so large empty gaps and a
stray "?" (of a hidden heading) remain. Expected, agreed with the operator: a heading stays while at least one row
under it (up to the next heading of the same or a higher level) matched last frame, as cards already do, so a
result reads "Übertragung" / "Wann übertragen wird" / the row; gaps, spaces and help markers outside setting rows
are left out while searching.

## 52 WhatsNew: no empty strip in an opened older version

An opened older version (a row "1.3.0 · 29.11.2026") shows its notes in a card that starts with an empty strip
above the first section: the card's heading is left out (version and date are on the row), its room is not.
Expected: the card starts with its first section.

## 53 Launcher menu as wide as its longest entry

The launcher's context menu cuts "Dieses Symbol ausblenden": the text runs past the menu's frame. Expected: the
menu takes the width of its longest entry (with icon and check box), as every other menu.

Seen in a second place since: the plugin's right-click menu on a farm step cuts "NPC auf Karte anzeigen: Th..."
(one `MenuItem` with an icon inside `BeginMenu`). So it is every menu, not only the launcher's: a menu is as wide
as its longest entry.

## 54 Wrapping keeps a no-break space

The wrapping of item 37 breaks between "iLvl" and its number ("... · iLvl" / "780"). Expected: a no-break space
(U+00A0) is never a break; the plugin then writes "iLvl 780" with one. Check that ImGui's own glyph range draws it
(as a space).

## 55 The settings search field keeps the full width

On the plugin's Teams settings tab the search field at the top is as wide as the settings' control column
(about 416 px) instead of the full width it has on the other tabs. `SettingsSearch` -> `SearchField` ->
`FieldRect` takes `pendingFieldWidth` when it is set, else `CalcItemWidth()`. `pendingFieldWidth` is set by
`FieldLabel` and only cleared by `FieldRect`, so a labelled component that reads the width but does not reach
`FieldRect` in a frame leaves it for the next field drawn, which is the search field at the top of the next frame.
Expected: `SettingsSearch` always takes the full available width, and `pendingFieldWidth` is cleared at the start
of every frame scope (and wherever a labelled component ends without a field).

## 56 Table cells: ids that change every frame

`Practical.cs` pushes `ImGui.PushID(++tableCellIds)` for `CellContent`, `CellIcon`, `CellButton`,
`CellCheckbox` and `CellStar`, and `tableCellIds` is never reset (the `ArFrame` is reused and `Open` does not clear
it). So every id inside such a cell is new each frame:

- `CellContent` never finds last frame's height in `cellContentHeights`, so content is never centred in its row
  (the plugin's line-up table: job icons sit high);
- `cellContentHeights` gains an entry per content cell per frame and never shrinks (memory grows for as long as a
  table is shown);
- ImGui's click needs the same id on press and release, so buttons in such cells miss clicks. **Confirmed in game:**
  "Bearbeiten" and "Löschen" in the plugin's absence table do nothing at all; the same delete outside a table
  works. This makes buttons in tables unusable, so it is the most urgent item.

Expected: stable ids, e.g. keyed by table id, row and column, or the counter reset per table and per frame; the
stored heights keyed the same way. Please also check that `Table` pops the id it pushes for the table itself.

## 57 Combo: the open list as wide as its entries

A combo sized to its widest entry (item 39, the plugin's absence hours "19:00") opens a list that is narrower than
its entries: the list takes the field's width and its scrollbar takes room from it, so "00:00" reads "00:0".
Expected: the open list is at least as wide as its widest entry plus the scrollbar and padding.

## 58 Beside: blocks that change their height every frame

Measured in game: on the plugin's Gear vs BiS slot list (blocks beside an item icon, `using (ar.Beside())`) the
page height changes in almost every frame, also with the pointer still and no scrolling, so the scrollbar jumps.
Per slot the block's height flips between two values that differ by about 10 px (49 / 59, 58 / 68, 93 / 103,
209 / 219), frame after frame. Likely cause, two parts:

1. **The shift makes the line taller.** `Beside()` moves the cursor down to the centred `top` before `BeginGroup`.
   `EndGroup` then lays the group out from that lower start, and the line keeps the icon's height on top of it, so
   the next line starts lower by the shift (about 10 px here). A block that was centred is taller than one that was
   not.
2. **The key is the position.** The height is remembered by the cursor's position in the window. When one block
   gets taller, every block below moves, their keys change, their heights are not found, they are not centred and
   get shorter, which moves the blocks again: the layout never settles.

Expected: centring never changes the height of the line (offset the group's content inside it, or end the line at
the taller of item and block, not at the shifted start plus the item's height), and a key that does not depend on
where the block happens to be (an id from the id stack, as other components do). The plugin uses `Beside` on the
BiS slot rows and on the Kaufberater's "Jetzt am besten" and steps.

## Added after preview 7 (items 59 to 61)

## 59 SettingRow throws while searching (urgent: the window cannot be drawn)

With the settings search on (query "au"), the plugin's settings page throws every frame and Dalamud replaces the
window with its error panel:

```
System.ArgumentException: '140' cannot be greater than 0,58.
   at System.Math.ThrowMinMaxException[T](T min, T max)
   at ArsenalUI.ArFrame.SettingRow(String label, String description, String help, Boolean wideControl) in Settings.cs:line 94
   at EorzeaArsenal.Plugin.UI.Pages.SettingsPage.DrawBaseUrlAndTest(ArFrame ar)   (a wideControl row, "API-Basis-URL")
```

`textWidth = Math.Clamp(name, Px(120f), settingWidth * 0.58f)`: here `settingWidth` (`CalcItemWidth()`) was 1,
so the maximum (0.58) is below the minimum (140) and `Math.Clamp` throws. Expected: never throw (the minimum may
not exceed the maximum, for any width), and find why the item width is 1 for that row while searching (the row does
not match "au"; rows before it are left out). Without the search the same row draws fine.

## 60 Buttons in a narrow cell are cut

Item 50 keeps buttons inside their cell, but on a narrow window they are cut at the cell's edge instead of going to
the cell's next line (the plugin's absence table: "Bearbeiten" and "Löschen" cut, the columns before them cut to
"Ganzer...", "Nich..."). Expected: a button that does not fit beside the one before it goes to the next line of
the cell, and a button wider than the whole cell shows its icon only (label in the tooltip) rather than being cut.

## 61 A sideways scrollbar of a few pixels at the minimum width

At the plugin's minimum window width (980) the pages that fill the width (Teams: Farm, Abwesenheit) show a
sideways scrollbar that moves only a few pixels. Probably the content width does not leave room for the vertical
scrollbar on the right (content drawn to the full width, then the vertical scrollbar takes its width). Expected: no
sideways scrollbar when the content fits beside the vertical scrollbar.

## 62 A link that wraps

`Link` draws its label on one line. The plugin's relic rows show "Nächste Stufe:" and the pieces as one link to the
website; a paladin's two pieces ("Phantomschwert Penumbrae + Phantom-Drachenschild Penumbrae") run past the
window's right edge and the whole page scrolls sideways. Expected, as the operator asked: a link wraps within the
room left on its line like the library's other text (item 37: at spaces and after hyphens, never at a no-break
space), the following lines starting under the first letter of the label (not under the icon), one hover and one
click area over all its lines, the external-link icon once before the first line.

## 63 An error page instead of Dalamud's error panel

When a page throws while it is drawn (item 59 is one example), Dalamud replaces the whole window with its red error
panel and the stack trace. Agreed with the operator: ArsenalUI catches it, because only the library knows which of
its scopes, groups, ids and style pushes are open and can close them before drawing anything else.

- The window stays: title bar, rail, toolbar and status. Only the content area shows an error page in the theme:
  an icon, "Diese Seite konnte nicht angezeigt werden." and a short line that the game is not affected (texts in
  the host's language through the library's texts, overridable).
- Three buttons: "Erneut versuchen" (draws the page again), "Problem melden" (a callback the plugin sets, given the
  error's details), "Details kopieren" (the exception type, message and stack to the clipboard).
- The technical details folded under the buttons (a section or behind "?"), not as a red block.
- The rail stays usable: other pages open as usual; only the failing page shows the error page until it is tried
  again or the plugin is reloaded.
- The plugin learns of the error once (an event or callback with the exception), not every frame, so it can log it
  once and offer the report.
- The same for the library's other windows a plugin draws content into (dialogs, companion), as far as it makes
  sense.

The plugin then logs the error once and connects "Problem melden" to its report window. This does not replace the
fix of item 59.

## Added after preview 13 (items 64 and 65)

## 64 Settings search: "nothing found" stands off to the right

With a query that matches no setting ("war"), `SettingsSearchEnd` draws its empty state far to the right of the
content: the icon at the right edge and "Keine Einstellun..." cut by the window. Expected: centred in the content
area under the search field, the text in full (wrapping if needed).

## 65 SettingRow: the name's "?" is not counted

On a narrow window a setting's name with its help marker runs under the control: the switch covers the "?" of
"Sammlung (Reittiere, Begleiter, Orchestrion-Rollen, Karten und mehr) ?". The name column seems to be measured
without the marker (and its gap). Expected: the name and its "?" together decide where the name wraps or the control
moves, so the control never covers the marker.

## Added after preview 14 (item 66 and 67)

## 66 Calendar: days before today dimmed

The month calendar marks today and the chosen day; past days look like the coming ones. Expected (agreed with the
operator): an option to dim the days before today (number and marks in the muted colour, still clickable), e.g.
`ar.Calendar(id, ref selected, marks, new CalendarOptions { DimPast = true })` or a parameter; the plugin turns it
on for its team calendar.

## 67 A sideways scrollbar from `SameLine` followed by `NewLine`

At a narrower window every tab of the plugin's Teams page (Kalender, Farm, Abwesenheit...) still shows a sideways
scrollbar, with nothing to the right. Likely cause: `FlowBlock` (and `AlignEnd`) first call `ImGui.SameLine(...)`
and only then decide that the block does not fit and call `ImGui.NewLine()`. `NewLine` submits an item at the
cursor `SameLine` left behind, right of the previous block plus the gap, and ImGui's `ItemSize` takes that position
into `CursorMaxPos.x`, so the content is wider than the window by up to the gap (more than a scrollbar's width,
so item 61's margin does not hide it). On the calendar tab: the month block fills the width, the day block wraps
under it, and the page scrolls sideways by the flow's gap. Expected: decide before moving the cursor (from
`GetItemRectMax()` plus the gap against the right edge), or restore `CursorMaxPos.x` when the block wraps, so a
wrapped block never widens the content.

## Added after preview 15 (item 68)

## 68 A compact badge first on a line sits above the text after it

In the plugin's calendar day a past date reads `[Vergangen]  Deine Antwort: Ja  (?)`: a compact `Badge`, then
`RowText`, then a `HelpMarker`, on one line that starts with the badge. The badge stands higher than the text and
the "?" after it (they are aligned to the frame padding, the badge to the line's top). In the dates list the same
three line up, because the line already holds controls of a control's height. Expected: as item 11 did for
`JobBadge` and `StageTrack`, a badge takes a line as high as a control and stands on its centre, so badge, text and
"?" share one centre line whether or not a control comes before them.

## Added after preview 16 (items 69 to 81)

Found on `1.3.0-preview.16` while every page of the plugin was gone through for the help pictures, agreed with the
owner on 2026-12-24. Please fix all of them on `release/1.3.0`, look at each in the gallery, pack
`1.3.0-preview.17` into `C:\Users\User\Documents\ClaudeCode\FF14\Dalamud\local-feed` and add the answers to
`docs/reports/eorzea-arsenal-1.3.0.md`. Nothing goes to nuget.org yet. The causes named below come from reading the
code of preview 16; please check them rather than take them as given. Most important: 78, 79, 80, 70 and 72.

## 69 Spinner: above the text beside it

`Spinner` takes a line of its own height, 22 px, and stands at the line's top. A text after it (`SameLine`, then
`RowText`) takes a control-high line and centres on that, so the spinner sits about 10 px above its text ("Waiting
for confirmation" while connecting). Expected: the spinner stands on the centre line of a control-high line, as
`Badge` does since item 68, so spinner and text share one centre. A spinner alone on a page may stay as it is.

## 70 ItemLabel, IconLabel, JobIcons and GameIcon: on the row's centre line

These four claim only their own height at the line's top, while `Badge`, `Caption`, `RowText` and buttons beside them
take the centre of a control-high line. Seen in the plugin: a badge after an `ItemLabel` about 8 px below the name;
in the line-up "Tank" and the job icons about 10 px above "3 in the core" and "Jobs:"; in the content's resources
"Plan" above its button; in the farm by member the job icon about 8 px above the bar and its text; the badge "Best
time" lower than the caption before it.

Expected: on one line with controls, badges or text, all of them share one centre line, whichever comes first, as
`JobBadge` and `StageTrack` do since item 11 (`LineBox` in `Clickable.cs` does exactly that). Please check the pairs
above, each in both orders, and `Caption` followed by `Badge`. Mind lists that stack these labels line by line: if a
control-high line makes them visibly looser, centre on the line without making a line taller that holds nothing but
labels.

## 71 FlowBlock keeps the width of a frame in which it was cut

`flowBlockWidths` keeps what a block took last frame and `FlowBlock` uses the larger of that and its own estimate.
The same window then shows the filter of Gear vs BiS beside the view switch or on a line of its own, depending on what
was shown before. Expected: at the same window width and content always the same layout. The kept width must be the
one the block needs now, not the one it had with other content or at another width, and a block must not swing between
the two layouts from frame to frame.

## 72 A field's label belongs to its own field

`FieldLabel` draws the caption, then a spacer of half a unit. With the item spacing before and after that spacer the
label stands farther from its own field than from the field above it. In a column of fields it seems to belong to the
one above: "What happened?" in the problem report stands right under the subject field, the pickers of the purchase
advisor look the same. Expected: clearly closer to its own field than to the one above, for every labelled field
(text, multi-line, combo, picker, slider, date) and for a `FlowBlock`'s label. The total height should stay about what
it is, so pages do not grow.

## 73 GearCompare: slot names from the plugin

`GearCompare` names the slots by `host.Texts.GearSlots` ("Main hand", "Earrings", "Ring" twice). The plugin says
"Weapon", "Ears", "Ring (left)" and "Ring (right)" everywhere else. Expected: an option such as
`GearCompareOptions.SlotName` (`Func<GearSlot, string>?`), null for the library's names. The library's own two rings
could be told apart as well.

## 74 Popover: a scrollbar although everything fits

The popover of "Share" (a caption and three checkboxes, `GoalsPage.cs`) shows a scrollbar although its content fits
and there is plenty of room below and above. Expected: a popover is as high as its content and scrolls only where the
content does not fit on the screen.

## 75 Link over two lines: the icon

`WrappedLink` draws the icon at the first line's centre. Beside a row text ("Next stage: [link]"), which stands in the
middle of the two lines, the icon looks out of place. Expected: the icon at the middle of all lines.

## 76 MitTimeline: an action at 0:00 is cut in half

The scale starts 6 px in (`X` and `Y`), the action's icon is centred on its time and needs half its side. Expected: an
action at the very start and at the very end is whole, horizontal and vertical, with its hover area.

## 77 MitTimeline, vertical: the duration bar far from its icon

The icon stands at the lane's left edge, the bars of duration and cooldown at `left + laneWidth - 8 px`. With one job
shown the lane takes the whole width and the bar stands about 700 px away from the icon it belongs to. Expected: the
bars right beside the icon, whatever the lane's width; several lanes must still not touch each other.

## 78 Paragraph in a rich tooltip shrinks to a few letters

`BeginRichTooltip(maxWidth)` pushes `maxWidth` as ImGui's wrap position, but `Paragraph` wraps at `AvailableWidth()`,
which inside a tooltip is the tooltip's own size of the last frame. Every frame makes it narrower, down to a column of
a few letters. In addition a tooltip opened from a table cell is limited by the cell: `RightEdge()` still applies
`tableContentRight`, while an open card is already left out through `cardFloor`. An open setting row (`settingOpen`)
probably does the same.

Expected: in a tooltip every text of the library wraps at `maxWidth`, from the first frame on, wherever the tooltip was
opened; card, table cell and setting row of the page do not limit it and are in force again after `EndRichTooltip`.
Short content still makes a small tooltip.

## 79 A button cut in a Fit column never shows its label again

In a table cell a button with an icon that is wider than the cell shows only its icon (`ButtonCore`, item 60). The cell
then notes the cut width through `TableNatural` as what its column needs, so a `Fit` column stays that narrow for good.
With an empty header this happens in the very first frame: "Edit" and "Delete" in the plugin's absences are always
icons, however wide the window is. Expected: a cut button (icon only, or its label cut with "...") notes its full
width, several buttons side by side their full widths with the gaps, so the column grows as soon as there is room and
the icon-only form appears only where the table really is too narrow.

## 80 SettingAction: enabled, and the look inside BeginDisabled

`SettingAction` has no `enabled`. The plugin put `ImGui.BeginDisabled` around it, which blocks the click but leaves the
library's button in its full colours: "Sync collection again" looks as if it could be clicked. Expected:
`SettingAction(label, kind, enabled: true)` with the look `Button(enabled: false)` has. If it is simple, library
controls drawn inside `ImGui.BeginDisabled` should look disabled as well; if not, please say so in the report.

## 81 Slider: numbers in the plugin's language

`Slider` and the range slider (`Choices.cs`) format with `CultureInfo.CurrentCulture`, so an English plugin on a German
system shows "1,00". The date field already follows the language of the host. Expected: every number the library
formats for display follows the host's language, the cast time in `Angling.cs` included.

## Added after preview 17 (items 82 to 84)

Seen in the game on `1.3.0-preview.17` on 2026-12-24, agreed with the owner. Please fix all three on `release/1.3.0`,
look at each in the gallery, pack `1.3.0-preview.18` into
`C:\Users\User\Documents\ClaudeCode\FF14\Dalamud\local-feed` and add the answers to
`docs/reports/eorzea-arsenal-1.3.0.md`. Nothing goes to nuget.org yet. The causes come from reading the code of preview
17; please check them rather than take them as given. 82 is the important one: it stops the plugin's release today.

## 82 ImGui's "Debug" window appears while a companion is shown (new in preview 17)

While the plugin's BiS window (`BeginCompanion`) stands beside the game's item tooltip, ImGui's own empty window "Debug"
shows at the top left of the game. The plugin calls, outside of any window:

    using var ar = ui.BeginFrame();
    if (!ar.BeginCompanion(...)) return;
    ar.StateLine(...); ...
    ar.EndCompanion();

Read from the code: `StateLine` goes through `ShortBox`, which leaves `shortOpen` set. After `EndCompanion` no window is
open; `ArFrame.Dispose` calls `CloseShortLine`, that `NoteShortLine`, and that `WindowId()`, which is
`ImGuiP.GetCurrentWindow().ID`. `GetCurrentWindow` marks the current window as written to, and outside of any window that
is ImGui's fallback window "Debug##Default", which ImGui then shows for that frame.

Expected: a frame scope opened outside of a window never touches ImGui's current window outside of a window the library
or the plugin opened. The line should end with the window it stands in (`EndCompanion`, tooltip, popover, overlay), and
`Dispose` should not ask for the current window when none is open. Please also check the other places preview 17 calls
`ImGuiP.GetCurrentWindow()` or `WindowId()` for the same (`Room.cs`, `ShortLine.cs`, `Field.cs`), and the other scope the
library opens itself outside of a window, `DrawLaunchers`. A test that draws a companion with a `StateLine` as its last
item and then finds "Debug##Default" not written to would keep it fixed.

## 83 StateLine and Symbol in a table's cell no longer centre on the icon in the cell before (new in preview 17)

The purchase advisor draws the set in a plain ImGui table (`ImGui.BeginTable`, eight columns): an icon of 46 px in one cell,
`Symbol` (the arrow) in the next, another icon, then `StateLine` ("Body · i790"). Up to preview 16 arrow and text stood on
the centre line of the icons, now they stand at the top of the row, about 13 px higher. The gear against BiS page is built
the same way (icon tile in one cell, `StateLine` first in the next).

Read from the code: both used to call `CentreOnLine` always, which recognised the item in the cell before. `ShortBox` calls
it only when `DC.IsSameLine` is set, and in a new cell it is not.

Expected: as in preview 16, for everything that goes through `ShortBox`: first in a cell, with an item standing left of it
on the same row, it takes that item's centre line. What preview 17 brought for labels first on a line stays.

## 84 A badge after a heading stands lower than the heading

`Heading`, `ImGui.SameLine()`, `Badge(compact: true)`: "unsaved changes" stands about 11 px below the centre of "MY LAYOUT".
The badge takes a control-high line (item 68), the heading only its own height at the line's top. `Caption` after a heading
looks right. Expected: heading and badge share one centre line, and a heading without anything beside it keeps the height and
the distances it has now.

## Added after preview 18 (items 85 and 86)

Handed over in the chat (2026-12-24), answered by preview 19.

**85. A match of the settings search stands beside its heading, and the heading jumps.** `Heading`, `SameLine`,
`HelpMarker`, then a setting row that matches: the search leaves out the marker, the line stays open, the row starts beside
the heading, and since preview 18 both change each other's height every frame. Wanted: the marker of a heading that stays,
stays; nothing the search leaves out leaves a line open; a setting row never counts as a heading's neighbour.

**86. "PushStyleVar/PopStyleVar Mismatch!" after a page that throws.** `BeginChild("##content")` runs while
`WindowPadding` is pushed, so ImGui's recovery leaves one entry. Wanted: after a page error every stack is where it was.
