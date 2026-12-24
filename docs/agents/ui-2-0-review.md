# 2.0 review: page by page with the operator

The operator walks through every page of the 2.0 window and says what they notice. This file only
records it. Solutions are worked out once every page has been seen; then the points are done one by
one. Rule for all of it: no stopgaps in the plugin. What ArsenalUI gets wrong is fixed in ArsenalUI
(via a prompt; this repo never touches it).

## 1. Toolbar (on every page)

- Order: main switch ("Verbinden und Übertragen aktivieren") far left, "Jetzt übertragen" right
  next to it, "Letzte Übertragung" far right.
- Vertical alignment: the status text sticks to the top of the row while the button is centred.
  Everything in a row must share one centre line. This happens in several places, not only here.
- The switch and the button differ in height and shape next to each other, which looks odd.
- Overall the row feels squeezed.

## 2. Overview

- Card "Aktionen": the lines under the buttons ("... vor 4 Std.") sit too close to the buttons and
  to each other.
- "Webapp öffnen": put an icon in front, a globe, so it reads as a web link.
- The "Inventar/Checkliste synchronisieren ... vor 4 Std." lines: give them the same status dot as
  the toolbar's "Letzte Übertragung", so the same thing looks the same.
- Otherwise the operator finds the page fine.
- Noted earlier by the agent: the overview repeats the toolbar's status line and push button.

## 3. Everywhere: scrollbar and resize corner

- The scrollbar ignores the cut corner of the window frame: it runs about one pixel past the
  frame and does not follow the bevel.
- With a scrollbar shown, the green resize grip in the bottom right corner is hidden behind it.
  The scrollbar has to stop short of the corner. Affects every scrolling page.

## 4. Gear (Ausrüstung)

### Gear vs BiS

- "Einkaufsliste" and "Raster" as checkboxes: nobody understands that these are three different
  views (list, shopping list, grid). Make it one choice like the "Aktuelles Set / Alle Sets"
  segmented control, which the operator likes. Texts must be clearer too.
- The top area (compare button, set switch, filter "Alle Slots") is not tidy enough; something is
  missing. Idea: lay the controls out as blocks side by side that wrap when the window is narrow
  (same idea for the Kaufberater).
- The progress bar per set ("6/11 Slots passen", "55 %") is liked, but its style can be improved.
- List view: spacing too tight overall; with materia lines it is overloaded and hard to read.
- Grid view: looks good, only more space between the progress bar and the grid.
- "Noch nötig" lines ("Steine: 1200 · du hast 1141 ..."): spacing again.

### Kaufberater

- Overloaded. Same block layout idea: set, Empfehlung/Mein Layout and Reihenfolge side by side,
  wrapping when narrow, with more room between them.
- Spacing too tight throughout.
- "Deine Vorräte": the operator likes it a lot (grouped by upgrade material, stones, books).
- "Mein Layout": the eleven combos are very complex (long full lists). Idea: a picker window
  with search and filter for the item. The same kind of picker could serve the set selection.

### Vorschau

- Fine as it is.

### Seen by the agent on the same screenshots

