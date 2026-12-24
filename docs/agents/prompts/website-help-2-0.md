# Webseite auf das Plugin 2.0 bringen: Hilfe, Bilder, Plugin-Seite, Einführung

Auftrag für das Webseiten-Repository. Texte und Bilder sind fertig (2026-12-24, geprüft mit Plugin 2.0.0). Der Betreiber
bringt **zuerst die Webseite** auf den neuen Stand, das Plugin 2.0.0 folgt direkt danach.

## Quelle

`C:\Users\User\Documents\ClaudeCode\FF14\Dalamud\Eorzea-Arsenal-Plugin\docs\help\abgabe`, nur lesen:

- `texte\<topic>.de.html` und `texte\<topic>.en.html`: 24 Dateien, der ganze `body_html` je Artikel und Sprache.
- `bilder\*.png`: 84 Bilder, fertig zugeschnitten, markiert und unkenntlich gemacht.

Andere Ordner daneben nicht verwenden, dort liegen Rohbilder mit echten Namen. Im Plugin-Repository nichts ändern.

## 1. Hilfeartikel

In `db/seed/help-bundle.json` für diese zwölf Artikel `body_html` durch den neuen Text ersetzen, Deutsch und Englisch,
unverändert übernehmen: `geraete-kopplung`, `plugin-was-gesendet-wird`, `plugin-sync`, `plugin-gear-bis`,
`plugin-kaufberater`, `plugin-zuordnen`, `plugin-ziele`, `plugin-ziele-rechtsklick`, `plugin-relikte`, `plugin-teams`,
`plugin-einstellungen`, `plugin-melden`.

`title`, `sort`, `access`, `category` und `views` bleiben. `summary` und `keywords` bleiben, außer hier:

| Artikel | Feld | Neu |
|---|---|---|
| `plugin-sync` de | `summary` | Das Hauptfenster, die Schnellsuche, das Starter-Symbol, die Vorschau, das Log und die Befehle des Plugins. |
| `plugin-sync` en | `summary` | The plugin's main window, the quick search, the launcher icon, the preview, the log and the commands. |
| `plugin-sync` de | `keywords`, ergänzen | hauptfenster übersicht schnellsuche lupe starter-symbol |
| `plugin-sync` en | `keywords`, ergänzen | main window overview quick search magnifier launcher icon |
| `plugin-einstellungen` de | `summary` | Die fünf Reiter der Plugin-Einstellungen: Übertragung, Anzeige, Teams, Charaktere, Verbindung. |
| `plugin-einstellungen` de | `keywords`, ergänzen | übertragung anzeige charaktere verbindung durchsuchen |
| `plugin-einstellungen` en | `keywords`, ergänzen | search |

Die übrigen Artikel erwähnen das Plugin nur allgemein. Sie sind durchgesehen und stimmen weiter.

## 2. Bilder

1. Die 84 Bilder nach `public/assets/help/img/` legen, gleiche Namen überschreiben. Es gibt sie nur auf Englisch, beide
   Sprachen zeigen dasselbe Bild (`<id>.png`).
2. **Bleiben, wie sie sind** (sie zeigen die Webseite oder den Installer): `geraete-kopplung-3`, `-5`, `-6`,
   `plugin-sync-1`, `plugin-sync-2`, `api-keys-2`.
3. **Löschen**, kein Artikel zeigt sie danach mehr: `geraete-kopplung-1`, `plugin-config-5`, `plugin-goals-2`, `-9`, `-10`,
   `-11`, `plugin-goals-menu-4`, `-8`, `-9`, `plugin-sync-6`, `plugin-teams-13`, `-16`, `-21`.
4. In `tools/help-shots/recipes/plugin.json`:
   - die 13 gelöschten Einträge entfernen,
   - zehn neue mit `"manual": true` anlegen: `plugin-config-9`, `plugin-gear-bis-14`, `plugin-purchase-advisor-5`,
     `plugin-relics-4`, `-5`, `plugin-sync-7`, `-8`, `-9`, `plugin-teams-23`, `-24`,
   - bei den 84 neuen Bildern im `note` „plugin 1.3.0“ durch „plugin 2.0.0“ ersetzen.

## 3. Einführung (Tour)

