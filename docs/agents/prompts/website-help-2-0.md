# Hilfe der Webseite: die Plugin-Artikel auf 2.0 bringen (Entwurf, noch nicht abgeben)

Auftrag für das Webseiten-Repository. Er wird fertig, sobald die letzten Bilder da sind (Liste unten). Die Texte
stehen bis dahin fest, solange ArsenalUI 1.3.0-preview.17 keine Beschriftung ändert.

## Was zu tun ist

1. Für jeden Artikel der Tabelle `body_html` in `db/seed/help-bundle.json` durch den neuen Text ersetzen, Deutsch und
   Englisch. `topic` bleibt, `title` und `summary` bleiben, wo unten nichts anderes steht.
2. Die Bilder nach `public/assets/help/img/` legen, gleiche Namen werden überschrieben. Es gibt sie nur auf Englisch;
   beide Sprachen zeigen dasselbe Bild.
3. Bilder löschen, auf die danach kein Artikel mehr verweist (Liste unten, vorher im ganzen Bundle prüfen).
4. Prüfen: jedes `img` in den Artikeln hat eine Datei, jeder interne Link ein Ziel, beide Sprachen haben dieselben Bilder.
5. Erst mit dem Plugin 2.0 auf Live bringen, vorher beschreibt die Hilfe eine Oberfläche, die noch niemand hat.

## Quelle

`C:\Users\User\Documents\ClaudeCode\FF14\Dalamud\Eorzea-Arsenal-Plugin\docs\help`, nur lesen:
`texte\<topic>.de.html` und `.en.html`, `bilder\fertig\*.png`.

## Artikel

| topic | Stand |
|---|---|
| `geraete-kopplung` | fertig |
| `plugin-was-gesendet-wird` | fertig |
| `plugin-sync` | fertig |
| `plugin-gear-bis` | fertig |
| `plugin-kaufberater` | Text fertig, alle Bilder kommen neu |
| `plugin-zuordnen` | fertig |
| `plugin-ziele` | fertig |
| `plugin-ziele-rechtsklick` | fertig |
| `plugin-relikte` | fertig |
| `plugin-teams` | Text fertig, einzelne Bilder kommen neu |
| `plugin-einstellungen` | Text fertig, `plugin-config-7` fehlt |
| `plugin-melden` | Text fertig, `plugin-whats-new-1` kommt neu |

## Bilder

- **Bleiben, wie sie auf der Webseite sind** (sie zeigen die Webseite oder den Installer, nicht das Plugin):
  `geraete-kopplung-3`, `-5`, `-6`, `plugin-sync-1`, `plugin-sync-2`.
- **Fallen weg:** `geraete-kopplung-1`, `plugin-config-5`, `plugin-goals-2`, `-9`, `-10`, `-11`, `plugin-goals-menu-4`,
  `-8`, `-9`, `plugin-sync-6`, `plugin-teams-13`, `-16`, `-21`.
- **Noch offen:** `plugin-purchase-advisor-1` bis `-5`, `plugin-teams-22`, `plugin-config-7`, `plugin-whats-new-1` und was
  nach preview 17 anders aussieht.
