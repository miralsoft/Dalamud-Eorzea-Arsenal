namespace EorzeaArsenal.Localization;

/// <summary>How a release-note entry is classified, so the UI can badge it.</summary>
public enum ReleaseNoteKind
{
    /// <summary>A new capability.</summary>
    Added,

    /// <summary>An existing capability got better.</summary>
    Improved,

    /// <summary>A bug is gone.</summary>
    Fixed,

    /// <summary>A capability is gone. Named by the framework profile alongside the other three, and
    /// without it a removal ships badged as a fix, which is the one reading that is never true.</summary>
    Removed,
}

/// <summary>One user-facing line of a release note, in both supported languages.</summary>
/// <param name="Kind">Added, improved, fixed or removed.</param>
/// <param name="Id">
/// A stable, repo-unique, kebab-case identifier, and the one field that must <b>never</b> change once
/// published. The web side keys "already announced" on it and never looks at the text, so editing a
/// line is silent and safe — but renaming its id makes the same message go out a second time and
/// breaks every link to <c>/neu#&lt;old-id&gt;</c>. Written by hand for exactly that reason; never
/// derived from the text, or fixing a typo would mint a new entry. The existing ones were slugged from
/// their English text once and are frozen from here on.
/// </param>
/// <param name="De">
/// German text, written as <c>"Headline: detail"</c>. The colon is what the public changelog splits on
/// (see <see cref="ChangelogJson.HeadlineLimit"/>): the part before it becomes the heading on the
/// website, the rest the paragraph. Without it the whole line becomes the heading — a test holds new
/// releases to this; the ones shipped up to 1.0.0 stay as they are by decision.
/// </param>
/// <param name="En">English text, same shape as <paramref name="De"/>.</param>
public sealed record ReleaseNoteItem(ReleaseNoteKind Kind, string Id, string De, string En);

/// <summary>One shipped version and what it changed for the user.</summary>
/// <param name="Version">Semantic version, e.g. <c>0.4.0</c>.</param>
/// <param name="Date">Release date, <c>yyyy-MM-dd</c>.</param>
/// <param name="Items">The highlights, in display order.</param>
public sealed record ReleaseNote(string Version, string Date, IReadOnlyList<ReleaseNoteItem> Items);