Sie zeigt `geraete-kopplung-2` und `plugin-gear-bis-1` mit, beide Bilder sind neu und passen. Zwei Texte in
`public/assets/js/i18n.js` nennen aber Beschriftungen, die es im Plugin nicht mehr gibt:

| Schlüssel | Deutsch | Englisch |
|---|---|---|
| `tutCharPlugin` | Installiere das Plugin über die Drittanbieter-Quelle und öffne es. Bestätige den Hinweis, dann bist du in den Einstellungen. | Install the plugin from the third-party source and open it. Confirm the notice, and you are in its settings. |
| `tutCharPair` | Im Plugin auf „Verbinden“ drücken. Dein Browser öffnet diese Seite mit dem Code, und du bestätigst ihn hier in deinem Konto. Danach überträgt das Plugin dein Gear von selbst. | Press "Connect" in the plugin. Your browser opens this site with the code, and you confirm it here in your account. From then on the plugin sends your gear by itself. |

## 4. Plugin-Seite (`/plugin`)

Die Texte in `i18n.js` sind älter als vieles, was das Plugin kann, nennen einen Knopf, der nicht so heißt, und sagen, es
werde nur übertragen, was man selbst auslöst. Nach dem Verbinden überträgt das Plugin aber von selbst.

| Schlüssel | Deutsch | Englisch |
|---|---|---|
| `pluginFeatPush` | Überträgt deine Gearsets von selbst, für alle Klassen. | Sends your gearsets by itself, for every job. |
| `pluginFeatBis` | Gear vs BiS im Spiel: Du siehst sofort, was noch fehlt, und der Kaufberater sagt dir den nächsten Schritt. | Gear vs BiS in the game: see at once what is missing, and the purchase advisor names the next step. |
| `pluginFeatInv` | Hält Besitz, Währungen und Sammlung aktuell, damit die Webseite abhaken kann, was du schon hast. | Keeps your items, currencies and collection up to date, so the website can tick off what you already have. |
| `pluginFeatTeams` (neu, vierter Punkt der Liste in `views/plugin.js`) | Ziele, Relikte und deine Teams im Spiel, mit Terminen, Aufstellung, Mit-Plan und Farm. | Goals, relics and your teams in the game, with events, line-up, mit sheet and farm. |
| `pluginTos`, nur der letzte Satz | Übertragen wird erst, wenn du das Plugin verbunden hast, danach von selbst. Was, stellst du im Plugin ein. | Nothing is sent until you have connected the plugin, after that it happens by itself. You choose in the plugin what is sent. |
| `pluginConnectAutoHint` | Der einfachste Weg: Klicke in den Einstellungen des Plugins auf „Verbinden“. Das Plugin öffnet die Webseite mit einem fertigen Code, den du nur noch bestätigst. Kein Kopieren, kein Schlüssel. | The easiest way: click "Connect" in the plugin's settings. The plugin opens the website with a ready-made code, and you just confirm it. No copying, no key. |

## 5. „Was ist neu“

Keinen eigenen Eintrag zu Plugin 2.0 schreiben und keinen, der 2.0 ankündigt. Die Neuigkeiten des Plugins kommen von
selbst aus dessen Repository, sobald 2.0.0 veröffentlicht wird.

## 6. Prüfen

- `php tools/ci/check-help-images.php` und die übrigen Prüfungen des Repositorys sind grün.
- Jeder interne Link in den zwölf Artikeln hat ein Ziel, beide Sprachen zeigen dieselben Bilder.
- Im Repository kommen „Über Browser verbinden“, „Connect via browser“ und „Mit Eorzea Arsenal verbinden“ als
  Beschriftung eines Knopfs im Plugin nicht mehr vor.
- Die zwölf Artikel, die Tour und die Plugin-Seite einmal auf Deutsch und Englisch ansehen, auch schmal wie am Handy.

## 7. Abschluss

Nach den Regeln des Webseiten-Repositorys arbeiten (eigener Branch, nichts mit laufender Arbeit mischen, vor CI, Merge und
Veröffentlichung fragen). Zum Schluss den Betreiber daran erinnern, das Hilfe-Bundle nach dem Ausrollen auf Dev und Live zu
importieren, sonst bleiben die alten Artikel stehen. Melden, sobald Live fertig ist: Dann wird das Plugin veröffentlicht.