- Bug: collapsible section titles show their ID suffix: "NOCH NÖTIG FÜR DIESES SET##NEEDS10",
  "DEINE VORRÄTE##ADVISORSTOCK" (already fixed on Relics and What's new, missed here). ArsenalUI
  should also honour ImGui's "##" convention in titles.
- English in the German UI: toolbar "Letzte Übertragung: now / 50s / 4m / 4h" while the overview
  says "vor 4 Std."; Vorschau "(11 items)". The "(11 items)" form also breaks the counter rule.
- Rows with a 40 px item icon: the text sits at the top of the icon instead of its middle (the same
  alignment issue as in the toolbar). In "Mein Layout" the slot icon and its combo do not line up.
- Kaufberater "Dein Set" grid: rows with an arrow and a second icon push the slot name to the
  right, so names in one column do not start at the same x.
- Colour legend ("Grün = auf BiS · Blau = ...") explains colours in words; the rows use symbols
  (check, clock, dash). A legend with the real symbols reads better.
- "Auf BiS" and "ø iLvl" are key/value rows, "1141 Steine · Wochenlimit 900" right below is plain
  text.
- Counts in several forms: "3/1", "0/2", "(0/1)", "x3", "1×". "Blitzimprägnierte Lösung · 3/1"
  (have 3, need 1) reads oddly.
- Order item 2 says "jetzt" with a check and directly below "1× Blitzimprägnierte Glasur (0/1)"
  missing: reads like a contradiction.
- "Mit BiS vergleichen" sits above the set switch, "Neu berechnen" in the Kaufberater sits right of
  it: same kind of action, different name and place.
- "Mein Layout": "Layout speichern" looks disabled or secondary next to "Empfehlung übernehmen".
- Vorschau: every row has the same shirt icon; a job icon would say more.
- Monospace for "6/11 Slots passen", "55 %" and "x3" next to the normal font.
- The small dots over the content are ArsenalUI's rising bubble animation, on purpose and on
  every page. Not a finding.

## 5. Review (Abgleich)

- Top row: "Neu lesen" button and the badge "eine Zeile nicht im Spiel" differ in height and do not
  share a centre line.
- Next to "PCT Piktomant" show the job icon.
- "zuletzt gemeldet 21.08.2026" is tiny, nearly unreadable (fine, as it is minor).
- Far too much text in the decision card; nobody reads it.
- "Ausrüstung zeigen" view looks good.
- "Gezeigtes Set wechseln" / "Ausrüstung ausblenden": buttons too close to the text above.

### Seen by the agent on the same screenshots

- The confirm step ("Bitte bestätigen: Wieder fragen", "Abbrechen" / "Ausführen") replaces the whole
  page: no hint which set it is about, "Ausführen" says nothing, and the red danger colour is used
  for a harmless action. Elsewhere 2.0 uses a modal confirm dialog that names the action.
- The two action buttons stand above the explanation, before the player knows what it is about.
  Neither is marked as the suggested one, although for an exact copy the answer is clear.
- Three text colours stacked (yellow warning, green note, white question) instead of callouts.
- The same fact twice: "Das ist eine Kopie von Piktomant (#25)" and "Sieht zu 100% aus wie
  Piktomant (#25): 11 gleich, 0 mit anderer Materia, 0 anders". Zero counts are noise.
- "Auf der Website öffnen" sits lower than "PCT Piktomant"; "Ausrüstung zeigen" sits lower than its
  text line (alignment again).
- Jargon: "Gespeicherte Zeile ohne Gearset im Spiel", "eine Zeile nicht im Spiel", "Neu lesen".
- The badge uses the clock (waiting) icon for something that needs a decision.
- Gear grid in the card: item names at the top of the 56 px icons instead of their middle.

### Review: nothing open, one set aside (agent, operator sent the screenshot without remarks)

- The empty state ("Gearset-Abgleich / Nichts offen.") looks clean.
- "Wieder fragen" is harmless and reversible, yet it leads to the full-page confirm step above. It
  needs no confirmation at all.
- The badge "1 beiseitegelegt" at the top says the same as the section title "Eine Zeile
  beiseitegelegt" right below it; the badge and "Neu lesen" again do not share a centre line.
- Jargon "Zeile" again in the section title.
- The set-aside card has no "Ausrüstung zeigen", the open decision card has one.
- Same as the decision card: job icon missing, "Auf der Website öffnen" sits lower than the name.

## 6. Goals (Ziele)

- "Auf der Webseite öffnen": globe icon in front (same as on the overview).
- "Aktualisieren": fine, but the spacing is off again.
- "Kosmo-Kohle 0/200" on the open goal card: the count runs past the right edge of the card
  (right margin wrong). Same on "Was noch fehlt" ("0/20000" hard against the edge).
- "Ziel entfernen" / "Teilen" as links: rethink. "Teilen" opens a team popover; "Ziel entfernen"
  turns into a button "Zum Bestätigen erneut klicken" on the first click. The operator likes the
  confirm idea, but the row shifts and a link suddenly becomes a button.
- "Was noch fehlt": very hard to follow. "Für: Sternenläufer ..." is tiny and it is not clear what
  is needed for what.
- "Erledigte Ziele": fine as it is.

### Seen by the agent on the same screenshots

- Possible bug: the same item shows "0/200" on the open goal and "0/20000" on "Was noch fehlt".
  One of them is wrong (or they mean different things without saying so). Check before redesign.
- Spelling differs between pages: "Auf der Webseite öffnen" here, "Auf der Website öffnen" on the
  review page.
- "Aktualisieren" is grey on the first screenshot and teal on the others: looks disabled while
  loading, without saying so.
- Goal titles are clickable (they open the website), but they behave unlike the other links:
  "Auf der Webseite öffnen" shows the animated underline (growing from the middle) on hover but no
  hand cursor; the goal title shows the hand cursor but no underline. All links must behave the
  same (operator). Likely an ArsenalUI link component vs. a hand-made link in the plugin.
- The action links are indented further than the title; icon, title and links do not share a
  left edge or a centre line.
- The achievement goal "Errungenschaft: Befrieder der Bestien" shows no progress and no label like
  "Zum Sammeln"; the two goal kinds look different without a reason.
- The share popover shows a scrollbar for three entries and covers the text below. The card does
  not show whether or with which teams a goal is shared.
- Open goals are cards; "Was noch fehlt" and "Erledigte Ziele" are plain rows. Three tabs, three
  looks.
- "Erledigte entfernen" is a big red button at the top, even for a single entry.
- The note "Alle Zahlen kommen von der Webseite ..." is plain body text above everything; a quiet
  hint would do.
- Monospace again for "0/200".

## 7. Relics (Relikte)

- Top area too tight again.
- Progress bar of a relic group: too little space to the first job row below it. Spacing needs a
  full pass on this page.
- Legend ("im Besitz / abgehakt / fehlt"): good idea, but it needs room and a visual frame (border
  or similar) so it reads as a legend. Today its symbols react to hover like the real stage
  buttons, so it feels clickable and nothing happens.
- "Nur offene" works, but its use does not feel perfect yet; rethink how it is shown.
- Handwerk und Sammeln: same layout with more stages, no separate points.
- Missing horizontal scrollbar: with a narrow window the 20 crafting stages overflow; scrolling
  sideways works with the mouse, but no scrollbar is shown.

### Seen by the agent on the same screenshots

- "4 von 21 Jobs fertig" on the header line is too small; make it larger (operator agrees).
  Percentage: move it from its own line above the bar to the right of the bar, same line, to save
  a row (space is scarce; the look itself was fine). The bar gets shorter; reserve the width of
  "100 %" so the bar does not jump. ("100 %", "19 %" are in monospace.) Likely the same for the
  set progress bars on Gear vs BiS.
- Finished rows (all stages filled plus a "fertig" badge) take as much room as open ones; in
  Manderville 17 finished rows push the two open ones out of view. The badge repeats what the
  filled stages already say.
- Decided, not a finding: all groups start collapsed and the player opens the one they care about;
  the collapsed header with its bar is the summary. (The screenshot only showed Manderville open
  because the operator had opened it.)
- Open rows ("Nächste Stufe: Manderville-Kodex", two lines) are taller than finished rows, so the
  row rhythm jumps; the small label sits at the top, not on the stage track's centre line.
- Stage numbers 10 to 20 are cramped inside the small circles.
- The intro line ("Relikte in Projektionstruhe und Kabinett zählen ...") and the click hint are
  plain text again, the hint very small (same pattern as on Goals).

## 8. Teams

### Header (on every tab)

- Every link gets an icon: "Im Web öffnen" a globe, "Hilfe" a help icon. Rule for the whole plugin:
  no link without an icon.
- The badge "Tank: besetzt · Heiler: 2 von 2 fehlen · DPS: 2 von 4 fehlen" sits too close.
- The tabs are fine, but they do not stand out: the team block above (combo, refresh, links,
  badge) is crowded and runs straight into the tabs. Needs a clear separation (a rule or similar);
  agent to propose.

### Termine

- Missing horizontal scrollbar; "Im Web öffnen" is cut off at the right.
- Overloaded. Keep one line per date, rather trim text than wrap. Rethink the rows.

### Kalender

- Far too small; the page has much more width. Make it responsive and larger.
- The day's appointments below the calendar are fine.
- Link icons again.

### Zeiten

- Fine, apart from link icons.
- Poll card: "Ja / Vielleicht / Nein" must be buttons, not bare links.
- "Nach meinen Zeiten antworten" does nothing for the operator; unclear why.

### Aufstellung

- Job icons: the current ones are not nice. Use the familiar FFXIV job icons the community uses
  (the operator thought these had been picked before).
- Spacing again.
- The member table (character, player, position, jobs, status) is good.
- Tank / Heiler / DPS rows: put the role icon in front.
- The role icons at the top (filled = taken, outline = missing) are not understood at first.

### Mit-Plan

- Offer two views, left to right (as now) and top to bottom, configurable.
- Phases are hard to tell apart (where P1 ends, P2 starts); with "Sonstige" and "Alle Jobs" it gets
  cluttered.
- Filters: spacing again; put "Phasen" and "Mechaniken" side by side.
- The operator likes the view in principle but finds it not yet good enough.

### Inhalte

- Resource buttons like "M9S" are links but show no hand cursor.
- Drops: maybe item icons. Today the page looks thrown together.
- The "##" bug again: "SAVAGE (AKTUELL)##C2", "ULTIMATE FRU##C6" and others.

### Ziele (team)

- "Habe ich schon" / "Kein Interesse" must line up as one column of equal buttons per row, not
  float after each name.
- Spacing; buttons sit at the top of the row instead of its centre line.

### Farm

- Overwhelming: many colours, little meaning. Operator asks the agent for an assessment.
- The "Bezugswege" tooltip does not look modern like the rest; probably needs a themed tooltip
  component in ArsenalUI.

### FFLogs

- Show it better: colours for kills and wipes (green/red), icons, a nicer summary.
- "Bericht" link: icon.

### Abwesenheit

- "Bearbeiten" / "Löschen": buttons instead of links.
- The note ("(Portugal)") is not placed well next to the dates.
- Spacing; texts very small, hard to read.

### Cross-cutting question from the operator: hand cursor

- Should every clickable element (buttons and links) show the hand cursor, the same everywhere?
  Today: ArsenalUI links show the underline but no hand, hand-made links the hand but no underline,
  buttons the arrow. Agent to assess (see the reply in the session; recommendation recorded below).

### Seen by the agent on the same screenshots

- Bug: the answer buttons read "= Ja". The marker for the current answer renders as "=" (most
  likely a missing icon glyph).
- Bug candidate: on team goals the cost is "20.000 Kosmo-Kohle", matching "Was noch fehlt"
  (0/20000). So the "0/200" on the personal goal card (section 6) is the wrong one.
- Bug candidate: "Habe ich schon" / "Kein Interesse" appear on every member row, also for other
  players. Check whether a player may answer for others (maybe only for placeholders).
- Counter rule broken: FFLogs "1 Kills", "1 Wipes".
- Gendered text: Farm says "Hat er schon, nur nicht angelegt"; the player can be anyone.
- Termine: 26 dates times three buttons plus a link make a wall of buttons. The answer is a choice
  of three, exactly what the segmented control does that the operator likes; "Ja 5 · Vielleicht 0
  · Nein 0 · von 5" is tiny and repeats itself.
- The team combo says "fehlt 2 Heiler, 2 DPS" and the badge right below says it again; the badge
  uses the clock icon; "Heiler: 2 von 2 fehlen" reads awkwardly.
- Kalender tab repeats "Aktualisieren" and "Im Web öffnen" right under the header that has both.
- Kalender legend promises colours ("alle da", "unklar", "jemand fehlt") but every day dot is white.
- Zeiten: "Nach meinen Zeiten antworten" is most likely disabled because no times are entered
  ("Du hast noch keine Zeiten eingetragen"); the button needs to say why. "Heute nicht" buttons
  float between two sections without a heading. "von 4 im Stamm" and "5 von 5" next to each other
  confuse. Zero counts again.
- Four ways to say the same link: "Im Web öffnen", "Auf der Webseite", "Auf der Webseite öffnen",
  "Auf der Website öffnen".
- Poll counts "0 ja · 0 vielleicht · 0 nein" lowercase, appointment counts capitalised.
- Aufstellung: "Einladungslink erstellen" is the big primary button at the top although it is
  rarely needed. The "Nächster Termin mit offener Position" badge uses an X icon that looks like a
  close button; the "abgesagt" line below has no visible relation. "Stamm 3 von 2" reads oddly.
  Long job abbreviation lists ("fehlt im Stamm: MNK, NIN, SAM, ...") where icons would fit. The
  Position column is empty for everyone. Job icons in the table sit at the top of the row.
- Mit-Plan: mechanic labels in English with brackets ("[raidwide]"), overlapping each other and the
  time labels, cut off at the right ("Mana Burst [tanl"). "Phasen:" / "Mechaniken:" labels sit
  higher than their chips. Ticking "Alle Jobs" removes the job combo and the layout jumps.
- Inhalte: "[Plan]", "[Notiz]", "[Bild]" as bracketed text next to an icon that already says it;
  "[1] M9S" numbering; plan entries are buttons, the note is plain text with its body on a line
  below; drops in tiny grey.
- Team goals: second card "Was Mitglieder für dieses Team teilen" repeats the same item. A table
  like the one in Aufstellung would fit the member rows.
- Farm: every badge uses the same diamond icon ("Stamm", "Savage", "Tome+", "unbekannt"), so it
  means nothing. "DRK · Dunkelritter" says the job twice; "Irgendein toller Char · DRK ·" ends in a
  stray dot. Content links ("Arkadion ...") are blue, every other link is teal. Sentences start
  lowercase ("das Set braucht ..."). Every slot gets a row, also finished ones. Colour legend in
  words again.
- FFLogs: the button shows "Guild #140823" instead of a name. Fight names mix languages ("Red Hot
  and Deep Blue", "Der Tyrann"). Date tiny next to the title.
- Abwesenheit: "Gespeichert." appears tiny under the team badge, far away from the form. Dates read
  "30 Dezember 2026" without the period after the day (date picker formatting). The note field is
  narrow. It is not clear whether an absence is per team or for all teams.

### Agent assessment (given in the session, to be confirmed by the operator)

- Hand cursor: yes, on everything clickable (buttons, links, tabs, chips, segmented controls, nav
  items), the same everywhere; nothing that is not clickable may react to hover (legends). This
  belongs into ArsenalUI's components, not into each page.
- Farm: answer "who still needs what, and where does it come from". Per member one summary line
  (progress bar like the set bars, "5 fehlen · 6 nur anlegen"), collapsed; expanded only the slots
  that need action; finished and "only equip" slots as one line. Same status symbols as Gear vs
  BiS instead of coloured badges; source as small text, not a badge. Possible second view "by boss":
  which member needs which drop from which fight (ties in with the drops on Inhalte).
- FFLogs: per report one compact row: date in its own column, kills green / wipes red with
  singular/plural, the fights as small chips, link with icon. Guild name instead of the number.

## 9. Log

- Newest entry on top (reverse the order).
- Lines cannot be selected. Wanted: select a few lines (for example the last two or three) and copy
  them with Ctrl+C, not only "Kopieren" (all) and "Leeren".
- Height again: the level chips and the search field differ in height and do not share a centre
  line.
- Otherwise the page is fine.

### Seen by the agent on the same screenshot

- Long lines are cut off at the right ("goals-from-r...", "348 portra..."); no wrapping and no
  horizontal scrollbar (already in the ArsenalUI gaps prompt as the missing wrap).
- Errors and warnings do not stand out: "Currency sync failed: Network." looks like every other
  line; the level is only a thin bar after the time.
- Noise: "Saddlebag not declared ..." and "Armoire not declared ..." repeat every five minutes. Say
  it once per session (or at debug level).
- Mixed languages: log text is English (R5), but some lines carry German UI strings ("37 Gearsets
  übertragen", "Besitz übertragen: 295 Gegenstände", "Ein Wochenfeld übertragen").
- "Kopieren" is a button, "Leeren" a link; "Leeren" deletes without asking. Unclear whether
  "Kopieren" copies everything or only what the filter shows.
- Which level chips are on is hard to tell (Debug looks off, the others on, by border colour only).
- The search field has no hint text.
- Placement (operator): Log is the least important page. Move it to the bottom of the rail, or
  better into the title bar.
- Agent note: "Was ist neu" (gift) already sits in both the rail and the title bar. (The wrench in
  the title bar is not Einstellungen but the developer window, see sections 10 and 15.) Idea for
  the end: rail = content pages, title bar = tools; Log could join the bug button or the "more" menu.

## 10. Navigation rail and title bar

- Group the rail like the website does ("MEIN CHARAKTER", "GRUPPE", "BIS-DATENBANK"): small
  headings over related pages, so it is clearer what belongs where.
- Redundancy between rail and title bar is fine (operator), for example Was ist neu in both. The
  same function must use the same icon in both places.
- Correction (verified in code): the wrench in the title bar is the developer window (compiled into
  local developer builds only, `AddDevToolsButton` in Plugin.cs), not Einstellungen. Einstellungen
  has no title button today. Operator wants one: Einstellungen as a gear in the main window's title
  bar, same icon as in the rail.
- "Problem melden" also in the rail (today only the bug button in the title bar).
- Log: only in the title bar, not as a rail entry.
- Agent note: ArsenalUI's `NavItem` has only a label, an icon and a count; group headings (and how
  they look when the rail is folded, for example as a thin rule) are an ArsenalUI gap.

## 11. Command palette (Ctrl+K / search button)

- The palette lays a milky, light veil over everything: the game, the window and the palette
  itself, so the part you should work in is washed out too. Looks bad. (ArsenalUI.)
- Content is fine: actions plus pages, searchable; Log may be in it.

### Seen by the agent on the same screenshot

- The veil is light instead of dark, and it sits above the palette instead of below it. A dim
  layer belongs under the palette and should darken, not whiten; dimming the whole game screen
  outside the window is heavy for a plugin window.
- The list ends with "Log": Freigaben, Einstellungen and Was ist neu are not visible and no
  scrollbar hints that there is more (check whether they are missing or only cut off).
- No keyboard shortcut is shown next to the entries (for example for "Jetzt übertragen").

## 12. Sharing (Freigaben)

- Fine in principle, but the long descriptions belong behind a "?" help marker, as agreed at the
  start. Rule for the whole plugin: long explanations go into the "?" (Settings does it often, the
  other pages hardly ever; this page is where it matters most).
- "Übernehmen" plus "Schließen ohne Übernehmen lässt alles, wie es ist.": drop the sentence and call
  the button "Speichern".

### Seen by the agent on the same screenshot

- The switches stand in a column in the middle of the page, not at the right edge, and sit at the
  top of their row instead of its centre line.
- The intro says the drop reports stay off until you switch them on, while the drop switch is on:
  the text is written for the first start and is wrong afterwards. It also says "jederzeit in den
  Einstellungen ändern" on the very page where you change it.
- Two save models: this page needs a save button, the Settings page applies changes at once. As a
  rail page (not first start) the switches could apply at once too; a save button only makes sense
  in the first-start consent step.
- "3 von 3 geteilt" says little; "Auch Besitz (Inventar) übertragen" starts with "Auch", which only
  made sense in the old dialog.
- This is the only page with a big page title ("WAS DARF ÜBERTRAGEN WERDEN?"); no other page has
  one.

## 13. Settings (Einstellungen)

- The tooltip behind "?" must look modern, in the ArsenalUI style, everywhere (same point as the
  "Bezugswege" tooltip on Farm). ArsenalUI.
- Indented child rows ("Gehilfen einbeziehen" under "Auch Besitz", "Anzeige" under "BiS-Info"):
  the row rule is indented too and the switch leaves the column, which looks restless.
- More space before every section heading, so a new section is visible as such.
- "Sammlung neu abgleichen" belongs to the collection row but stands below its rule, so it does
  not look attached; it should sit on the same height or be designed differently.
- "?" markers should sit on the row's centre line. Open question: "?" next to the switch or next to
  the label text (agent to assess).
- Rows with a combo, slider or text field: the "?" is cut off at the right edge (width computed
  wrongly), for example on "Anzeige", "Ressourcen-Beschriftung", the sliders, the URL fields.
- Settings search is great, but the result view looks very bad (searched "toast").
- The clear "x" in the search field shows no hand cursor.
- Verbindung tab: everything close together; status, base URL and test button do not look good yet.

### Seen by the agent on the same screenshots

- Search filters only the switch rows. Section headings with no match stay ("ÜBERTRAGUNG", "WANN
  ÜBERTRAGEN WIRD", ...), and everything that is not a row stays visible regardless of the search:
  "Sammlung neu abgleichen", the Webapp-URL field, "Standard wiederherstellen", the whole
  Verbindung block and the third-party notice. No "no results" state.
- Labels sit at the top of the row, the switch on its centre line.
- The text fields (Webapp-URL, API-Basis-URL) use a tiny label above the field, every other row has
  the label on the left; Webapp-URL has no hint text.
- Sliders show no value; the two sliders start at different x.
- "Teams-Begleiter" appears twice (Übertragung and Teams tab). Sharing switches also live on the
  Freigaben page (fine as redundancy, but must stay in sync).
- The risk switch on Verbindung puts the switch left of its label, every other row the other way
  round. "Trennen" is a bare link for a far-reaching action.
- Straight quotes in labels: "'Bezug' bei BiS-Teilen", "'Was ist neu' nach einem Update",
  "'Sonstige'-Mechaniken"; German text wants „...“. Jargon: "BiS-Info beim Item-Hover anzeigen".
- Charaktere tab: "Charaktere (?)" is a plain label, not a section heading like on the other tabs.
- First row on Übertragung and Teams stands above any heading, the rest below headings.

### Agent assessment: where the "?" goes

- Next to the label text, not next to the control. The help explains the setting (the label), the
  control column stays one clean column at the right edge, and nothing can be cut off at the right.

## 14. What's new (Was ist neu)

- The operator likes the page (Neu / Geändert / Behoben, newest open, older collapsed).
- Text size: slightly small for so much running text; open question whether to enlarge (costs
  lines; the page is not the most important one).
- Top: put "Vollständiges Changelog" at the right edge and let the intro sentence take the line
  (two lines if needed) instead of stacking text and button.

### Seen by the agent on the same screenshots

- An opened older version repeats itself: the collapsible header says "1.3.0 · 29.11.2026" and the
  card inside says "1.3.0" and "29.11.2026" again.
- "Geändert" uses the clock (waiting) icon; the section icons should say what they mean (for example
  a star or plus for Neu, a pen or arrows for Geändert, a wrench for Behoben).
- The date under the version number is tiny.
- Lines run across the full width (well over 100 characters on a wide window), which makes long
  notes harder to read than the font size does. A maximum text width would help more than a larger
  font.
- "Vollständiges Changelog" opens GitHub: link icon per the link rule; "Changelog" could be German
  ("Alle Änderungen auf GitHub").
- 2.0 content: the headline change ("Neues Design in einem Fenster") sits under "Geändert" after
  three smaller "Neu" items; check the order and section when the release date is set.

### Agent assessment: font size

- Keep the body size the same as on every other page; if it feels small here, it is small
  everywhere and belongs into ArsenalUI's base size. For readability here: limit the line width.

## 15. Report window (Problem melden / Nachricht schreiben) and developer window

- The bottom lines ("Mitgesendet: ...", "Lieber direkt schreiben? ...") are tiny.
- "Discord öffnen": link icon missing, and its position (floating in the middle of the last line)
  is poor.
- Spacing again; "Wähle ein Thema ..." and the other hints are too small to read.
- Betreff, "Was ist passiert?", the topic choice (Feedback / Fehler melden / Vorschlag / Sonstiges):
  fine.
- Wrench / developer window: the wrench opens the developer window (local developer builds only),
  in the main window and in the report window alike. Decision: keep the wrench only in the main
  window, drop it from the report window. Add Einstellungen as a gear to the main window's title
  bar. The developer window may stay as it is; it does not need to be pretty.
- "Senden" is not available at first; after typing a little, "Bitte beschreibe es mit mindestens
  10 Zeichen." appears next to it. The rule is not known up front, the hint shows up late, and the
  wording does not build trust or explain much. Rework.

### Seen by the agent on the same screenshots

- Show the requirement before typing, under the text field (for example a counter towards the
  minimum, with singular/plural), instead of a disabled button and a late message.
- The field label stays "Was ist passiert?" for every topic; for Vorschlag or Feedback it should
  follow the topic.
- "Mitgesendet" lists raw technical values: "2026.11.25.0000.0000 · 15.0.4.3 (release) · WhatsNew"
  ("WhatsNew" is an internal page id in English). Transparency is good, the form is not; a "?"
  with a readable list would fit.
- "Lieber direkt schreiben? Sanaka Sundream · Twintania" does not say that this is the developer's
  in-game contact.
- The window is titled "Nachricht schreiben", the button that opens it "Problem melden".
- The intro sentence is long; candidate for the "?" rule.
- Developer window (operator only, low priority): its tabs look like buttons, not like the tabs on
  every other page.

## 16. Folded window (compact bar)

- Drop "Letzte Übertragung: 57m" from the folded bar; nothing needs to be shown there (operator).
  Plugin side: `MainWindow.DrawCompactStatus` draws it today; leave it empty.
- Show the plugin's own icon instead of the diamond in front of "EORZEA ARSENAL", for more character
  and so it is clear where the window comes from. Agent: the diamond is hard-coded in ArsenalUI's
  window chrome (`WindowChrome.cs`, `.Compact.cs`, `.Fold.cs`); a window icon option is an
  ArsenalUI gap. Should apply to the unfolded title bar too, not only the folded one.

### Seen by the agent on the same screenshot

- The unfold button is a filled "play" triangle (`WindowChrome.Compact.cs`), while the fold button in
  the open window is a chevron. A play symbol reads as "start something"; unfolding should use the
  matching chevron. ArsenalUI.

## 17. In-game additions: BiS overlay, context menu, goal quantity window

- BiS overlay (our own small window next to the game tooltip, "Eorzea Arsenal · BiS"): bring it
  into the ArsenalUI style, like the tooltip rework. Rule: what is our own window gets our style.
- What lives inside the game's own UI (the context menu "Als Teamziel festlegen" with the team
  list) stays in the game's style. Decided, not a finding.
- Goal quantity window ("Als Ziel hinzufügen", amount with - / +): the operator likes it.
- Wrench (developer window): only in the main window, in no other window (also not here).
- Maybe an "open on the website" link; operator unsure, as it could overload the small window.
  Leaning towards no.

### Seen by the agent on the same screenshots

- Quantity window: "Wie viele willst du haben?" and "Jetzt in deinen Taschen: 1" are tiny; "Taschen"
  may be too narrow if the count includes armoury, saddlebag or retainers (check what it counts).
- "Abbrechen" is a link next to the "Hinzufügen" button; a dialog's two answers should look like a
  pair (secondary button), the same in every dialog.
- The small dialog carries the "more" menu (three dots) in its title bar; a one-question dialog does
  not need it. Probably an ArsenalUI default for every window.
- The lines "Owned", "Locations", "Sources", "Uses", "Marketboard Price" in the game tooltip come
  from other plugins, not from us; nothing to do.

## 18. Image window

- Fine overall. Open question: fixed size, or does the image follow the window size?
- Wrench: remove (main window only).

### Seen by the agent on the same screenshot

- The image sits at the left with empty space on the right; it should be centred.
- The title shows the file name in capitals ("EORZEA-ARSENAL.PNG"); the title style upper-cases
  everything, which does not suit file names.

### Agent assessment: size

- Like a normal image viewer: the window opens fitted to the image (capped at a share of the screen,
  for example 80 %), the image always scales to fit the window keeping its aspect ratio, centred,
  never blurred by upscaling a small image far beyond its own size. Optional: a click switches to
  100 % with scrolling for large screenshots (mit plans, maps).

## 19. Launcher icon (Starter-Symbol)

- The icon itself is fine.
- Its right-click menu ("Dieses Symbol ausblenden", "Position zurücksetzen") should look more modern
  and match the design. Operator asks for ideas.

### Agent ideas (to be confirmed)

- One themed context menu component in ArsenalUI, used everywhere (launcher, the window's "more"
  menu): the bevelled frame of the windows, a small header with the plugin icon and name, an icon
  per entry (eye-slash for hide, crosshairs or rotate for reset), hover row with the accent bar like
  the navigation rail, a thin rule between groups, hand cursor.
- Useful entries on top: "Eorzea Arsenal öffnen", "Jetzt übertragen", "Einstellungen"; below a rule
  the icon's own entries (reset position, hide).
- Hiding must say how to get it back (a short toast "Wieder einschalten unter Einstellungen ·
  Anzeige"), otherwise a player who hid it by accident cannot find it again.
- Lock position (operator): a setting "Position fixieren" plus a matching entry in the right-click
  menu, so the icon can no longer be dragged. Click-through makes no sense for a launcher (clicking
  it is its purpose). Show/hide already exists in Settings.
- Agent note: ArsenalUI's `LauncherState` has X, Y, Hidden and Anchored but no lock; a `Locked`
  state (saved like the others) is an ArsenalUI gap. `LauncherMenuItem` is label plus click only, so
  extra entries (open, push, settings) can be added by the plugin today, entry icons need ArsenalUI.
- Decided (operator, agent agrees): the launcher's standard behaviour belongs into ArsenalUI, since it
  is the same in every plugin. ArsenalUI ships the lock state, the standard right-click entries
  (open, lock/unlock position, reset position, hide with the "how to get it back" hint, in its own
  DE/EN texts) and a ready-made settings block (show, lock, reset) the plugin drops into its
  settings page. The plugin only adds its own entries on top (for example "Jetzt übertragen").

---

# Evaluation (agent, 2026-12-19)

Most points share a few root causes. Fixing those once (mostly in ArsenalUI) clears dozens of
single findings; page work comes after.

## Root causes

1. **No common centre line.** Text, buttons, badges, switches, chips and icons have different
   heights and are placed top-aligned. Seen on every page (toolbar, rows with icons, settings rows,
   log filters, review header). ArsenalUI: one row height and vertical centring for all inline
   components; text next to a field aligned to the field.
2. **No spacing scale.** Section headings, buttons under text, bars over lists, cards: gaps are
   ImGui defaults. ArsenalUI: fixed gaps (before a heading, between groups, under a bar) used by
   the components themselves; plus a toolbar layout (groups, right-aligned group).
3. **Interactive feedback is inconsistent.** Hand cursor sometimes, underline sometimes, hover on a
   legend that does nothing. ArsenalUI: hand cursor on everything clickable, no hover on anything
   else, one link component with an icon.
4. **Too much visible text.** Long explanations as small running text. Plugin: "?" rule, shorter
   texts, one wording per thing.
5. **Missing building blocks.** Themed tooltip, context menu, nav groups, item picker with search,
   wrapping block layout, horizontal scrollbar, log with selection. ArsenalUI.

## A. Real bugs (plugin, first)

- "##" suffix visible in collapsible titles: `BisPage.cs:546`, `AdvisorPage.cs:937`,
  `TeamsPage.Hub.cs:48` (use PushID as on Relics/What's new).
- "= Ja": the current-answer marker "●" is missing from the font and renders as "="
  (`TeamsCalendarTab.cs:250`, same in `TeamsPage.Events.cs`). Use an icon instead.
- Personal goal shows "Kosmo-Kohle 0/200", team goal and "Was noch fehlt" say 20.000: verify and fix.
- "Habe ich schon / Kein Interesse" on other members' rows: verify against the API (only own row,
  maybe placeholders).
- English in the German UI: toolbar "now / 50s / 4m", Vorschau "(11 items)"; FFLogs "1 Kills /
  1 Wipes" (singular/plural); Farm "Hat er schon" (gendered).
- Command palette: Freigaben, Einstellungen, Was ist neu not visible; verify missing or cut off.
- Sharing page intro is only true on first start.
- "Nach meinen Zeiten antworten" disabled without saying why.
- Settings search leaves non-row content and empty headings visible; no "nothing found".
- Log: German UI strings inside English log lines; saddlebag/armoire lines repeat every 5 minutes.

## B. ArsenalUI (new prompt, replaces/extends `prompts/arsenalui-gaps-2-0.md`)

Layout and behaviour: common centre line and row height; spacing scale; toolbar groups and
right-aligned group; hand cursor rule; link component with icon (external, help); "##" honoured in
all titles; scrollbar respects the bevel and stops before the resize corner; horizontal scrollbar
when content is wider; max text width for paragraphs; progress bar with value on the same line
(width for "100 %" reserved); settings rows ("?" after the label, child rows keep the control
column, wide controls never clip the "?", search hides empty sections and non-matching blocks,
"nothing found" state); date picker in German format; title style that does not upper-case file
names; "more" menu optional per window.

Components: themed tooltip; themed context menu (also for the window menu); nav rail groups (and
their folded look); window icon instead of the diamond; unfold chevron instead of the play
triangle; command palette veil (dark, under the palette, only over the window) and shortcuts in the
list; log view (newest first option, line selection with Ctrl+C, wrap, coloured levels, clear with
confirm, hint text in search); legend component (non-interactive); item/set picker with search and
filter; wrapping block layout for filter bars; calendar that fills the width; mit timeline with a
vertical orientation, phase bands and non-overlapping labels; launcher (lock state, standard menu,
hide hint, settings block); dialog button pair (primary + secondary). Open: base font size.

## C. Plugin, per page (after the ArsenalUI release)

- Toolbar: order switch, push, last push right; short switch label. Folded bar empty.
- Title bar / rail: gear for Einstellungen in the title bar; wrench only in the main window; Log
  only in the title bar; Problem melden also in the rail; rail groups.
- Overview: spacing, globe on the web link, status dots on inventory/checklist lines, drop what the
  toolbar already shows.
- Gear vs BiS: one view switch (list / shopping list / grid) instead of two checkboxes; block filter
  bar; list view lighter (materia); progress value beside the bar; symbol legend; one count format.
- Kaufberater: block filter bar; aligned "Dein Set" grid; consistent key/value rows; resolve the
  "jetzt" vs missing material contradiction; "Mein Layout" with the item picker; save as primary.
- Vorschau: job icons, German counts.
- Review: confirm dialog instead of the full-page step (none for "Wieder fragen"); explanation
  first, then actions, suggested action marked; callouts instead of three colours; no duplicate
  facts; plain words instead of "Zeile"; job icon; "Ausrüstung zeigen" on set-aside cards.
- Goals: one look for all tabs; actions as aligned buttons (arm-confirm without layout shift);
  share state visible on the card; readable "Was noch fehlt"; quiet hint; smaller "Erledigte
  entfernen".
- Relics: legend in a frame, not interactive; compact finished rows; count larger, percent beside
  the bar; even row rhythm.
- Teams: header separated from the tabs, no duplicates; Termine with segmented answers and trimmed
  rows; calendar large; Zeiten poll buttons and reasons; Aufstellung role and job icons (community
  job icon set), primary action moved; Mit-Plan two orientations and readable phases; Inhalte
  without bracket tags, with drop icons; team goals as a table; Farm per the concept below; FFLogs
  compact rows; Abwesenheit buttons, feedback at the form, German dates.
- Sharing: "?" for descriptions; switches at the right edge; save model decided; no page title.
- Settings: rows per the ArsenalUI row rules; button attached to the collection row; text fields
  like the other rows; slider values; German quotes; one place for Teams-Begleiter.
- What's new: button right, text width limit, section icons, no repeated version.
- Report window: counter for the minimum length, topic-specific label, readable "Mitgesendet" behind
  "?", contact line with Discord link, one name for window and button.
- BiS overlay in ArsenalUI style; quantity dialog with the button pair; image window fit-to-window.

## D. Decisions for the operator

1. Hand cursor on everything clickable (agent: yes).
2. "?" after the label text (agent: yes).
3. Font size: one base size for all pages, raised in ArsenalUI if needed (agent: yes).
4. Sharing page as rail page applies at once; save button only in the first-start step (agent: yes).
5. Farm concept (summary per member, collapsed, "by boss" view) and FFLogs compact rows.
6. Mit-Plan orientation as a setting (operator wanted both).
7. Termine answers as segmented control (agent: yes).
8. Numbers in monospace or in the body font.
9. Rail groups: which pages in which group.
10. Release: ship 2.0 only after B and C (agent), or ship 2.0 now and do this as 2.1.

## Suggested order

1. **A: real bugs**, now, in this repo, small and independent of ArsenalUI.
2. **B: ArsenalUI prompt**, written now, handed over by the operator; ArsenalUI ships 1.2.0.
3. **C: page work** on ArsenalUI 1.2.0, page by page in rail order, each page built, checked in
   game by the operator, then the next. Teams last and in parts (it is the largest).
4. In-game check of everything, frame measurement, help screenshots, release.

## Late addition: Overview "Zu tun" card (operator)

- The card is good, but its entries do not look clickable (they open the page), and it is unclear
  what happens with several entries.
- Agent (verified in `OverviewPage.cs`): up to four entries stack as list rows: Abgleich (decisions
  waiting), Teams (open items), Freigaben (consent not asked yet), Was ist neu (unseen notes). Each
  row opens its page. Plan: rows with a chevron at the right, hover highlight, hand cursor, the count
  as a badge; empty card hidden or a quiet "Nichts zu tun". ArsenalUI `ListItem` needs the clickable
  look (chevron, hover, hand); belongs to root cause 3.

## Operator decisions (2026-12-19)

1. Hand cursor on everything clickable: yes.
2. "?" directly after the label text: yes.
3. One font size for all pages, set in the ArsenalUI theme, and a little larger than today: yes.
4. Sharing: save button only on the first start; afterwards every switch saves at once.
5. Farm: show only what matters, finished parts behind an accordion; FFLogs compact rows; the other
   proposals as suggested.
6. Mit-Plan: both orientations, chosen in Settings (needs the ArsenalUI timeline extended).
7. Termine answers as a segmented control: yes.
8. Numbers font: see agent recommendation below (operator asked).
9. Navigation rail: "Übersicht" on its own without a group heading; then group "Charakter"
   (Ausrüstung, Abgleich, Ziele, Relikte), group "Gruppe" (Teams, Freigaben), group "Plugin"
   (Einstellungen, Was ist neu, Problem melden). Log only in the title bar.
10. Release: 2.0 ships only when the whole UI is finished and right. No interim version, no new
    features; it stays a pure redesign.

Agent recommendation for 8: monospace digits all have the same width, so numbers in a column line
up and a changing value does not jitter. Use it for numbers that stand as a value (progress
percent, "6/11", counts in tables and rows, log times); use the body font for numbers inside a
sentence. One rule, set in ArsenalUI as a "value" text style, so it is the same everywhere.

## Step A done (2026-12-19, branch fix/2-0-review-bugs)

- Fixed: "##" in section titles (BiS needs, advisor stock, team contents); "= Ja" (the "●" glyph is
  not in the font, removed from the RSVP and poll buttons and the sourcing bullet); the goal cost
  clipped at the card edge (it was 0/20000 all along, cut to "0/200"; the group beside the icon now
  sets its item width); "(11 items)", "1 Kills / 1 Wipes", "Hat er schon"; "Nach meinen Zeiten
  antworten" explains why it is greyed; background syncs log their outcome in English; saddlebag and
  armoire notes once per state change.
- Done with it (operator decisions): toolbar shows the localized "Letzte Übertragung vor ..."; folded
  bar empty; Sharing applies at once after the first question, "Speichern" only on the first start,
  the "close without saving" sentence removed.
- Not a bug: "Habe ich schon / Kein Interesse" on other members' rows is shown to whoever may manage
  team goals (`TeamGoalRules.MayAnswer`); the operator leads the team.
- ArsenalUI, not the plugin (in the 1.2.0 prompt): the command palette shows at most ten rows
  (`MaxPaletteRows`), the rest only through typing (B15); settings search cannot hide non-row blocks
  or empty sections (C23).

## Step C without ArsenalUI: shell part (branch feat/2-0-review-shell)

- Title bar: gear for Einstellungen, clipboard for the log; the log has no rail entry any more; "Problem
  melden" also as the last rail entry; the developer wrench only on the main window.
- Toolbar order: main switch, "Jetzt übertragen", then the state (right edge waits for ArsenalUI B17).
- Overview: no repeat of the toolbar (last push and push button gone from the page); inventory and
  checklist each with a status dot and their time.
- Settings: "Teams-Begleiter" only on the Teams tab; "Charaktere" as a heading; the risk switch as a normal
  row; German quotes „...“ and plainer labels ("Besitz (Inventar) übertragen", "Wöchentliche Checkliste
  übertragen", "BiS-Info im Gegenstands-Tooltip anzeigen").
- What's new: intro sentence gone, the button says "Alle Änderungen auf GitHub".
- Report window: titled "Problem melden" like its button; the intro behind the "?" at the topic; the text
  field's label follows the topic; "Noch 7 Zeichen" / "Es fehlt noch ein Betreff" before sending instead
  of a late message; "Mitgesendet" as a short line with every value in the "?"; the direct contact says it
  is the developer in game.
- Quantity dialog: "Abbrechen" as a quiet button beside "Hinzufügen". Image window: opens fitted to the
  picture (at most 80 % of the screen), the picture centred, at most twice its own size.
- For ArsenalUI (addendum `prompts/arsenalui-1-2-0-addendum.md`): WhatsNew folding older notes itself, a
  rail state with no entry lit and action entries, the account panel's "Trennen".

## Done in feat/2-0-review-pages-gear (2026-12-19)

- Gear vs BiS: one view switch "Slot-Liste / Einkaufsliste / Raster" with a "?" naming the three views,
  stored as `BisView` (config version 5 migrates the two checkboxes; the old fields are read once and no
  longer written). Materia of a piece not worn yet moved into the line's hover; a materia difference on
  the worn piece is one line with sockets (names on hover).
- One count form on both pages: have/need "1 von 3" (have capped at the need, `GearCounts.Of`), held
  "3 vorhanden", wanted "3 nötig"; "x3", "1×", "3/1" and "(0/1)" are gone from these pages.
- "Mit BiS vergleichen" and "Neu berechnen" are both "Aktualisieren", right of the first switch, with a
  hover saying what is reloaded.
- Kaufberater: tomestones and weekly cap as key/value rows; a step reads "Material fehlt" instead of
  "jetzt" while a material it consumes is missing (`AdvisorReadiness` in the core, tested); "Layout
  speichern" enabled while no layout is saved yet; "Dein Set" grid with four columns per side so names
  line up; legend text names the symbols instead of theme-dependent colours; set picker numbered from one
  like the BiS page.
- Vorschau: job icon per row, numbered from one.
- Long texts behind a "?": unmatched set, job without BiS list, open slots without cost, no plan, no
  layout, no step.
- Waiting for ArsenalUI 1.2.0 (not built here): block filter bar, picker for "Mein Layout", legend
  component, progress value beside the bar, value text style, centre line and spacing.

## Done in feat/2-0-review-pages-a (2026-12-19, on ArsenalUI 1.1.0)

Content, text, structure and logic only; spacing, centre line, hand cursor, link icons, legend frame and
the progress value beside the bar are left to ArsenalUI 1.2.0.

- Review: the full-page confirm step is a modal `ConfirmDialog` naming the action and the set ("Set
  endgültig löschen?", "Nicht mehr vom Plugin verwalten?", "Sets zuordnen?", "Zuordnungen übernehmen?"),
  the danger button only for a delete; "Beiseitelegen" and "Wieder fragen" go out without asking. Cards:
  job badge and name first, one callout (question card: the server's answer; set card: verdict as title,
  advice as text), then the actions (filled where the answer is clear: a vouched-for link or new set, the
  advisor's verb, so a delete for an exact copy), then the evidence. "Warum gefragt" behind a "?". Counts
  show only non-zero parts; the head drops the name where the advice names the set and the whole line
  over an exact copy. Plain colours instead of yellow/green text; pin badge neutral. "Zeile" gone from
  every review text, "Neu lesen" is "Aktualisieren", "Webseite" everywhere. "Ausrüstung zeigen" on
  set-aside cards. Header: one neutral "n Entscheidungen" badge, only while something waits.
- Goals: open, still missing and done goals as cards; "Teilen" and "Ziel entfernen" as tonal buttons in
  one row at the bottom of the card; "Geteilt mit: ..." / "Nicht geteilt" on the card; "Gebraucht für:
  ..." as body text; every open goal shows a state line ("Noch nicht gelernt", "Noch nicht im Besitz",
  "Im Besitz: x von y"), an item to learn says "Zum Lernen" or "Zum Sammeln"; "Erledigte entfernen" tonal
  under the list, only for two or more (or where the card's own remove is not offered); the source note
  behind a "?"; the missing badge under a cost row instead of beside it (it ran off the card).
- Relics: finished jobs fold under "n Jobs fertig" (a tree node, closed) below the open ones, the "fertig"
  badge gone; "4 von 21 Jobs fertig" is the progress meter's label (body size, on the bar's existing
  line); intro and click hint behind a "?" after the legend. Groups still start folded.

## Done in feat/2-0-review-pages-teams (2026-12-19)

Teams only, content and structure on ArsenalUI 1.1.0; nothing that 1.2.0 brings (spacing, centre line,
hand cursor, link icons, legend, calendar size, timeline, scrollbars) was built by hand.

- Header: the written-out missing roles under the picker are gone (the picker entry says it once; no clock
  badge); a tab's "Gespeichert." stands beside what it answered. Separation from the tabs waits for 1.2.0.
- Kalender: no second refresh and website link; the header's link opens the website calendar at the
  picked day. The day's dates use the same answer choice and counts as Termine.
- Termine: answers as one segmented control per date, none chosen without an answer, past dates show their
  answer as text; one line per date; counts without zero parts (`CountsText.Answers`), the full breakdown
  on hover; one website link per event instead of per row.
- Zeiten: poll answers are buttons (filled = own answer, a click on it takes it back); counts like Termine;
  "Heute nicht" under the heading "Heute Abend" with a "?"; the core at the start without zero parts
  (`CountsText.AtStart`); "Noch ohne Zeiten: 5 von 5 Mitgliedern" / "Noch hat niemand Zeiten eingetragen.";
  deleting an own absence is a button with a confirmation.
- Aufstellung: role icons (the role slots' symbols and colours) in front of Tank/Heiler/DPS; jobs and "Fehlt
  im Stamm" as job icons; "3 im Stamm · Ziel 2"; the next open date as a card with its open positions inside;
  the position column hidden while nobody has one; the invitation link below the table, quiet.
- Inhalte: no bracket tags, no "[1]"; notes are buttons that unfold their text; drops with item icons where
  the server sends an item id (upgrade materials; slot drops have none). Mit plan: "Mana Burst · Raidwide".
- Ziele: participants as a table (character, state, progress, answer) with equal answer buttons (the shared
  `TeamGoalParts.DrawAnswers` now draws every answer as a tonal button, also on the goals page); shared items
  that are already an open team goal are not repeated; shared wants as a table too.
- Farm: per member and set a folded section with "5 fehlen · 6 nur anlegen" (`CountsText.Farm`); unfolded
  only the missing pieces (Gear vs BiS cross, source as small text, steps in theme colours, every way in the
  library's sourcing steps on hover), pieces to put on and pieces on BiS as one line each; view "Nach Boss"
  from the loaded routes; job named once, no stray "·", sentences uppercase, fights in the link colour, the
  colour legend in words removed (the 1.2.0 legend component can bring a symbol legend back).
- FFLogs: one table row per report with date, kills (green), wipes (red), a marker per fight (tick killed,
  cross only wiped, counts on hover) and an FFLogs button. The guild name is not in the API data: the
  connection label stays "Guild #…" until the server sends a name.
- Abwesenheit: table with "Bearbeiten" / "Löschen" buttons (delete confirms), "Gilt nur für <Team>." with a
  "?" on absences for all teams, the note beside the dates in the form, "Gespeichert." beside the button.

## ArsenalUI 1.2.0: shell part (branch feat/2-0-arsenalui-1-2-0, lead)

- Pin raised to ArsenalUI 1.2.0 (source compatible, nothing broke).
- `ui.WindowIcon` = the plugin icon; rail groups via `NavItem.Group` (Übersicht ungrouped; Charakter:
  Ausrüstung, Abgleich, Ziele, Relikte; Gruppe: Teams, Freigaben; Plugin: Einstellungen, Was ist neu,
  Problem melden); toolbar state in `ar.AlignEnd`.
- Overview: "Zu tun" as `ListEntry { Opens }`; "Webapp öffnen" as `ar.Link(External)`.
- Settings: `SettingRow(label, null, help)` (help after the name); collection resync and connection test as
  `SettingAction`; URL fields as rows; `ar.LauncherSettings` (show, lock, reset) replaces the own switch;
  non-row content registered with `SettingsBlock` or hidden while `IsSearchingSettings`.
- Log: `LogViewOptions { NewestFirst, Wrap, AllowClear }`; the own copy/clear buttons removed (the view has
  copy, selection with Ctrl+C and clear).
- Launcher: `Locked` saved; plugin menu entries "Jetzt übertragen" and "Einstellungen" with icons.
- Small windows: `DialogButtons` in the quantity dialog; `ShowWindowMenu = false` on the quantity, report and
  image windows; `KeepTitleCase` on the image window; Discord and "Alle Änderungen auf GitHub" as links.
- Still open (addendum, not in 1.2.0): WhatsNew folding older notes itself, a rail state with no entry lit,
  `AccountConnect`'s "Trennen" as a confirmed button.

## Done in feat/2-0-ui12-gear (2026-12-20, on ArsenalUI 1.2.0)

- Filter bars as `Flow`/`FlowBlock`: Gear vs BiS "Sets" (switch, refresh, spinner), "Ansicht" (view switch with
  its "?"), "Filter" (list only); Kaufberater "Set", "Ansicht" (switch, refresh), "Reihenfolge" (recommendation
  only). Block widths are fixed numbers sized for the German texts (they only decide the wrap).
- Kaufberater set and every "Mein Layout" slot as `Picker`: item or job icon, second line (iLvl, source,
  empfohlen/BiS; for a set "6 von 11 Slots passen"), sources as category chips when a slot has two or more. The
  slot icon before the field is gone (the field shows it); the hover and the item menu sit on the field. A slot
  without a choice shows an empty field instead of the first option.
- Set progress: `ProgressBar` at one width ("100 %" reserved), then "6 von 11 Slots passen" as `RowText`; air
  between bar and grid (`Space(Section)`).
- `GearMarks.Line` is the library's `StateLine` (tick, clock, half diamond, cross, outlined diamond; text in body
  colour); owned keeps its own icon, now a filled square. The overlay keeps its one-line icons (it sizes itself).
  This also changes the Teams farm lines, which use the same helper.
- Kaufberater grid legend as `Legend` with the same marks (tick, square, clock, outlined diamond); key removed:
  `AdvisorLegend`.
- Material rows ("Noch nötig" on both pages) as `ListItem`: text centred on the icon, have/need on the right in
  the figure face; the state stays on the hover.
- Craft source links via `Link(..., LinkKind.External)`, "Quelle:" as `RowText`; callouts without the filler
  title; meld "Weicht ab" as `BadgeState.Partly`; materia "Fehlt/Falsch" as state lines.
- Workarounds removed (R-24): the `PushID` around sections ("##" honoured now), the manual hand cursor on grid
  tiles and links. Kept: the tooltip width floor (text in a self-sizing tooltip wraps at the width it has).
- Not done: `GearSlots`/`GearCompare` for the grids (no materia, goal mark, owned state or own hover);
  `SourceStep.Done/Unavailable/Counts` (built in `SourcingView`, not here); vertical centring of the slot rows,
  steps and grid cells beside their icons (no 1.2.0 component for a state line beside a taller icon).

## Done in feat/2-0-ui12-a (2026-12-20, on ArsenalUI 1.2.0)

Review, Goals and Relics only; the workarounds these pages named for 1.2.0 items are gone (R-24).

- Review: the confirm dialog's button greys while a call runs or the rate-limit wait holds
  (`confirmEnabled`). "Ausrüstung zeigen" is the library's `GearCompare` (both sets side by side: same,
  other materia, different, one side empty), with one muted line naming left and right; the hand-made tile
  grid and "Gezeigtes Set wechseln" are gone. "Auf der Webseite öffnen" is `Link(External)` with the address
  on hover, the set's name `RowText` so name, link and "?" share a centre line; notices without the filler
  title "Gearset-Abgleich"; "3 von 8" a `Value`; the hand-made adoption warning a warning callout; "keeps its
  pin / share" as `StateLine`s; the look controls on their own row with the section step above.
- Goals: item names and "Auf der Webseite öffnen" are `Link(External)` (no hand-made cursor); "Ziel
  entfernen" an `ArmButton` greyed (not hidden) while a change is sent; a goal of several a `ProgressBar`
  with "3 von 10"; "fehlen 200" a `Value` in the waiting colour instead of a clock badge; "Erledigte
  entfernen" greys its confirm while sending; notices without the filler title.
- Relics: a `SegmentedControl` "Alle / Nur offene" and the `Legend` (held, ticked, missing; quiet frame,
  never reacts) on one row with the "?"; per group "n von m Jobs fertig" as `RowText`, then a `ProgressBar`
  with the percent beside it ("100 %" reserved), label column as wide as the widest count; the next stage as
  "Nächste Stufe:" plus a `Link` on one line, so open and finished rows are equally tall; stage size the
  library's 26 (numbers 10 to 20 were cramped); no own gaps between groups.
- For ArsenalUI (not bridged here): `GearCompare` rows show hover and the hand although the page does
  nothing on a click, show no full name for a shortened one, and always draw the off hand (empty on both
  sides for a job without one); `JobBadge` and `StageTrack` do not take the row's centre line, so beside
  `RowText` or a `Link` they sit a few pixels high; the legend's held and missing marks are diamonds, the
  stage track draws circles; by its code `HelpMarker` after a control sits at the row's top (check in game).

## Done in feat/2-0-ui12-teams (2026-12-20, on ArsenalUI 1.2.0)

- Header: a section step between the team block and the tabs; "Auf der Webseite öffnen" (external) and "Hilfe"
  (help) as library links at the right edge; refresh with an icon. Every website link on every tab is `ar.Link`.
- Kalender: month and day list in a flow (side by side from about 1300 px, else stacked); team colours from
  `ar.SeriesColor`; one `ar.Legend` with the team dots and the attendance marks (tick, clock, cross) that the
  day's events now carry as icon-only markers; `ar.SetCalendarMonth` replaces the new-id trick. No range set:
  the poll's window is the server's and a fixed range would hide dates it sends.
- Termine: a row starts with the date (as tall as the controls), then the attendance marker and "Abwesend";
  counts and past answers as `ar.RowText`; "Wer ist dabei" with a chevron.
- Mit-Plan: `MitTimelineOptions { Vertical, Phases }`, one timeline per phase as before (the server counts each
  phase from its own start, checked in the importer), the phase name on its band, a "Vor dem Pull" band where a
  use lies before 0; `MechanicKind` per mechanic with a swatch legend, the "· Raidwide" suffix gone; plan, job,
  phases and mechanics as flow blocks, "Alle Jobs" the job list's first entry; the tab's own website link gone
  (the header's opens the plan). Orientation in `PluginConfig.TeamsMitVertical` (default off = horizontal); the
  settings row is the lead's: switch row `TeamsMitVertical` / `TeamsMitVerticalHint`.
- Farm: `ar.Legend` with cross, clock and tick, the lines drawn with `ar.StateLine` in the same marks; the ways
  in the rich tooltip without the width dummy; `SourceStep.Done` for a held coffer or base, `Unavailable` for a
  retired way, `Counts` for every counted cost (the tick only once all are covered, `SourcingRules.AllCovered`).
- FFLogs: the connection and the report as links (the report as a link icon in its cell).
- Ziele: the item name and the source as library links; "Menge ändern" and "Als Teamziel festlegen" with icons;
  `ArmButton(label, enabled, ...)` for "Habe ich schon".
- Aufstellung: invitation numbers as flow blocks, buttons with icons, the website link under the open positions;
  role rows share the text's top line.
- Zeiten: links, `RowText` for text before controls, delete with an icon. No `AvailabilityGrid`: the plugin
  shows no grid (the own times are text); a read-only grid of the own week or the team's counts would be a new
  view, left for the operator to ask for.
- Abwesenheit: the dates in the grid (a date field fills its cell), the note under them up to 480 px, hours as
  flow blocks, "Gespeichert." as `RowText`, add/save with icons.
- Not done, nothing to build: tabs wrapping (library), the segmented control's height (library). `ar.Value` had
  no place: every number on these tabs stands in a sentence, a marker or a table cell.

# Review round 2 (2026-12-20, on ArsenalUI 1.2.0)

## Overview and toolbar

- The status dot before "Letzte Übertragung vor 9 Std." (toolbar) and before the inventory/checklist times
  (overview) is not on the text's centre line. ArsenalUI: `StatusDot` and `TimeAgo` use the text line height,
  not the 1.2.0 row height (addendum).
- "Zu tun": the chevron on the right is too small and too far from the row's text; it gets lost. ArsenalUI
  `ListItem` (addendum).
- "Jetzt übertragen" too close to the main switch; the sync buttons too close to their dot. Plugin: done with
  `ar.GroupGap()`.
- "Webapp öffnen" with its icon: good.

## Gear

- View switch "Slot-Liste / Einkaufsliste / Raster": much better; the "?" after it is not centred
  (ArsenalUI addendum 13). Filter wrapping: good. Slot list, shopping list, grid: good, spacing fine now.
- Kaufberater: legend much better; "Mein Layout" with the picker much better.
- Picker chip "augmented_crafted" untranslated: plugin, fixed ("Handwerk+" / "Crafted+", also for the raw
  xivgear "AugCrafted").
- Agent: the Kaufberater intro sentence moved behind a "?" next to "Aktualisieren".
- Vorschau: fine.

### Seen by the agent on the same screenshots

- "Noch nötig" counts "1 von 1" are in the figure face as a whole, so "von" stands in monospace with wide
  gaps ("0 von 4"); a value style for the numbers only would read better (ArsenalUI or a count component).
- Kaufberater filter bar: "Reihenfolge" wraps to its own line on a wide window because the block widths are
  guesses (ArsenalUI addendum 4, FlowBlock sizing).

Note: from here on round 2 is only recorded (operator, 2026-12-20); nothing is built until the round is
through, and ArsenalUI points are discussed with the operator before they go into a prompt. (The gear fixes
above were already built before this was said.)

## Review (round 2)

- Much better: the "Kopie von Piktomant" callout marks what matters, no need to read everything. Set aside
  works. Nothing more from the operator.

### Agent

- Header: the job badge says "Piktomant" and the set name right after it is "Piktomant" too: reads doubled
  whenever a set is named after its job (common). Job icon only, or the abbreviation, in the badge.
- The two cards order differently: the open card has the actions, then "Ausrüstung zeigen"; the set-aside
  card has "Ausrüstung zeigen", then the actions.
- The set-aside card says "Sieht zu 100% aus wie ... 11 gleich" as plain text, the open card the same fact
  as the "Kopie von ..." callout: one form for both.
- For an exact copy shared with a team (cannot be deleted) neither button is marked as the suggested one;
  "Nicht vom Plugin verwalten" is the sensible default.
- Comparison: "Nebenhand: leer / leer" for a job without an off hand (ArsenalUI addendum 10).

## Goals (round 2)

- The count "0/20000" sits too far right again (on the card's edge), on open goals and on "Was noch fehlt".
- "Geteilt mit: ..." looks good; links good; done goals fine.

### Agent

- The count is in the old form "0/20000" with a clock, while the line below says "fehlen 20.000" and the rest
  of the plugin says "0 von 20.000": one form. It comes from `ar.Ingredient` (right-aligned on the item width,
  hence the edge).
- "fehlen 20.000" starts with the verb, lowercase, in the figure face: "20.000 fehlen" in body text with the
  number as a value reads better.
- "Teilen" and "Ziel entfernen" differ a lot in width (the arm button reserves its second text's width).

## Relics (round 2)

- "Fertige Jobs" folded below the open ones: good. Operator: drop the "Alle / Nur offene" filter, the folded
  "Fertige Jobs" already does the job and the filter only adds clicks.
- The "?" after the legend is not centred (ArsenalUI addendum 13).
- Percent beside the bar: good. Horizontal and vertical scrollbars: good, nothing covered any more.

### Agent

- "Fertige Jobs" is a tree node with a small triangle and the count far right, while the groups are sections
  with a large chevron: two fold styles on one page; the far-right count gets lost like the overview chevron.
- Legend vs stage track: the legend shows diamonds, the stages circles (ArsenalUI addendum 12).

## Teams (round 2)

### Operator

- Termine: the segmented Ja / Vielleicht / Nein and the expandable "Besetzung": great, keep.
- Termine: the state marks after date and time ("✓", "✗ Abwesend") have no fixed column, so they wander with
  the text width; they need a fixed position so they line up.
- Kalender: size much better, but on the black background it sinks in; give it a background (card or similar)
  so it reads.
- Kalender day list: the "Ja 5" carries a tooltip but nothing shows it can be hovered.
- Zeiten: poll answers Ja / Vielleicht / Nein as the same three-part segmented control as everywhere
  (rule: every yes/maybe/no choice is that control). "Heute Abend" stays buttons (different actions).
- Zeiten: the tooltip on the greyed "Nach meinen Zeiten antworten" is good. Its text ("Deine Zeiten sagen zu
  den offenen Terminen nichts ...") sounds like a machine; texts must speak to the player naturally (rule).
- Aufstellung: "Einladungslink erstellen" needs a tooltip saying what it does / what it is for. The dialog is
  good. "Dauerhaft gültig" is not offered; verified: on purpose. The server allows 1 to 30 days, and an out-of-range
  use count would mean unlimited uses, so the plugin always sends both numbers clamped (`InviteRequest.Link`).
- Mit-Plan: make top to bottom the default (like the website); left to right only on request (flip the
  default of the setting).
- Mit-Plan: P1 and P2 are hard to tell apart, there is almost no visible boundary between the phases.
- Mit-Plan: otherwise much better, legend good.
- Inhalte: better. Drops: standard icons for every drop kind (earrings, ring, mount horn, orchestrion roll ...),
  not only for the items with an id. Note below or beside its button: undecided. Resource buttons that open a
  website should carry the external-link icon.
- Ziele (team): fine. "Menge ändern" dialog: its default size cuts the content (buttons not visible); a dialog
  must open large enough for everything.
- Farm: by member and by boss still look flat (text only); room to present it better.
- FFLogs: great, the important things are there.
- Abwesenheit: spacing in the form is not right (around "Abwesenheit eintragen" and above it); the list with
  "Bearbeiten" / "Löschen" buttons is good.

### Agent

- Termine: an absent date shows two crosses: the state mark "✗" and the badge "✗ Abwesend"; one is enough.
- Termine/Aufstellung: "(player) abwesend / abgesagt" is a small caption set high after the name (same
  centre-line issue as everywhere).
- Zeiten vs Abwesenheit tab: "Löschen" is a full button with an icon on Zeiten and a small compact button on
  the Abwesenheit tab: one size.
- Team goals: progress reads "0 / 20.000 Kosmo-Kohle" while the rest of the plugin says "0 von 20.000": one
  form. "Menge ändern" is indented further than the lines around it.
- Aufstellung table: job icons sit at the top of their cells, text centred (ArsenalUI table cells).
- Farm by member: the summary ("1 fehlt", "BiS komplett") is tiny at the far right of the heading (like the
  overview chevron and the relic count). Ideas against the flat look: per member the job icon and a progress
  bar "x von 11 auf BiS" like the set bars; missing slots with their item icons; by boss: the boss as a heading
  with the dropped slot icons and the members as job icons.
- FFLogs: "Guild #140823" needs the guild name from the server (server, not the plugin).
- Abwesenheit: the button follows the radio row without the section step.

## Cross-cutting rules confirmed in round 2

- Yes / maybe / no choices are always the three-part segmented control.
- Texts speak to the player like a person, not like a machine; go through the hint and reason texts.
- Anything that opens a website (link or button) shows the external-link icon.
- A dialog opens large enough to show everything.
- Counts in one form ("x von y").

## Sharing (round 2)

- Operator: the descriptions were to go behind a "?"; still inline. Otherwise little to say.
- Agent: the page still uses ArsenalUI's `ConsentPanel`, which always prints the description under the name.
  For the rail page (not the first question) plain setting rows with `SettingRow(label, null, help)` and a
  switch fit the "?" rule and line up with the settings page; the first question may keep the panel, or the
  panel gets a help mode in ArsenalUI (to discuss). "3 von 3 geteilt" says little.

## Settings (round 2)

- Teams tab: fine.
- Übertragung and Anzeige: the switches of child rows ("Gehilfen einbeziehen", "Anzeige", the launcher's
  "Position sperren", "Position") are not in the same column as the others; it looks half right.
  "Position zurücksetzen" must start at the same left edge as the switches above it.
- "Sammlung neu abgleichen" on its row: good, but needs more space between the switch and the button.
- Font sizes and spacing: much better.
- Verbindung: not right yet, but the account panel is changing in ArsenalUI 1.3 anyway (operator). The
  API-Basis-URL field far right next to a short label looks detached, the row feels empty.

### Agent

- Child rows: in 1.2.0 `DependsOn(..., indent: true)` still moves the control left by the indent and shortens
  the rule at the right, although the 1.2.0 report says the control stays in the parent's column (C22). That
  is the visible misalignment; ArsenalUI, also inside its own `LauncherSettings`.
- `SettingAction` gap after the control is the small unit; a group gap would match the toolbar.
- The launcher rows come in ArsenalUI's own words: "Launcher-Symbol", "Position sperren", "Position"; the
  plugin called it "Starter-Symbol" so far, and "Launcher" is English in a German UI. ArsenalUI's German text
  (or a way for the plugin to name it).
- URL field: a text setting could start its field right after the name (or take the whole control column
  plus the gap), so a short name and a long address do not sit far apart; for ArsenalUI's text setting row.
- Mit-plan orientation row is there; its default flips to top to bottom (Teams decision above).

## What's new (round 2)

- Not reviewed: an ArsenalUI update for it is coming (operator).

## Report window (round 2)

- "Discord öffnen" hangs too far right, detached from "Lieber direkt mit dem Entwickler? Im Spiel: ...". The
  contact line keeps its small size (operator: deliberately not more prominent).
- The window should open as large as its content needs, so no scrollbar is necessary (same rule as the
  quantity dialog).

### Agent

- Put "Discord öffnen" on its own line under the contact line, left-aligned, instead of after it on the
  same line.
- Fit-to-content size for small windows: a window option in ArsenalUI (auto-size to content within limits)
  would serve the quantity dialog, the report window and others; to discuss.

## Log (round 2)

- Very good; "Auswahl kopieren" appearing only with a selection is good. Nothing to change (operator).

### Agent

- "Leeren" is a red button stretched to fill the rest of the row: very heavy for a rarely used action (it asks
  twice anyway); a normal-width button would do (ArsenalUI log view).
- Developer lines at info level ("weekopen2: RaidFinder window suppressed.", "f1=False f2=False ...") belong at
  debug level; info should read for a player.

## BiS overlay and launcher (round 2)

- Overlay above the game tooltip: better than before, but still does not quite fit the rest of the plugin
  (operator). The block inside the game's tooltip is fine (game style, decided).
- Launcher icon: fine as it is.

### Agent

- The overlay is drawn by the plugin as its own plain window in theme colours, without ArsenalUI's frame
  (traced corners, shadow, title style) that 1.2.0 gives tooltips, popovers and dialogs. Check whether
  ArsenalUI's overlay window (`ArsenalOverlay`) or its rich-tooltip frame can carry it; otherwise an ArsenalUI
  point.
- Counts in the overlay still in the old forms ("2/4", "1.641/825"): one form ("x von y").

---

# Evaluation of round 2 (agent, 2026-12-20)

## Overall

The jump from round 1 is large: the operator calls most pages good or much better (gear, review, log, FFLogs,
Termine, relics, settings fonts and spacing). What is left is mostly polish of three kinds: alignment on the
row's centre line (ArsenalUI), a few consistency rules (count form, link icons, yes/maybe/no control, human
texts), and two pages that still look flat (Farm, partly Inhalte).

## A. Plugin work (after the operator's go)

1. Cross-cutting: one count form "x von y" everywhere (team goals, overlay, ...); every link or button that
   opens a website with the external-link icon; every yes/maybe/no as the segmented control; go through all
   hint and reason texts so they speak like a person.
2. Review: job badge without the repeated job name; both cards in the same order and with the same form of
   the "copy" fact; suggested action for a shared exact copy.
3. Goals: "20.000 fehlen" in body text with the number as value; button widths of "Teilen" / "Ziel entfernen".
4. Relics: drop the "Alle / Nur offene" filter.
5. Teams: fixed column and a single mark for the date state; calendar on a card; hover affordance for the day
   counts; poll answers as segmented control; tooltip for "Einladungslink erstellen"; mit plan top to bottom by
   default; drop icons for every slot kind on Inhalte; external icon on resource buttons; one size for
   "Löschen"; spacing of the absence form; team goal count "von", "Menge ändern" indent; Farm richer (job icon,
   BiS progress bar, item icons; by boss with slot icons and member job icons).
6. Sharing: rail page as setting rows with the description behind "?".
7. Report window: "Discord öffnen" on its own line under the contact line.
8. Log: developer lines (weekopen2, f1..f4) at debug level.
9. BiS overlay: into ArsenalUI's frame if an existing component carries it; counts in one form.

## B. ArsenalUI points to discuss before a prompt

Addendum 1 to 19 (`prompts/arsenalui-1-2-0-addendum.md`) plus round 2:
20. Child setting rows keep the control in the parent's column (DependsOn indent bug, also in
    `LauncherSettings`).
21. `SettingAction` with a group gap after the control.
22. German launcher texts ("Starter-Symbol", not "Launcher-Symbol"), or a name the plugin sets.
23. Text setting rows: field starts closer to a short name / takes more width.
24. Window option "fit to content within limits" for small dialogs (quantity, report).
25. Log view: "Leeren" at normal width.
26. `ConsentPanel` with descriptions behind "?" (if the first question keeps the panel).
27. Calendar on a card/background of its own.
28. One fold style (TreeNode vs Section) and counts/chevrons that do not get lost at the far right.
29. Table cells centre icons vertically.
30. `Ingredient`: the count in "x von y" and inside the card's padding.
31. Mitigation timeline: a clearly visible phase boundary.
32. A frame for plugin overlays next to game UI (BiS overlay), if `ArsenalOverlay` does not fit.
Known from the operator: the account panel changes in ArsenalUI 1.3; What's new gets an update.

## C. Open questions for the operator

- Sharing: first question keeps the consent panel, or the same rows as the rail page?
- Inhalte: note text below its button or beside it?
- Which ArsenalUI points are needed for 2.0, which can wait (suggestion: centre line and settings alignment
  13, 17, 20; fit-to-content 24; count form 19/30; the rest later).

## Done in feat/2-0-round2-shell (lead, 2026-12-20, on ArsenalUI 1.2.0)

- Review: job badge icon only; set-aside card with the same callout, verbs, divider, evidence as an open card;
  `OrphanAdvisor` marks the release for a copy with a team share (test updated).
- Goals: "{0} fehlen" in body text (`RowText`); button widths stay (ArsenalUI's arm button reserves its second
  text).
- Relics: "Alle / Nur offene" removed with its keys.
- Sharing: setting rows with the description as help, on the first question too (save button stays there).
- Report window: "Discord öffnen" on its own line.
- Log: `ILog.Debug` (default no-op), `LogLevel.Debug` in the buffer and the page filter, Dalamud debug only
  at verbose; the weekly refresh internals moved there.
- Counts: goal tooltip hints and "Zuordnungen übernehmen" in "x von y".

## Done in fix/2-0-human-texts (lead, 2026-12-20)

- 35 hint, reason and error texts outside the Teams pages rewritten DE and EN so they speak to the player:
  no "Schlüssel", "gear:write", "Kennung", "ratenbegrenzt", "unpersönliche Spieldaten"; each says what is
  going on and what to do ("Verbinde dich in den Einstellungen neu", "Übertrag einmal dein Gear"). The Teams
  texts are done by the Teams agent in its round-2 branch.

## Done in feat/2-0-round2-teams (2026-12-20, on ArsenalUI 1.2.0)

- Termine: the state mark in a column of its own after the widest date and time (at least a full one), so the
  marks line up; an absent date shows "Abwesend" with its cross in that column instead of the bare mark (one
  cross). The day counts get a "?" after them with the breakdown (also on the counts), on Termine and in the
  calendar's day list. The "?" centre line is ArsenalUI item 13.
- Zeiten: each poll option's answer is the three-part `SegmentedControl` as on Termine, none chosen while
  unanswered, greyed while a write runs. The control cannot unchoose, so a quiet icon button (undo, "Antwort
  zurücknehmen" on hover) after it takes a given answer back (the poll takes an empty answer). "Heute Abend"
  stays two buttons. The reasons under "Nach meinen Zeiten antworten" and the "Laut deinen Zeiten" hints
  rewritten to read like a person.
- Aufstellung: "Einladungslink erstellen" has a hover (what the link does, uses and days limited). No
  "permanent" option, on purpose.
- Mit-Plan: `TeamsMitVertical` defaults to true; `RestoreDefaults` copies the fresh default, so it follows.
- Inhalte: every drop has an icon: the item's where the server names one, else the game's generic icon from
  the game data (`DropIconRules`, read through `IDataManager`): `ItemUICategory` rows 34 head, 35 body, 36
  legs, 37 hands, 38 feet, 40 necklace, 41 earrings, 42 bracelets, 43 ring, 11 shield, 63 for an upgrade
  material without an item (the category the game files the glazes under), 94 orchestrion roll, 81 minion, 86
  card, 61 anything else; `ItemSearchCategory` row 1 (main arm) for the weapon; `MainCommand` row 61 (mount
  guide) for a mount. Notes stay under their button, indented. Link, video, plan and file buttons carry the
  external-link icon (link buttons show the address on hover); image and note buttons do not.
- Ziele (team): the costs read "0 von 20.000 Kosmo-Kohle" through `CountsText.Of` (the `BisCountOf` key,
  numbers grouped in the reader's language, have capped at need), also on what members share. "Menge
  ändern" is a link with its icon, so it starts where the lines around it start.
- Farm by member: each set's section shows under its title, folded or not, the job icon, a bar "x von y auf
  BiS" (`ar.ProgressBar(share, value, widest)`, as wide as the Gear vs BiS bars) and the markers "1 fehlt",
  "2 nur anlegen" or "BiS komplett" (plus "Ersatz"); the section's far-right badge is gone. Each missing
  piece has its BiS item's icon (name on hover). By boss: the fight as heading, under it one icon per kind of
  piece somebody needs (rings share one), then each member with the job icon.
- Abwesenheit: `Space(Spacing.Item)` between the form's groups, `Space(Spacing.Section)` before the button;
  "Bearbeiten" and "Löschen" as full tonal buttons with icons (edit, trash) like "Löschen" on Zeiten.
- SourcingView: a counted cost reads "Item · 2 von 4" in the step's text, the step ticked once every count is
  covered; the library's own count column ("2/4") is no longer fed. Shows in the Gear hovers, the advisor,
  the BiS overlay and the farm's tooltip.
- Not done here: calendar background, centre lines, table cells, fold style, phase boundary, fit-to-content
  windows (ArsenalUI 1.3.0 list). If ArsenalUI ever writes "x von y" in `SourcingSteps`, the counts can go
  back to the library's column.

## Lead after the Teams merge (fix/2-0-sourcing-counts-library)

- Reverted the SourcingView change that wrote "2 von 4" into the step text and stopped feeding ArsenalUI's
  count column: that bypassed ArsenalUI (owner rule: no workarounds). The column shows "2/4" until ArsenalUI
  1.3.0 formats it (prompt item 33). The take-back button after the poll's segmented control stays for now;
  prompt item 34 asks ArsenalUI for a clearable segmented control.

# Review round 3 (2026-12-21, Teams and Review after the round-2 work)

- Termine: much better, nothing shifts any more. The absence tooltip ("Hier gilt deine Abwesenheit, deshalb
  steht dein Status auf Nein. Unter Zeiten kannst du sie löschen.") explains too much: short, for example
  "Du hast hier eine Abwesenheit eingetragen." The "?" height is ArsenalUI item 13.
- Mit-Plan: the mechanic names are English while the plugin is German. Agent (checked): the plan's mechanic
  rows carry one `label`, as typed on the website; only the cooldowns have `name_de`. So the plugin cannot pick
  a German name; a server point (a German label per mechanic, or a localized label), prompt for the website.
- Inhalte: looks untidy; the drop icons should stand in columns (a table), so "Hals" sits under "Reittier" one
  row up, whatever the length of "Ohrringe". Agent: the plugin can do this itself with ArsenalUI's table or
  fixed columns per drop slot (the widest label per column); no ArsenalUI change needed.
- Farm by boss: show at a glance who needs which piece: per dropped slot the members who need it (for loot
  decisions in the fight). If a component is missing, ask for it in ArsenalUI 1.3.0. Agent: a table "slot icon +
  name | members (job icon + name)" does it with the existing table; no new component needed.
- Farm by member: much better, little left (operator, agent agrees).
- Review: the text after the job badge is not on its centre line; expected from ArsenalUI 1.3.0 (item 11).

## Done in feat/2-0-round3-teams (lead)

- Absence hint: "Du hast hier eine Abwesenheit eingetragen." (EN "You have entered an absence for this date.")
- Inhalte: bosses as an ArsenalUI table, boss column plus one column per drop (icons in columns).
- Farm by boss: per fight a table "Teil | Braucht es", one row per slot in character-sheet order, the members
  with job icon and name (full "name · job" on hover).
- Local prerelease feed prepared: `../local-feed` and an untracked `nuget.config` (in `.git/info/exclude`);
  the pin moves to `[1.3.0-preview.N]` once the ArsenalUI session packs one. Before the 2.0 release: back to
  `[1.3.0]` from nuget.org and delete `nuget.config`.

## Round 3, later note (operator, 2026-12-20)

- Overview "Zu tun" > Teams: opens only the Teams page. Wanted: open the team where something waits and the tab
  where it waits. Data is there (`WaitingCounter.For(teamId)`: `Termine`, `Zeiten`, `Members`). Proposal: first
  team in the selector's order with something waiting; tab order Termine, then Zeiten, then Aufstellung (join
  requests are only counted there, answered on the website). Go given; done in feat/2-0-arsenalui-1-3-preview
  (`WaitingJump` in Core with tests, `TeamsPage.OpenWaiting`).
## Done in feat/2-0-ui13-teams (2026-12-20, on ArsenalUI 1.3.0-preview.1)

- Mit-Plan: one `MitigationTimeline` for all visible phases (`PhaseTimes`, `MitMechanic.Phase`,
  `MitAction.Phase` as the index among the visible phases, `MitPhase.Length` = last mechanic or effect + 10 s,
  at least 30; the last phase runs on to its last recast). The lists are cached per sheet and filter signature;
  the orientation is read per frame. The "Vor dem Pull" band is gone: with phase times the library reads every
  time inside a band from that band's start, so a pre-pull band would read "0:05" for -0:05 (`TeamsMitPrePull`
  removed). The guessed chip widths of the phase and filter blocks are gone (`FlowBlock` sizes itself).
- Zeiten: the poll answer uses the clearable `SegmentedControl` (`int?`); a click on the chosen answer sends
  the empty answer. The undo button and `TimesTakeBack` are gone. Termine keeps the `int` overload: the
  attendance write takes only yes, maybe or no (`AttendanceRequest.Status`), there is no empty answer.
- Kalender: nothing framed it, so nothing to remove. Its two unlabelled flow blocks each get an id scope: a flow
  block remembers its width by its label's id, and two empty labels shared one width.
- Abwesenheit: dates and note in one `Flow` (dates `DateField(..., 160f)`, note 360 wide), labels from the flow
  blocks; the hours flow has its own id scope (its labels are the dates').
- Inhalte (operator, via the lead): the bosses table's columns are weighted by measured width (boss name, widest
  drop per place incl. icon), the leftover space in an empty last column.
- Team goals: the folded "Erreicht und abgeschlossen" section shows its count as the library's badge.
- Checked, nothing to remove: tables (no manual centring left in Aufstellung, Ziele, Abwesenheit, FFLogs,
  Inhalte, Farm), Farm member sections (the summary under the title is the round-2 design, not a workaround),
  badge padding (none found). The resource tags on Inhalte keep `AlignTextToFramePadding`: the tag stands
  before its button, and the library centres only on a taller item before.
## Done in feat/2-0-ui13-gear (on ArsenalUI 1.3.0-preview.1)

- Filter bars: Gear vs BiS and the Kaufberater blocks without guessed widths (`FlowBlock(label)` sizes to its
  content); only the fields keep a width, as the field's own: BiS filter combo 220, Kaufberater set picker 320
  and order combo 220 (times the page's text size).
- Marks: `GearMarks` maps owned to `BadgeState.Owned` (box) and settled to `BadgeState.Best` (dash); every mark
  is now a library state, so `GearMarks.Line` is `StateLine` alone (the own owned icon and `GearMarks.Icon` are
  gone, as is the one-line `wrap: false` form). Kaufberater legend with `LegendSymbol.Owned` and `Best`.
- Kaufberater "Dein Set": the "becomes" arrow is `ar.Symbol(FontAwesomeIcon.ArrowRight)`; the hand-centred arrow
  is gone. Labels, slot rows and grid details beside game icons rely on ArsenalUI's centring (no manual
  centring was left in these pages apart from the arrow).
- SourcingView: no own tick for several counts; `SourcingRules.AllCovered` and its two tests removed (no other
  user). `Have/Need` and `Counts` are still fed and now read "2 von 4".
- BiS overlay: `BeginCompanion("bis", ...)` instead of the plain window; title is the first block's heading,
  goals under BiS lines start at a labelled rule; as wide as the game's tooltip (its frame width measured, at
  least 260), docked by pivot above or below on the cursor side, kept on screen by last frame's size, no pointer.
  Its lines now wrap (state lines), owned shows the box. The block inside the game's tooltip is unchanged.
- Counts: no `ar.Value(have, need)` needed; the counts here sit in value slots that 1.3 sets in the figure face
  by itself (list trailing values, `KeyValue`) or in sentences (state lines, `RowText`), which stay body text.
  No badge padding was found to remove.
- Keys: none added or removed.
- To look at in game: a block of several lines in a group beside an icon (BiS slot rows with sub-lines, the
  Kaufberater's "Jetzt am besten" and its steps) now has its first line centred on the icon and the rest
  below it; if that reads worse than top-aligned, it is an ArsenalUI point (centre the whole group, or not at all
  when it is taller than the icon), not a plugin workaround.
- Mit-Plan (vertical): the timeline's scroll area is ArsenalUI's fixed default height (420), so it ends halfway
  down a tall window. Wanted: take the space down to the window's bottom. `MitTimelineOptions.Height` exists, the
  plugin can pass the remaining height (never below today's 420); the timeline is the last thing on the tab.
  Go given, done (`VerticalTimelineHeight`). It subtracts the library's job-name row by its formula; a fill
  option in ArsenalUI (height 0 = down to the bottom) would let that go: for the ArsenalUI list.
- Mit-Plan action tooltip (1.3.0-preview.1): a large empty area above the text, the text at the bottom of a
  tall frame. The tooltip is ArsenalUI's (the plugin only hands the string): for the ArsenalUI list.
- Mit-Plan action tooltip: "Dauer:  Sekunden" without the number. Plugin side: the game's action description
  has value macros that `ExtractText()` drops; evaluate it with Dalamud's SeString evaluator. Not built yet.

## Round 3, later notes (operator, 2026-12-20, second batch), and what was done

- Gear vs BiS view help: three paragraphs. Done.
- Item menu "Als Teamziel festlegen": the submenu had no background. Plugin side (raw ImGui menus inside the
  library's context menu); `GoalItemActions` now draws with `MenuSeparator`, `BeginSubmenu`, `MenuItem`. Done.
- Overview "Zu tun" rows: no visible hover inside the card. ArsenalUI item 36.
- Narrow window, Gear grid and Kaufberater "Dein Set": words broken inside ("Kopfstüc|k"), "·" at a line end.
  ArsenalUI item 37; otherwise acceptable to the operator.
- Mit-Plan: remember the plan per team, and per plan all jobs, phases and kinds of mechanic
  (`TeamsMitPlan`, `TeamsMitView`; the job per plan was already kept in `TeamsPlanJob`). Done.
- Mit-Plan action tooltip: empty area while the pointer moves. ArsenalUI item 35.
- Mit-Plan action description values ("Dauer:  Sekunden"): evaluated with `ISeStringEvaluator`. Done.
- Pre-pull band: not wanted. Dropped from the ArsenalUI list.
- ArsenalUI prompt: `docs/agents/prompts/arsenalui-1-3-0-preview-fixes.md` (items 35 to 43).

## Done with ArsenalUI 1.3.0-preview.2 (lead)

Pinned `[1.3.0-preview.2]` (local feed). Dropped what preview 2 makes unnecessary (R-24): the id scopes around
flow blocks (calendar, absence hours), the widths given to combos and pickers in flow blocks (Gear vs BiS
filter, Kaufberater set and order, Mit plan and job, absence hours), the measuring of the bosses table (`Fit`
columns; the farm-by-boss piece column too), the mit timeline height formula (`Height = 0`), the companion's
padding measuring (`outerWidth`) and its own screen clamping. Several lines beside an icon use `ar.Beside()` on
the BiS slot rows, the Kaufberater's "Jetzt am besten" and its steps.

## Notes after preview 2 (operator, 2026-12-20)

- Farm: by boss first and the default, by member second. Done.
- Mit-Plan vertical: a second (page) scrollbar by a few pixels. The plugin's gap after the tab made the page
  taller than the window; no gap after the vertical timeline. Done.
- Gear vs BiS: a legend at the top for the marks (the half diamond was not understood). Needs
  legend entries from states from ArsenalUI (item 44, widened with the operator); the legend follows with preview 3.

## Done with ArsenalUI 1.3.0-preview.3 (lead)

Pinned `[1.3.0-preview.3]`. Gear vs BiS has a legend at the top (slot list and grid) from `LegendEntry.FromState`
(on BiS, partly, wrong). The legends that explain states now use `FromState` / `FromStage`: Kaufberater, Farm,
calendar event status, relic stages. The team dots of the calendar and the mechanic swatches of the Mit-Plan stay
plain symbols (no state).

## Round 4: full walk-through after preview 3 (operator, 2026-12-20). Collect only.

### Übersicht
- Aktionen: the two sync buttons in one width, so the status dots and texts after them start on one line.
  ArsenalUI: `Button` takes no width; needs a width or an equal-width button column (to discuss).
- Zu tun: hover works. With the hover, the chevron should go back to the row's far right end. ArsenalUI
  (`ListItem`, item 18 had kept it within a readable line of the text; to discuss).
- Aktionen: the status after each sync button repeats the button's label ("Inventar synchronisieren vor 30
  Min."). Decided: only "vor 30 Min.". Plugin text.

### Ausrüstung
- Gear vs BiS: fast scrolling makes the scrollbar jump up a little now and then (the content height seems to
  change between frames). Find out whether plugin or ArsenalUI (candidates: blocks measured last frame such as
  `Beside`, wrapping, collapsing sections); measure the scroll height per frame first. Operator wants smooth
  scrolling.
- Slot list, grid, shopping list, Kaufberater: fine for the operator.
- Shopping list hover: starts with an empty strip and a rule above "Bezugswege" (the width floor, no materia
  line, then the divider). Proposal (lead): the item's name on top as on the other hovers, or no rule when
  nothing stands above it. Plugin.
- Kaufberater: "ø iLvl 790 → 790" when nothing changes. Proposal (lead): only "790" then. Plugin.
- Mein Layout picker: the source chips run past the right edge ("Ultima" cut off), no wrap or scroll.
  ArsenalUI (`Picker` filter chips; to discuss).

### Abgleich
- Fine for the operator; nothing found by the lead.

### Ziele
- Fine for the operator (counts right).
- Proposal (lead): "20.000 fehlen" under "Kosmo-Kohle · 0 von 20.000" says the same twice (Offene Ziele and Was
  noch fehlt). Drop the line, or show it only where the count is not on the line above. Plugin; to decide.
- Decisions (operator) for Ausrüstung: shopping list hover gets the item's icon and name on top (plugin);
  Kaufberater shows "790" alone when nothing changes (plugin); the picker's filter chips must wrap (ArsenalUI
  prompt). Ziele "fehlen" line: no answer yet.
- Ziele, decided (operator): drop the "20.000 fehlen" line (the count says it). "Gebraucht für" as a small list,
  one line per goal with the goal item's icon, smaller than the cards of Offene Ziele. Plugin.

### Relikte
- Fine for the operator.
- Lead: Handwerk und Sammeln, Kosmo-Werkzeuge: the stage track (14+ stages) runs past the right edge and the page
  gets a horizontal scrollbar; "Nächste Stufe: Mowen-Kreuzschlag..." is cut at the right too. `StageTrack` has a
  fixed stage size (plugin passes 26). Proposal: ArsenalUI's track fits its room (smaller stages down to a
  minimum, then a second line); the "next stage" link wraps under the track when there is no room. ArsenalUI
  for the track (to discuss), plugin for where the link goes.
- Relikte, decided (operator) for a track short of room, in this order (ArsenalUI `StageTrack`):
  1. shorten the connectors down to a small minimum;
  2. collapse the leading run of done stages (held or ticked) into one element "1–10 ✓", the open stages
     after it as single circles; a click expands the full track (single stages can be taken back as today),
     hover says so; a finished job shows "✓ 14 von 14", a click expands it too. Only when it helps (a
     minimum run, e.g. 3, or only when the full track does not fit). Held and ticked are not told apart inside
     the range (both are done); hover and the expanded track still show it;
  3. shrink the stages down to about 22 px, not smaller (two-digit numbers);
  4. then the track alone scrolls sideways, never the whole page. No wrapping.
  Plugin: decide per row whether it collapses; "Nächste Stufe" moves right under the numbers when there is no
  room beside the track.

### Teams
- Termine, Kalender, Zeiten, Aufstellung, Mit-Plan (both orientations stay), Farm, FFLogs: fine for the operator.
  FFLogs shows the guild by number only; the server cannot send a name. Leave it.
- Narrow window (operator): tables must not break.
  - Inhalte bosses table (`Fit` columns): cells overlap ("Ohrrin|Hals", "Blitzimprägnier|Blitzimprägnierte")
    when the fitted widths are more than the room. ArsenalUI: fitted columns never overlap; the table scrolls
    sideways (or cuts with "...") when they do not fit.
  - Teamziele participants table and Abwesenheit "Deine Abwesenheiten": the buttons in the last column run out
    of the table ("Kein Interesse" cut, "Bearbeiten | Löschen" past the edge). ArsenalUI: buttons in a cell wrap
    to a second line inside the cell, never past it (operator: "die Buttons müssen umbrechen").
- Lead:
  - Abwesenheit table at full width: "30.12.2026 - 06.01.2..." and "Dieses Te..." are cut although there is
    room; the action column takes it. Plugin: `Fit` for Zeitraum, Uhrzeit, Status, Gilt für.
  - Farm by member: the steps lines run past the window's right edge and the page gets a sideways scrollbar
    (this list is drawn by position, not as a table). Plugin: wrap the steps within the room.
  - Aufstellung table: the job icons sit higher than the text in their rows. Check `CellContent` there
    (plugin) or the centring (ArsenalUI).
  - Zeiten: the absence there offers only "Löschen", the Abwesenheit tab "Bearbeiten" and "Löschen".
    Decided (operator, lead agrees): stays so. Zeiten is the short overview; editing belongs to the form.

### Freigaben
- Fine for the operator.

### Einstellungen
- Fine for the operator (help markers, texts, search, indented child rows, Verbindung with the wide URL field
  and "Verbindung testen").
- Teams tab: the search field at the top is shorter than on the other tabs; it must keep the same full width on
  every tab. `SettingsSearch` -> `SearchField` takes the item width; something on the Teams tab changes it
  (find out: plugin leaking an item width, or ArsenalUI).
- Settings search (operator: "das muss besser werden"): the results have no context, there are large empty
  gaps between them and a stray "?" at the end. Cause, in ArsenalUI: while searching, every `Heading` outside a
  setting row is suppressed (`SuppressedBySearch`), so the plugin's tab names and section headings vanish, while
  `Gap`/`Space` and `HelpMarker` are not, so their room and a heading's "?" stay. Proposal (to discuss):
  ArsenalUI keeps a heading while a row under it (up to the next heading of the same level) matched last frame,
  as it does for cards, so a result reads "Übertragung" / "Wann übertragen wird" / the row; gaps, spaces and
  help markers outside rows are left out while searching. The plugin already draws each tab under its name.
- Settings search: the proposal above agreed by the operator (headings stay while a row under them matches;
  gaps, spaces, help markers outside rows go while searching). ArsenalUI prompt.

### Was ist neu, Problem melden, Log, Schnellsuche
- Fine for the operator.
- Lead:
  - Was ist neu: an opened older version (1.3.0) starts its card with an empty strip above "Neu" (the card's
    heading is left out, its room is not). ArsenalUI (`WhatsNew` folded rows; to discuss).
  - Problem melden: "Noch 10 Zeichen, dann kann es los" is incomplete German. Plugin text, e.g. "Noch 10
    Zeichen, dann kannst du senden" (EN already "...then it can be sent").
  - Release: the 2.0.0 note's date (19.12.2026) becomes the real release date.
- Decided (operator): the empty strip in Was ist neu goes (ArsenalUI); report text "dann kannst du senden"
  (plugin); the release date is set at release.

### Small windows
- Menge ändern, image window: fine (windows fit their content).
- Launcher menu: much better; "Dieses Symbol ausblenden" runs past the menu's frame. ArsenalUI: the launcher
  menu as wide as its longest entry.
- BiS window at the game tooltip: fine for the operator. Lead: "ausgerüstet: ... · iLvl" / "780" breaks
  between "iLvl" and its number. ArsenalUI's wrapping could honour a no-break space (U+00A0), the plugin then
  writes "iLvl 780" with one.

## Done in feat/2-0-round4-lead (round 4, plugin side)

- Overview: the sync status is only "vor 30 Min." (or "Noch nie", new key `StatusNeverAlone`).
- Shopping list hover: the item's icon and name on top (`ItemActions(..., named: true)`).
- Kaufberater: "790" alone when the average does not change.
- Ziele: the "fehlen" line is gone (Offene Ziele and Was noch fehlt); "Gebraucht für" is a caption with one line
  per goal and its item's icon (icon from the open goal of that name). `GoalForGoals` is now the caption alone.
- Problem melden: "Noch {0} Zeichen, dann kannst du senden" (EN "...then you can send it").
- Settings search width on the Teams tab: ArsenalUI (`pendingFieldWidth` leaks to the next frame's search
  field); prompt item 55.
- Scroll jump on Gear vs BiS: a temporary diagnostic logs "Page height changed on <page>: a -> b" at debug
  level (Log-Detailgrad "Ausführlich"); remove once the cause is known.
## Done in feat/2-0-round4-teams (on ArsenalUI 1.3.0-preview.3)

- Abwesenheit "Deine Abwesenheiten": Zeitraum, Uhrzeit, Status, Gilt für and both button columns are `Fit`; the
  note is the only column by weight and takes the room left. The buttons overflowing on a narrow window stay
  ArsenalUI item 50.
- Farm by member: `SourcingView.DrawCompact` lays its parts out within the room left on the line (the content
  region's right edge, `PushTextWrapPos(0)`): a part that does not fit beside the one before starts a new line
  at the steps' left edge, an arrow stays with the step after it, a part wider than the whole room wraps inside
  it, "Jetzt machbar" on a line of its own drops its "·". Still one group, so hover and right-click cover every
  line.
- Aufstellung job icons: the cell already uses `table.CellContent()`; nothing changed in the plugin. Cause in
  ArsenalUI (`Practical.cs`): `TableContent` keys the height it centres by on `ImGui.PushID(++tableCellIds)`,
  and `tableCellIds` is never reset (not in `ArFrame.Open`, nowhere). The key is new every frame, the lookup in
  `cellContentHeights` never hits, the content always takes the default height (row height minus 4 px) and so
  sits 2 px under the cell's top. Side effects of the same counter: `cellContentHeights` gains one entry per
  content cell per frame and never shrinks, and every ID inside a content cell (and of `CellIcon`,
  `CellButton`, `CellCheckbox`, `CellStar`) changes every frame, which ImGui's click-on-release needs to stay
  stable. ArsenalUI: reset `tableCellIds` per table or per frame (or key by table, row and column). Also seen:
  `Table` pushes `ImGui.PushID(id)` and neither it nor `EndTable` pops it.

### After building round 4 (operator)
- Farm by member: no sideways scrollbar any more at normal widths. Fine.
- Abwesenheit: "Bearbeiten" / "Löschen" in "Deine Abwesenheiten" do nothing (confirms ArsenalUI item 56: cell ids
  change every frame, clicks are lost). Zeiten's delete (no table) works.
- Abwesenheit hours combo: its open list is narrower than "00:00". ArsenalUI item 57.
- Farm step right-click menu: "NPC auf Karte anzeigen: ..." cut. ArsenalUI item 53, widened to every menu.
- Main window minimum width larger (operator), so very narrow layouts cannot happen. Plugin.
- Scroll jump on Gear vs BiS, measured: every slot block flips its height by about 10 px from frame to frame
  (49 / 59, 93 / 103, 209 / 219), with the pointer still too. Cause: ArsenalUI `Beside` (the centring shift makes
  the line taller, and the remembered height is keyed by position, so the layout never settles). ArsenalUI item 58.
  The diagnostics stay until preview 4 is checked, then go.

## Done with ArsenalUI 1.3.0-preview.7 (lead)

Pinned `[1.3.0-preview.7]` (items 45 to 58 answered; preview 4 removed Ctrl+K from the command palette, owner
decision). Plugin: `SameWidth` around the overview's sync buttons; relic rows use `StageTrackOptions { Collapse }`
and put "Nächste Stufe" under the stages when there is no room beside them; "iLvl 780" with a no-break space where
ArsenalUI draws it (the game's own tooltip keeps a plain space); `Beside(id)` on the BiS slots and advisor steps;
the 2.0.0 note and the changelog name the magnifier instead of Ctrl+K. The page and block height diagnostics stay
until the scroll jump is checked in game.

### After preview 7 (operator)
- Fine now: buttons in tables, the scroll jump (gone), time list, launcher menu, "Zu tun" chevron, picker chips,
  Was ist neu, job icons, overview sync buttons, finished relic jobs folded ("20 von 20"), Eureka tracks.
- "Gespeichert." at the top of Termine: should be a toast at the bottom of the window. Done for Termine,
  Kalender, team goals (set, quantity) and absences (`ArsenalWindow.ShowToast`); refusals stay in place.
- Settings search "au": the window throws (`SettingRow`, `Math.Clamp` min > max). ArsenalUI item 59 (urgent).
- Buttons in a narrow cell are cut instead of wrapping. ArsenalUI item 60.
- A sideways scrollbar of a few pixels at the minimum width. ArsenalUI item 61 (or plugin: to check).
- Relikte: "Nächste Stufe" under the stages on most rows of Phantomwaffen looks uneven (some beside, some under).
  To discuss.
- Relikte: a paladin's "Nächste Stufe" (two pieces) runs past the right edge and the page scrolls sideways.
  Operator: wrap it, the next line under the first piece's text. `Link` cannot wrap: ArsenalUI item 62.
- Errors while drawing a page: the operator wants the plugin's own error page instead of Dalamud's red panel.
  Agreed: ArsenalUI item 63 (the library closes its open scopes and draws an error page in the content area with
  "Erneut versuchen", "Problem melden", "Details kopieren"); the plugin then logs once and wires the report.

## Done with ArsenalUI 1.3.0-preview.13 (lead)

Pinned `[1.3.0-preview.13]` (items 59 to 63 answered). Automatic: settings search no longer throws (59), buttons
in narrow cells wrap or show their icon (60), no sideways scrollbar of a few pixels (61), links wrap (62).
Plugin: the error page (63) is wired: `PageFailed` logs once, `ReportProblem` opens the report window as a bug
with the subject and the error's first line filled in (`ReportWindow.OpenForError`, key `ReportPageFailedSubject`).
The page and block height diagnostics are removed (scroll jump confirmed gone).

### After preview 13 (operator)
- Fine: search with headings, icon-only buttons in the narrow absence table ("perfekt"), the wrapping relic link,
  no sideways scrollbar, the developer window in the theme.
- Search with no match: the empty state stands off to the right and is cut. ArsenalUI item 64.
- Narrow settings: the switch covers a name's "?". ArsenalUI item 65.
- The error page can be tried from the developer window ("Test error page": the page shown throws once).
- Error page "Problem melden" (operator): the report should carry the full technical details. Done: type, message,
  stack and inner errors (`ErrorReportText`, Core, tested), file paths cut to the file name so no Windows user name
  leaves the machine, at most 2000 characters, two empty lines above for the player's words.
- Kalender at a narrow window: a sideways scrollbar with nothing beside the month. Plugin: the month's flow block
  had a fixed 840 px, a few pixels more than the room; now at most the room.
- Pinned `[1.3.0-preview.14]`: items 64 (search "nothing found" centred) and 65 (the "?" never under the control),
  both automatic.
- Past dates (operator agreed): "Vergangen" badge and "Deine Antwort: Ja" (or "Keine Antwort") in Termine and in
  the calendar's day; the others' answers only behind the "?". Done. The month's past days dimmed: ArsenalUI 66.
- Calendar sideways scrollbar still there: ArsenalUI 67 (a flow block that wraps after `SameLine` widens the
  content by the gap; also the Teams header's `AlignEnd`).
- Pinned `[1.3.0-preview.15]`: item 66 used (`CalendarOptions { DimPast = true }` on the team calendar), item 67
  automatic (no sideways scrollbar from a wrapped flow block or end-aligned group).
- Calendar day, past date: the "Vergangen" badge sits higher than "Deine Antwort: Ja" and the "?". In the dates
  list they line up (the line holds controls there). ArsenalUI item 68. Otherwise past dates, dimmed days and the
  gone scrollbar are fine for the operator.
- Pinned `[1.3.0-preview.16]`: item 68 automatic (a badge stands on the line's centre); confirmed in game.
- Connect panel (operator, 2026-12-24): the "?" after the API key field stood past the card's edge (the field takes
  the whole width). Plugin: the "?" now follows the label "API key" (operator decision 2), the field has no caption
  of its own.
- Dev address notice (operator, 2026-12-24): it said "You are connected to ..." while the plugin was not connected.
  Now "This address is {0}, not the live server. Your connection only counts for this address." (DE alike).
- Connect panel while waiting (2026-12-24): the spinner sits about ten pixels above "Waiting for confirmation". ArsenalUI
  (`Spinner` takes a line of its own height, the text after it is aligned to the frame padding); for item 69, to discuss.

### Found while taking the help screenshots (operator agreed, 2026-12-24)
- Without the acknowledged third-party notice the window now offers what an unconnected one does (Settings, What's
  new, Report a problem, no toolbar). Before, a connected player who took the consent back still saw nearly every page.
- "Sharing" stands under "To do" only until the question was answered (or left) once. It used to stay as long as a
  report was off, and the drop reports are off on purpose.
- EN "Sync weekly" is "Sync checklist"; "web app" / "Webapp" is "website" / "Webseite" everywhere (old release notes
  keep their words).
- The rail shows the number of open items beside "Teams" again; the 1.3.0 menu had it, the move to the rail lost it.
- The 2.0.0 note promised the state in the folded bar, which the operator had decided to leave empty (section 16);
  the half sentence is gone.
- Main switch off (operator agreed, same day): the plugin still read the teams' open items every minute, Relics and
  Reconciliation read when opened, and reports collected before were still sent; 1.3.0 did the same. All account
  traffic the plugin starts itself now goes through `AccountOpen()` (switch, notice, key). The four account pages
  show `SwitchedOffPage` instead of drawing. "Last result" ignores skipped attempts.
- Teams, events: one-off events first, then the series, each by their first date (operator, same day).
- Gear vs BiS: the comparer listed the finished ring first, so left and right swapped between sets; now left, then right.
- ArsenalUI, collected for item 70 (to discuss): `ItemLabel` is only as high as its icon, a `Badge` after it takes a
  control-high line and centres on that, so the badge sits about 8 px below the text (crafter and gatherer melds).
- ArsenalUI, collected for item 71 (to discuss): a `FlowBlock` keeps the width its combo had last frame, also when it
  was cut at the right edge. The same window then shows the filter beside the view or on a line of its own,
  depending on what was shown before (`Flow.cs`, `flowBlockWidths`).
- Crafter and gatherer melds: the mark of the legend before the name instead of a badge behind it (operator agreed).
- Purchase advisor (2026-12-24): the server recommends buying a base piece the player already owns, while the grid
  says "You own it". A server matter (`AdvisorEngine` checks only what is worn); prompt for the website in
  `docs/agents/prompts/advisor-owned-base-is-bought-again.md`. The plugin stays as it is.
- Purchase advisor, My layout (2026-12-24, operator agreed, done): the head showed "On BiS" while the layout
  replaces it (`SlotMark` asks what is worn, not what is planned); the hover names a source by the raw "savage"
  (`SourceNames` lacks `savage` and `tomeplus`); "Delete layout" deletes at once, without asking.
- ArsenalUI, collected for item 72 (to discuss): a field's label stands farther from its own field than from the
  field above it (`FieldLabel`: item spacing twice plus a spacer), so in a column of pickers it seems to belong above.
- Reconciliation (2026-12-24, operator agreed, done): the line under a released or hand-made set names the set it
  compares with, instead of a bare "11 the same". The question
  before a delete no longer says "Your gearset in game stays as it is" about a set that is no longer in game.
- ArsenalUI, collected for item 73 (to discuss): `GearCompare` names the slots by its own catalogue ("Main hand",
  "Earrings", "Ring" twice), the plugin says "Weapon", "Ears", "Ring (left)" everywhere else, and the options take no names.
- Goals pictures (2026-12-24, operator agreed, done): the notice of the last action ("Goal removed: ...") stays over
  every tab, so it stood over the team goal of the same item; it goes when the tab changes now. In "Still missing" a
  team goal had no icon, because the server names it "name (team)"; it is looked up as well now.
- "Remove done goals" is only there from two done goals on (by design); step 4.5 asked for it with one.
- ArsenalUI, collected for item 74 (to discuss): the popover of "Share" shows a scrollbar although its three teams fit.
- Goals by right-click and tooltip (2026-12-24, operator agreed, done): where the tooltip information appears
  ("BisPlacement") also decides it for the goals block, but its row was greyed while "Show BiS info in the item tooltip"
  is off, although the goals still show then. The row stays usable now.
- "Still missing" (2026-12-24): it also lists what is held in full ("41 of 12" with a tick), against its
  name. The website lists the same rows, so it stays; the help text explains the tick.
- Relics (2026-12-24): section 4 of the pass is done. "20 of 20" opens by a click; where the opened track is still too
  wide, only that row scrolls sideways, as designed.
- ArsenalUI, collected for item 75 (to discuss, small): a `Link` that breaks into two lines keeps its icon at the first line,
  while the row text before it ("Next stage:") stands in the middle of both.
- Teams pictures (2026-12-24, operator agreed, done: read again right after an answer, toast on Times, "No times yet", size 1.0 with config version 6):
  - The number at "Teams" follows an answer up to a minute late: `WaitingCounter.Expire()` only opens the next read, which
    `Plugin` asks for once a minute (`_nextCurrencyTicks`). An answer to an event does not call `Expire()` at all.
  - Times reports "Saved." in a callout at the top, which pushes the page down and stays; events use the toast at the bottom.
  - Next event: "Nobody has entered times yet: <names>" reads as if the names had not; the short form "No times yet: <names>" fits.
  - The events list is drawn at 1.15 ("Event text size", default from 1.x) and reads larger and softer than every other page,
    against "one font size for all pages" (operator decision 3, 2026-12-19).
  - By design: a past date shows only the "?" without counts (round 4); "5 no entry" counts the core, the names all members.
- ArsenalUI, item 70 again: the badge "Best time" after a poll's caption stands lower than the text beside it.
- Purchase advisor (2026-12-24, operator agreed, done): its text was 1.2 by default, now 1.0 (config version 7); its pictures are
  taken again after the server fix. A poll answer says "Saved." as a toast, as an event does.
- Teams pictures 5.7 to 5.11 and 7.4 (2026-12-24): line-up, invitation link, mit sheet, content and image window are fine
  in the plugin.
- ArsenalUI, item 70 widened (to discuss): `IconLabel` and `JobIcons` stand at the line's top as `ItemLabel` does, while a
  `Badge`, a `Caption` or a button beside them takes the centre of a control-high line. In the line-up "Tank" and the job
  icons sit about 10 px above "3 in the core" and "Jobs:", in the content's resources "Plan" above its button.
- ArsenalUI, collected for item 76 (to discuss): `MitTimeline` cuts an action at 0:00 in half: the scale starts 6 px in, the icon
  is centred on its time and needs half its side. Both directions.
- ArsenalUI, collected for item 77 (to discuss): vertical, the duration bar stands at the lane's right edge, the icon at its left. With
  one job the lane takes the whole width, so the bar stands about 700 px away from its icon.
- Team goals (2026-12-24, found by the operator, done): the hint at "Have it already" was a column of a few letters. It was a rich
  tooltip with `ar.Paragraph` in it; a plain hint is `ar.Tooltip`, which wraps at a width of its own.
- ArsenalUI, collected for item 78 (to discuss): in `BeginRichTooltip` a `Paragraph` wraps at the tooltip's own size of the last frame
  instead of `maxWidth`, so it shrinks to nothing; and opened from a table cell, the cell's right edge (`tableContentRight` in
  `RightEdge`) limits the tooltip as well, although an open card is already left out (`cardFloor`).
- Teams pictures 5.12, 7.3, 5.13, 5.14, 5.16 and 5.17 (2026-12-24): goals, farm, absence and the narrow window are fine; the hint at
  "Have it already" is confirmed in the game. FFLogs (5.15) waits until the plugin stands on the live server again.
- Farm, by member (operator agreed, done, `SourcingView.HasBase`): "The set needs" counts the tomestones of a base piece the line below calls "Base owned"
  (825 of the 2070 in the picture). `CollectNeeds` followed the chain without asking whether the base is there.
- ArsenalUI, collected for item 79 (to discuss): in a column with `Fit`, a button with an icon never shows its label again once it was
  cut to the icon: the cell notes the cut width as what it needs. With an empty header that happens in the very first frame,
  so "Edit" and "Delete" in the absences are always icons, however wide the window is. A cut button should note its full width.
- ArsenalUI, item 70 again: in the farm by member the job icon stands about 8 px above the bar and its text.
- Team goals (2026-12-24, operator agreed, done): at a window about 1300 px wide the marker "Has it already" is cut at the right edge of
  the "Status" column, which shares the room by weight. `Fit = true` for that column (`DrawGoalWants` too) keeps it whole.
- Settings pictures 6.2 to 6.7 (2026-12-24): fine in the plugin, two points for ArsenalUI below.
- ArsenalUI, collected for item 80 (to discuss): `SettingAction` takes no `enabled`, and inside `ImGui.BeginDisabled` a library button
  keeps its full colours. "Sync collection again" is locked after a full sync and looks as if it could be clicked. An
  `enabled` parameter as on `Button`.
- ArsenalUI, collected for item 81 (to discuss, small): `Slider` writes its number by the system's culture ("1,00") although the plugin is
  in English; the date field already follows the plugin's language.
- Pictures 5.16, 6.7 to 6.11 and 7.1a (2026-12-24): fine in the plugin. The picture of the 2.0.0 note is taken again once its date and its
  texts stand.
- ArsenalUI, item 72 again: in "Report a problem" the label "What happened?" stands closer to the subject field than to its own.
- Lag in the game (2026-12-24, reported by the operator, done with `UnlockBurst`): at the login after a game start Dalamud reports everything the
  character ever unlocked, 23172 reports within a third of a second, and `OnUnlocked` logs each one and asks for a send. Same in 1.3.0.
  Proposed: only the kinds the collection knows, and one log line for the lot. Apart from that every hitch of the plugin
  over 50 ms that day but a few came within moments of a reload after a build or at the window's first drawing.
- Sections 7 and 8 (2026-12-24): BiS at the game's tooltip, the server info bar entry, a wrong address and the empty pages are fine.
  Operator agreed, done:
  - FFLogs: the column "Date" shares the room by weight and cuts most dates ("09/29/20..."). `Fit = true`.
  - "Test connection" at a wrong address says "Connection failed: Not Found", the raw HTTP reason and always English.
  - English calls the page "Mit sheet", its empty state and a settings hint "mit plan".
- The topics in "Report a problem" stand in the server's order, which differs between dev and live.
- ArsenalUI items 69 to 81 (2026-12-24): agreed with the operator, prompt in `docs/agents/prompts/arsenalui-1-3-0-preview-fixes.md`.
  With preview 17: `SettingAction(enabled:)` for "Sync collection again" instead of `ImGui.BeginDisabled` (item 80), and the
  plugin's slot names for `GearCompare` (item 73).
- Purchase advisor on dev (2026-12-24, operator's pictures): no second purchase of the jacket, the shoes "now". This does not yet confirm the
  server fix: the jacket is worn now, a case the old code already got right. Still to test on dev with the base piece in the bag
  and a weaker piece worn.
- Launcher icon (2026-12-24, operator, done): a second click closes the main window; folded to its bar, it unfolds.
- Confirmed by the operator's pictures (2026-12-24, dev): the server fix of the purchase advisor (base piece in the bag, i660 worn: "Put it on",
  no cost, on the way to the augmented jacket, legs still "now"), and the farm sum of Char 3 (1245 tomestones: 495 + 375 + 375).

## Code sweep against 1.3.0 (2026-12-24, four read-only reviews, the serious ones read again by the lead)

New in 2.0:
- S1 `SharingPage.OnHide` counts as the answer to the one-time sharing question: Escape (1.3.0 had `RespectCloseHotkey = false`), a page that
  opens by itself (reconciliation, `MainWindow.TakeRequests`), and a visit before the server's feature list is there use it up unseen.
- S2 `TeamsPage.ForgetTeamReads` runs only in `Draw`, which is not reached without a key any more: after a change of account the old
  teams stay until "Refresh". `TeamsTimesTab` was never part of it.
- S3 `ReviewPage`, "Accept all": the open question keeps no token and no pairs. A state read again under it clears `_struckOut`, and the
  confirm then links pairs that were struck out.
- S4 `MainWindow.Sync` takes a folded window for a shown one: automatic pushes stay paused while it is folded on Reconciliation.
- S5 `ReviewWaiting()` is null after the last answer, so the page goes in the same frame and "nothing open" never shows.
- S6 `ErrorReportText`: exception messages keep their paths (Windows user name), only the stack is cut.
- S7 Goals and Relics: a refusal is written at the top of the page and is not seen when scrolled down.
- S8 The overview's jump can land in the last used team instead of the waiting one; the last team is set to 0 in the config.
- S9 `AdvisorPage.Open` while visible leaves a request behind that pulls the player back later.
- S10 Smaller: the device code's link is not checked for http(s); no waiting state and no cancel until the code is there; the goals tab is kept by
  position; the quantity window does not take the keyboard; `GlassesStyle` unknown to `KindOf`; a stored time off the half hour shows as
  00:00; the advice on a put-aside hand-made set; the bulk question can outgrow the screen; What's new replaced by the first start.
Already in 1.3.0:
- S11 Absence: edit in team A, switch, save writes to team B; a failed delete says "Saved"; the button can be pressed twice.
- S12 An invitation link that arrives after a team switch shows under the next team.
- S13 BiS and advisor look up the target by the stored index: after a reorder without a push the neighbour's advice shows and a layout is
  saved there. The advisor also offers sets that are gone in the game.
- S14 Failed reads of holdings and advice are repeated without a pause, a 429 too (R23).
- S15 Smaller: the previous team's goals and week under the new team while loading; absences do not reach the other tabs at once; the default
  date is UTC and set at load; a fresh install is told about What's new; "1 fehlen"; the BiS hover keeps an outdated state.
Release: the ArsenalUI version stands in four places of the csproj (`GeneratePathProperty` and `$(PkgArsenalUI)` make it one), and
`packages.lock.json` has to be written from the package on nuget.org, not from a locally packed 1.3.0.

Fixed on 2026-12-24 after the operator's go, all of S1 to S15, with preview 17 pinned (`SettingAction(enabled:)` and the plugin's slot
names in `GearCompare` adopted). How, where it is not obvious:
- S1 `IMainPage.AsksOnce`: Escape does not close, folding is not leaving, and the reconciliation and the question wait for each other.
- S2 `TeamsPage.Tick` runs from the framework update, also takes the toasts; a slot emptied meanwhile ignores the late reply (`Epoch`).
- S3 The question keeps the state's token; another token closes it with the stale notice, and the service checks it once more.
- S13 `BisComparer.TargetOf`; the advisor remembers its set by identity. S14 `ReadPause`.
To see in game: Escape on the first question, folding on Reconciliation, disconnect and connect again, an absence across a team switch,
a refusal on Goals or Relics while scrolled down.