/// <summary>
/// The in-game "what's new" content: a deliberately short, plain-language digest of each release, as
/// opposed to the full CHANGELOG (which is written for contributors). Bundled with the plugin rather
/// than fetched, so it is available offline and can never disagree with the build the user is running.
/// Newest first; <see cref="Latest"/> doubles as the version the UI compares against.
/// </summary>
public static class ReleaseNotes
{
    /// <summary>Every release worth telling the user about, newest first.</summary>
    public static IReadOnlyList<ReleaseNote> All { get; } =
    [
        new ReleaseNote("2.0.0", "2026-12-19",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "one-window-new-design",
                "Neues Design in einem Fenster: Alles liegt jetzt in einem Hauptfenster mit einer Leiste links, von der Übersicht bis zu den Einstellungen.",
                "New design in one window: everything is now in one main window with a bar on the left, from the overview to the settings."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "always-at-hand",
                "Immer zur Hand: Oben stehen auf jeder Seite der Status, Jetzt übertragen und der Hauptschalter.",
                "Always at hand: every page shows the state, Push now and the main switch at the top."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "launcher-icon",
                "Starter-Symbol: Ein kleines Symbol auf dem Bildschirm öffnet und schließt das Plugin, ziehen verschiebt es.",
                "Launcher icon: a small icon on the screen opens and closes the plugin, drag it to move it."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "command-palette",
                "Schnellsuche: Die Lupe oben im Hauptfenster findet jede Seite und jede Aktion.",
                "Quick search: the magnifier at the top of the main window finds every page and every action."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "settings-search",
                "Einstellungen durchsuchen: Ein Suchfeld zeigt passende Einstellungen aus allen Bereichen auf einmal.",
                "Search the settings: a search field shows the matching settings of every section at once."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "first-start-in-the-window",
                "Erster Start im Hauptfenster: Verbinden und die Freigaben erledigst du jetzt Schritt für Schritt im Hauptfenster.",
                "First start in the main window: connecting and what may be sent are now done step by step in the main window."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "absence-stays-in-its-team",
                "Abwesenheit ändern: Sie bleibt im richtigen Team, auch wenn du zwischendurch das Team wechselst.",
                "Changing an absence: it stays in the right team, even if you switch the team in between."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "advisor-after-reordering",
                "Kaufberater nach dem Umsortieren: Er zeigt das richtige Set, auch wenn du deine Gearsets im Spiel verschoben hast.",
                "Purchase advisor after reordering: it shows the right set, even if you moved your gearsets in the game."),
        ]),
        new ReleaseNote("1.3.0", "2026-11-29",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "relics-in-game",
                "Relikte im Spiel: Ein neues Fenster zeigt für jeden Job, welche Stufe deiner Reliktwaffe oder deines Reliktwerkzeugs erreicht ist und welche als Nächstes kommt.",
                "Relics in game: a new window shows for every job which stage of your relic weapon or tool you have reached and which comes next."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "times-and-polls-in-game",
                "Zeiten und Umfragen im Spiel: Im Team-Fenster beantwortest du Terminumfragen, siehst deinen Wochenplan und wie viele zum nächsten Termin können.",
                "Times and polls in game: in the team window you answer date polls, see your week's plan and how many can make the next event."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "not-tonight-button",
                "Heute nicht: Ein Knopf im Team-Fenster trägt dich für heute aus, für alle Teams oder nur für eines.",
                "Not tonight: one button in the team window takes you out for today, for all teams or just one."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "absences-with-hours",
                "Abwesenheiten mit Uhrzeit: Du kannst auch nur einige Stunden eintragen und sagen, ob du dann nicht da bist, kannst oder nur wenn nötig.",
                "Absences with hours: you can also enter just a few hours and say whether you are away then, can come, or only if needed."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "away-shown-on-events",
                "Abwesend bei Terminen: Wo deine Abwesenheit gilt, steht in der Terminliste jetzt \"Abwesend\", mit einem Hinweis, wo du sie löschst.",
                "Away shown on events: where your absence applies, the event list now says \"Away\", with a hint where to delete it."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "open-items-on-the-teams-entry",
                "Offene Punkte auf einen Blick: Im Menü steht bei Teams, wie viele Umfragen und Termine noch auf deine Antwort warten.",
                "Open items at a glance: the menu shows next to Teams how many polls and dates still wait for your answer."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "your-currencies-come-along",
                "Deine Währungen kommen mit: Farmplan, Kaufberater und Scrip-Rechner kennen jetzt deine Tomesteine, Scrips und anderen Währungen, ohne dass du sie eintippst.",
                "Your currencies come along: the farm plan, purchase advisor and scrip calculator now know your tomestones, scrips and other currencies without you typing them in."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "retainer-gil-counts",
                "Gil bei Gehilfen: Das Gil deiner Gehilfen wird mit übertragen und zählt bei deinem Vermögen und bei Kosten in Gil mit.",
                "Retainer gil: your retainers' gil is sent along and counts toward your wealth and toward costs in gil."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "goals-tick-themselves-off",
                "Ziele haken sich selbst ab: Lernst du ein Reittier, einen Begleiter, eine Orchestrion-Rolle oder eine Karte aus deinen Zielen, sieht die Webseite das von selbst.",
                "Goals tick themselves off: once you learn a mount, minion, orchestrion roll or card from your goals, the website sees it by itself."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "your-collection-on-the-website",
                "Deine Sammlung auf der Webseite: Die Webseite kennt deine gelernten Reittiere, Begleiter, Orchestrion-Rollen, Karten, Emotes, Frisuren und mehr, abschaltbar in den Einstellungen.",
                "Your collection on the website: the website knows your learned mounts, minions, orchestrion rolls, cards, emotes, hairstyles and more, which you can turn off in the settings."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "the-armoire-counts-too",
                "Das Kabinett zählt mit: Was dort liegt, wird mit deinem Besitz übertragen, sobald du es einmal geöffnet hast.",
                "The armoire counts too: what it holds is synced with your items once you have opened it."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "dresser-and-armoire-right-away",
                "Projektionstruhe und Kabinett gleich aktuell: Schließt du eines der beiden, wird dein Besitz sofort übertragen.",
                "Glamour dresser and armoire right away: when you close either of them, your items are sent at once."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "bis-in-the-game-tooltip",
                "BiS im Tooltip des Spiels: Die BiS-Info steht jetzt auch im Tooltip des Spiels, und in den Einstellungen wählst du eigenes Fenster, Tooltip oder beides.",
                "BiS in the game's tooltip: the BiS info now also shows in the game's tooltip, and in the settings you choose its own window, the tooltip or both."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "drop-and-spot-reports",
                "Drop- und Fundort-Meldungen: Wenn du zustimmst, meldet das Plugin anonym, was in Duties droppt und wo fehlende NPCs, Monster und FATEs stehen.",
                "Drop and spot reports: if you agree, the plugin reports anonymously what drops in duties and where missing NPCs, monsters and FATEs stand."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "your-goals-in-game",
                "Deine Ziele im Spiel: Ein neues Fenster zeigt deine Ziele, wie weit du bist und was noch fehlt, und im Team die geteilten Ziele.",
                "Your goals in game: a new window shows your goals, how far you are and what is still missing, and the team's shared goals."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "goals-from-the-context-menu",
                "Ziele per Rechtsklick: Im Kontextmenü eines Gegenstands fügst du ihn als Ziel hinzu oder entfernst das Ziel.",
                "Goals by right-click: in an item's context menu you add it as a goal or remove the goal."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "goals-from-every-window",
                "Ziele aus jedem Fenster: Ein Rechtsklick auf einen Gegenstand in Gear vs BiS, im Kaufberater, im Zielfenster und im Team-Fenster setzt ihn als Ziel oder Teamziel.",
                "Goals from every window: a right-click on an item in Gear vs BiS, the purchase advisor, the goals window and the team window sets it as a goal or team goal."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "goals-on-bis-pieces",
                "Ziele am BiS-Teil: Ist ein Teil deines BiS schon dein Ziel oder ein Teamziel, steht das darunter, im Tooltip, in Gear vs BiS und im Kaufberater.",
                "Goals on BiS pieces: when a piece of your BiS is already your goal or a team goal, it says so below it, in the tooltip, Gear vs BiS and the purchase advisor."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "goals-in-the-tooltip",
                "Ziele im Tooltip: Fährst du über einen Gegenstand, siehst du, ob er dein Ziel ist und wie weit du bist, oder für welches Ziel du ihn brauchst.",
                "Goals in the tooltip: hovering an item shows whether it is your goal and how far you are, or which goal needs it."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "what-exchange-items-buy",
                "Tauschmittel im Zielfenster: Bei Totems, Raidbüchern und Marken siehst du, wogegen du sie tauschen kannst.",
                "Exchange items in the goals window: for totems, raid books and tokens you see what you can exchange them for."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "where-a-goal-comes-from",
                "Woher ein Ziel kommt: Im Zielfenster und bei den Teamzielen steht, wo es den Gegenstand gibt, und eine Duty öffnest du mit einem Klick.",
                "Where a goal comes from: the goals window and team goals say where the item is found, and a duty opens with one click."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "share-goals-with-teams",
                "Ziele mit Teams teilen: Mit \"Teilen\" wählst du im Zielfenster, welche deiner Teams ein Ziel sehen.",
                "Share goals with teams: with \"Share\" in the goals window you choose which of your teams see a goal."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "remove-done-goals",
                "Erledigte Ziele entfernen: Im Zielfenster entfernst du alle erledigten Ziele auf einmal, nach einer Rückfrage.",
                "Remove done goals: in the goals window you remove all done goals at once, after a confirmation."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "team-goals-in-game",
                "Teamziele im Spiel: Du siehst die Ziele deiner Teams und wer sie schon hat, antwortest mit \"Habe ich schon\" oder \"Kein Interesse\" und legst neue per Rechtsklick fest.",
                "Team goals in game: you see your teams' goals and who has them already, answer with \"Have it already\" or \"No interest\" and set new ones by right-click."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "manage-team-goals-in-game",
                "Teamziele verwalten im Spiel: Wer Teamziele verwalten darf, ändert die Menge eines Ziels und macht ein geteiltes Ziel mit einem Klick zum Teamziel.",
                "Manage team goals in game: whoever may manage team goals changes a goal's quantity and turns a shared goal into a team goal with one click."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "achievements-and-levels",
                "Errungenschaften: Deine Errungenschaften und Joblevel werden mit deinem Gear übertragen.",
                "Achievements: your achievements and job levels are sent along with your gear."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "for-your-bis-in-the-advisor",
                "Für dein BiS im Kaufberater: Teile, die dein BiS braucht, auch wenn sie allein nicht stärker sind, stehen als eigener Schritt mit dem Hinweis \"Für dein BiS\".",
                "For your BiS in the purchase advisor: pieces your BiS needs, even when they are no stronger on their own, appear as a step marked \"For your BiS\"."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "errors-in-your-language",
                "Fehlermeldungen in deiner Sprache: Lehnt die Webseite etwas ab, steht ihre Begründung jetzt auf Deutsch statt auf Englisch da.",
                "Errors in your language: when the website refuses something, its reason now shows in the plugin's language."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "safer-connecting",
                "Sicherer verbinden: Beim Verbinden zeigt die Webseite, dass die Anfrage von diesem Plugin kommt und in welcher Version.",
                "Safer connecting: when you connect, the website shows that the request comes from this plugin and which version."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "restore-default-settings",
                "Einstellungen zurücksetzen: Ein Knopf in den Einstellungen stellt alle Schalter wieder so ein, wie das Plugin ausgeliefert wird.",
                "Reset settings: a button in the settings puts every switch back to how the plugin comes."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "ready-from-the-start",
                "Von Anfang an bereit: Nach dem Verbinden ist alles eingeschaltet, was das Plugin überträgt, nur die Drop- und Fundort-Meldungen fragen erst nach.",
                "Ready from the start: once connected, everything the plugin sends is switched on; only the drop and spot reports ask first."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "current-after-shopping",
                "Aktuell nach dem Einkauf: Schließt du einen Händler oder Tausch, werden dein Besitz und deine Währungen gleich übertragen.",
                "Current after shopping: when you close a shop or an exchange, your items and currencies are sent right away."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "retainers-sync-again",
                "Gehilfen erneut abgleichen: Öffnest du denselben Gehilfen noch einmal, wird sein Inhalt wieder übertragen.",
                "Retainers sync again: opening the same retainer again sends its contents again."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "clearer-texts",
                "Klarere Texte: Menü, Kaufberater und Farm zeigen keine internen Namen wie SkippedUnchanged oder RingLeft mehr, und Zähler stehen in Einzahl oder Mehrzahl.",
                "Clearer texts: the menu, purchase advisor and farm no longer show internal names like SkippedUnchanged or RingLeft, and counts read in singular or plural."),
        ]),
        new ReleaseNote("1.2.0", "2026-10-10",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "team-lineup-in-game",
                "Die Aufstellung deines Teams im Spiel: Ein neuer Reiter zeigt Tanks, Heiler und DPS gegen das Ziel, wer welche Position hat und welche Jobs dem Stamm noch fehlen.",
                "Your team's line-up in game: a new tab shows tanks, healers and DPS against the target, who holds which position and which jobs the core still lacks."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "what-each-team-still-needs",
                "Was jedem Team fehlt: In der Teamauswahl steht bei jedem Team, wie viele Tanks, Heiler oder DPS noch gebraucht werden.",
                "What each team still needs: the team picker shows for every team how many tanks, healers or DPS it is still looking for."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "who-is-missing-on-a-date",
                "Wer bei einem Termin fehlt: \"Besetzung\" unter jedem kommenden Termin zeigt, welche Positionen offen sind, wer vertritt und wer einspringen könnte.",
                "Who is missing on a date: \"Who's in\" under every upcoming date shows which positions are open, who covers them and who could step in."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "invitation-link-from-the-game",
                "Einladungslink jetzt auch aus dem Spiel: Wer im Team Mitglieder verwalten darf, kann ihn in der Aufstellung erstellen und mit einem Klick kopieren.",
                "Invitation links from the game too: whoever may manage members can create one in the line-up and copy it with one click."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "bis-for-crafters-and-gatherers",
                "BiS für Handwerker und Sammler: Das BiS-Fenster vergleicht jetzt auch deren Gearsets, mit HQ und den Materia in der Reihenfolge zum Schmelzen.",
                "BiS for crafters and gatherers: the BiS window now compares their gearsets too, with HQ and the materia in melding order."),
        ]),
        new ReleaseNote("1.1.0", "2026-09-13",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "reordering-gearsets-keeps-everything",
                "Umsortieren verliert nichts mehr: Dein BiS-Ziel, deine Team-Freigaben und die Verborgen-Markierung bleiben am Set, egal wohin du es in der Liste schiebst.",
                "Reordering loses nothing any more: your BiS target, your team shares and the hidden flag stay with the set wherever you move it in the list."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "crafter-and-gatherer-sets-are-sent",
                "Handwerker und Sammler kommen mit: Auch deine Sets für Zimmerer, Gärtner und alle anderen werden jetzt übertragen.",
                "Crafters and gatherers come along: your sets for Carpenter, Botanist and all the others are now synced too."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "gear-list-splits-by-role",
                "Das Ausrüstungsfenster ist nach Rollen geteilt: Kampf, Handwerker, Sammler. Innerhalb einer Gruppe bleibt deine eigene Reihenfolge.",
                "The gear window splits by role: battle, crafters, gatherers. Inside a group your own order stays."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "sets-without-a-bis-target-stay-visible",
                "Sets ohne BiS-Ziel verschwinden nicht mehr: Sie stehen mit Nummer und Namen da und sagen dir, ob es für den Job noch kein BiS gibt oder du nur keins gewählt hast.",
                "Sets with no BiS target no longer vanish: they appear with number and name, and tell you whether the job has no BiS yet or you just picked none."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "the-plugin-asks-instead-of-guessing",
                "Der neue Gearset-Abgleich: Ist unklar, welches Set in der Webapp zu welchem im Spiel gehört, fragt dich das Plugin, statt zu raten.",
                "The new gearset reconciliation: when it is unclear which set in the web app belongs to which one in game, the plugin asks you instead of guessing."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "sets-with-no-counterpart-in-game",
                "Sets, die es im Spiel nicht mehr gibt: Der Abgleich zeigt sie dir mit BiS-Ziel und Freigaben, und du entscheidest, ob sie bleiben oder weg können.",
                "Sets that are no longer in game: the reconciliation shows them with their BiS target and shares, and you decide whether they stay or go."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "the-settings-page-is-tidied-up",
                "Die Einstellungen sind aufgeräumt: Die Erklärungen liegen jetzt hinter einem Fragezeichen, und jeder Block hat eine Überschrift.",
                "The settings are tidied up: each explanation now sits behind a question mark, and every block has a heading."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "new-jobs-are-recognised",
                "Neue Jobs erkennt das Plugin von selbst: Kommt im Spiel ein Job dazu, verschwindet dein Set dafür nicht mehr aus dem Ausrüstungsfenster.",
                "New jobs are recognised on their own: when the game adds a job, your set for it no longer goes missing from the gear window."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "beastmaster-sets-are-sent",
                "Bestienbändiger wird übertragen: Die neue limitierte Klasse kommt mit, sobald du ein Set dafür angelegt hast.",
                "Beastmaster is synced: the new limited job comes along as soon as you have a gearset for it."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "sets-are-shown-side-by-side",
                "Im Abgleich stehen beide Sets nebeneinander: Für jedes Ausrüstungsteil zeigt dir eine Farbe, ob es gleich ist, nur andere Materia hat oder ein ganz anderes Teil ist.",
                "In the reconciliation both sets stand side by side: a colour on each piece tells you whether it is the same, has different materia, or is a different item."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "bis-set-numbers-were-off-by-one",
                "Die Setnummern im Ausrüstungsfenster stimmen: Bisher stand dort die Nummer des Sets darüber.",
                "The set numbers in the gear window are right: they used to name the set above the one they meant."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "when-to-send-now-covers-everything",
                "\"Beim Login\" und \"Automatisch übertragen\" gelten für alles: Vorher schalteten sie nur die Ausrüstung, Inventar und Checkliste liefen trotzdem mit.",
                "\"On login\" and \"push automatically\" cover everything: they used to switch the gear alone, while inventory and checklist ran anyway."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "language-follows-dalamud",
                "Die Sprache folgt Dalamud: Neu in den Einstellungen, und Deutsch oder Englisch kannst du weiterhin selbst wählen.",
                "The language follows Dalamud: new in the settings, and you can still pick German or English yourself."),
        ]),
        new ReleaseNote("1.0.0", "2026-07-27",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "report-a-problem-from-inside",
                "Schreib uns direkt aus dem Spiel: Thema wählen (Fehler, Vorschlag, Feedback, Sonstiges), Betreff, Text, senden — fertig. Wer du bist und wie man dir antwortet, kommt aus deiner Verbindung, du musst also weder Namen noch Adresse eintippen. Der Käfer-Knopf in der Titelleiste jedes Fensters meldet gleich mit, wo du gerade warst.",
                "Write to us from inside the game: pick a topic (bug, suggestion, feedback, something else), subject, text, send. Who you are and how to reply comes from your connection, so there is no name or address to type. The bug button in each window's title bar also says which window you were in."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "saddlebag-stock-no-longer-empties",
                "Deine Vorräte in der Chocobo-Satteltasche verschwinden nicht mehr beim Einloggen. Bisher wurden Bücher und Material auf 0 gesetzt, bis du die Satteltasche einmal geöffnet hattest. Gehilfen konnten aus demselben Grund leer gemeldet werden, ohne dass du bei ihnen warst.",
                "Your stock in the chocobo saddlebag no longer disappears when you log in. Books and materials used to read as 0 until you had opened the saddlebag once. Retainers could be reported as empty for the same reason, without you having visited them."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "version-1-0-the-plugin",
                "Version 1.0: Das Plugin verlässt die Erprobungsphase. Ausrüstungs-Abgleich, Kaufberater, Teams-Begleiter und wöchentliche Checkliste stehen — und ab hier gibt es zu jeder Neuerung eine Ankündigung statt einer stillen Aktualisierung.",
                "Version 1.0: the plugin leaves its trial phase. Gear comparison, purchase advisor, teams companion and the weekly checklist are all in place — and from here on every change is announced instead of arriving silently."),
        ]),

        new ReleaseNote("0.4.0", "2026-07-26",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "teams-companion-opt-in-your",
                "Teams-Begleiter (optional): Kalender, Mit-Pläne, Inhalte, Gruppen-Farm und FFLogs deiner Teams direkt im Spiel.",
                "Teams companion (opt-in): your teams' calendar, mit plans, content, group farm and FFLogs right in the game."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "rsvp-to-events-and-report",
                "Termine zu- und absagen sowie Abwesenheiten eintragen, ohne das Spiel zu verlassen.",
                "RSVP to events and report absences without leaving the game."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "mit-plans-as-a-timeline",
                "Mit-Pläne als Zeitstrahl: Mechaniken links, Cooldowns pro Job daneben, mit Skill-Icons und dem gewohnten Spiel-Tooltip. Phasen und Mechanik-Typen sind filterbar.",
                "Mit plans as a timeline: mechanics on the left, cooldowns per job beside them, with skill icons and the familiar in-game tooltip. Phases and mechanic types can be filtered."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "a-toast-with-a-sound",
                "Hinweis mit Ton und anklickbarem Chat-Link bei neuem Loot, Termin-Erinnerungen und neu geplanten Terminen.",
                "A toast with a sound and a clickable chat link for new loot, event reminders and newly planned events."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "group-farm-shows-for-every",
                "Die Gruppen-Farm zeigt zu jedem fehlenden Teil, woher es kommt (Savage / Tome+ / Tome), den Bezugsweg in einer Zeile und alle Wege beim Drüberfahren (Koffer, Abgabe-Teil, Händler mit Koordinaten).",
                "Group farm shows for every missing piece where it comes from (savage / Tome+ / Tome), the way to get it on one line, and every route on hover (coffer, hand-in piece, vendor with coordinates)."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "owned-gear-coffers-are-uploaded",
                "Besessene Ausrüstungs-Koffer werden mit hochgeladen, damit die Koffer-Seite im Web zeigt, wie viele du hast und wie viele Teile du sofort erstellen kannst.",
                "Owned gear coffers are uploaded too, so a coffer's web page shows how many you own and how many pieces you can make now."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "in-the-bis-window-hovering",
                "Im BiS-Fenster zeigt das Überfahren eines Teils jetzt auch 'Bezug': woher es kommt und was es kostet — wie in der Gruppen-Farm.",
                "In the BiS window, hovering a piece now also shows 'how to get it' — where it comes from and what it costs, just like the group farm."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "sourcing-is-now-shown-as",
                "Der Bezug wird jetzt als nummerierte Schritte gezeigt (Erspielen / Kaufen / Aufwerten) — bei Tome+ also 'zuerst Basis, dann aufwerten' — mit 'hast du / brauchst du' pro Schritt und 'NPC auf Karte anzeigen' per Rechtsklick.",
                "Sourcing is now shown as numbered steps (Fight / Buy / Upgrade) — so a Tome+ piece reads 'base first, then augment' — with a have/need count per step and a right-click 'Show NPC on map'."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "in-the-group-farm-each",
                "In der Gruppen-Farm steht neben jedem Mitglied, welche Materialien ihm insgesamt noch fehlen.",
                "In the group farm, each member now has a one-line summary of the materials they still need in total."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "have-need-now-counts-retainer",
                "'Hast du / brauchst du' zählt jetzt auch Gehilfen-Bestände mit (vom letzten Besuch), und 'Basis vorhanden' greift, egal ob die Basis getragen wird oder in Tasche/Gehilfe liegt.",
                "'Have / need' now counts retainer stock too (as of the last visit), and 'Base owned' applies whether the base is equipped or sitting in a bag/retainer."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "open-in-web-jumps-straight",
                "'Im Web öffnen' springt direkt auf den Plan, den Termin oder den Inhalt, den du gerade ansiehst.",
                "'Open in web' jumps straight to the plan, event or content you are looking at."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "new-purchase-advisor-what-to",
                "Neuer Kaufberater: was als Nächstes zu kaufen ist — mit Preis in Steinen, ob es jetzt oder erst in N Wochen reicht, Händler und Material pro Schritt. Dein Set als Raster wie im BiS-Vergleich, dazu deine eigene Aufstellung, die du im Spiel bearbeiten und speichern kannst.",
                "New purchase advisor: what to buy next — with its tomestone price, whether you can afford it now or in N weeks, the vendor and the material per step. Your set as a grid like the BiS view, plus your own layout, editable and saveable in game."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "in-the-bis-view-each",
                "Im BiS-Vergleich klappt unter jedem Set 'Noch nötig für dieses Set' auf: wie viele Steine die restlichen Käufe zusammen kosten (und wie viele Wochen das noch sind) sowie jedes Material und jedes Buch, das noch fehlt — inklusive der Bücher als Alternative zum Kistendrop.",
                "In the BiS view, each set folds out 'Still needed for this set': what the remaining purchases add up to in tomestones (and how many weeks that is), plus every material and raid book still missing — books included as the alternative to a coffer drop."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "this-very-page-what-s",
                "Dieser Bereich: 'Was ist neu' fasst nach jedem Update die wichtigsten Änderungen zusammen.",
                "This very page: 'What's new' sums up the important changes after each update."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "sourcing-now-speaks-your-language",
                "Bezugswege sprechen jetzt deine Sprache: Koffer, Material, Bücher, Händler, Zonen und Kampfnamen kommen aus den Spieldaten statt auf Englisch vom Server.",
                "Sourcing now speaks your language: coffers, materials, books, vendors, zones and fight names come from the game's own data instead of arriving in English."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "in-the-group-farm-your",
                "In der Gruppen-Farm steht bei deinen eigenen Charakteren der Weg vorn, den du jetzt gehen kannst: Koffer schon in der Tasche, Bücher für den Tausch beisammen, Teil längst da — statt dich zum Kampf zu schicken.",
                "In the group farm, your own characters lead with the way you can actually take now: the coffer already in your bag, the books for the trade in hand, the piece already yours — instead of being sent to fight for it."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "the-group-farm-measured-every",
                "In der Gruppen-Farm wurde der Bedarf jedes Mitglieds gegen deine eigenen Bestände gerechnet. Bei anderen steht jetzt, was das Set braucht — ihr Bestand ist für das Plugin nicht sichtbar und wird nicht mehr geraten.",
                "The group farm measured every member's remaining cost against your own stock. A teammate's row now states what the set requires — their stock is not visible to the plugin and is no longer guessed at."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "the-chat-command-is-now",
                "Der Chat-Befehl heißt jetzt /xivarsenal (vorher /bisexport) — das Plugin kann längst mehr als BiS-Export.",
                "The chat command is now /xivarsenal (was /bisexport) — the plugin long outgrew a pure BiS export."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "the-main-window-is-now",
                "Das Hauptfenster ist ein reines Menü; die Vorschau 'was wird gesendet' hat ein eigenes Fenster.",
                "The main window is now a pure menu; the 'what will be sent' preview moved into its own window."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "a-failed-team-request-now",
                "Fehlgeschlagene Team-Abrufe nennen jetzt die konkrete Ursache statt eines allgemeinen Fehlers.",
                "A failed team request now names the concrete cause instead of a generic error."),
        ]),

        new ReleaseNote("0.3.0", "2026-07-05",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "the-weekly-checklist-now-also",
                "Die Wochenliste füllt jetzt auch Unreal, das Tagebuch der Abenteuer, den normalen Raid und den Allianz-Raid automatisch.",
                "The weekly checklist now also fills Unreal, Wondrous Tails, the normal raid and the alliance raid automatically."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "sync-weekly-now-picks-up",
                "'Woche synchronisieren' holt die Raid- und Duty-Finder-Werte gleich mit, statt sie erst beim nächsten Login zu sehen.",
                "'Sync weekly' now picks up the raid and Duty Finder values too, instead of waiting for the next login."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "a-completed-wondrous-tails-book",
                "Ein abgeschlossenes Tagebuch aus der Vorwoche wird nicht mehr fälschlich als diese Woche erledigt gemeldet.",
                "A completed Wondrous Tails book from last week is no longer mis-reported as done this week."),
        ]),

        new ReleaseNote("0.2.0", "2026-07-02",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "weekly-checklist-auto-fill-opt",
                "Wochenliste automatisch füllen (optional): Steine, Sonderaufträge und die Savage-Ebenen. Es wird nur gesendet, was sicher erkannt wurde — deine manuellen Einträge bleiben unangetastet.",
                "Weekly checklist auto-fill (opt-in): tomestones, custom deliveries and the savage floors. Only values read with certainty are sent — your manual entries are never overwritten."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Improved,
                "reworked-windows-the-main-window",
                "Fenster überarbeitet: Hauptfenster als Menü mit großen Schaltflächen, Einstellungen in Reitern.",
                "Reworked windows: the main window is a menu with large buttons, settings are organised into tabs."),
        ]),

        new ReleaseNote("0.1.1", "2026-06-21",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "plugin-icon-in-the-dalamud",
                "Plugin-Symbol im Dalamud-Installer.",
                "Plugin icon in the Dalamud installer."),
            new ReleaseNoteItem(
                ReleaseNoteKind.Fixed,
                "the-repo-index-is-generated",
                "Der Repo-Index wird korrekt erzeugt, sodass Updates zuverlässig angeboten werden.",
                "The repo index is generated correctly, so updates are offered reliably."),
        ]),

        new ReleaseNote("0.1.0", "2026-06-21",
        [
            new ReleaseNoteItem(
                ReleaseNoteKind.Added,
                "first-public-release-push-gearsets",
                "Erste öffentliche Version: Gearsets an die Web-App senden, Inventar-Upload (optional) und der BiS-Vergleich im Spiel.",
                "First public release: push gearsets to the web app, inventory upload (opt-in) and the in-game BiS comparison."),
        ]),
    ];

    /// <summary>The newest release — also the version the "seen" marker is compared against.</summary>
    public static ReleaseNote Latest => All[0];

    /// <summary>Whether the newest release has not been acknowledged yet.</summary>
    /// <param name="lastSeenVersion">The version last marked as seen (may be empty/null).</param>
    /// <returns><see langword="true"/> when the user has not seen the current notes.</returns>
    public static bool HasUnseen(string? lastSeenVersion) =>
        !string.Equals(lastSeenVersion, Latest.Version, StringComparison.Ordinal);

    /// <summary>
    /// Whether the notes should open by themselves. They announce what an update changed, so a first
    /// installation stays silent: somebody seeing the plugin for the first time lived through none of
    /// it, and a wall of history is the worst possible first screen.
    /// </summary>
    /// <param name="lastSeenVersion">The version last marked as seen (may be empty/null).</param>
    /// <param name="usedBefore">
    /// Whether this installation has been used before. The caller decides what proves it; the plugin
    /// passes whether the terms were accepted, which is the first thing anybody does and therefore the
    /// one mark an upgrading user always carries and a new one never does.
    /// </param>
    /// <returns><see langword="true"/> when the notes should appear without being asked for.</returns>
    public static bool ShouldAnnounce(string? lastSeenVersion, bool usedBefore) =>
        usedBefore && HasUnseen(lastSeenVersion);

    /// <summary>Picks the text for the active language.</summary>
    /// <param name="item">The entry.</param>
    /// <param name="german">Whether German is active.</param>
    /// <returns>The localized line.</returns>
    public static string Text(ReleaseNoteItem item, bool german) => german ? item.De : item.En;
}
