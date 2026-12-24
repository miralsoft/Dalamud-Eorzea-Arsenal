# Hilfe der Webseite: die Plugin-Artikel auf 2.0 bringen

Auftrag für das Webseiten-Repository. Texte und Bilder sind fertig (2026-12-24, geprüft mit Plugin 2.0.0 und
ArsenalUI 1.3.0).

## Was zu tun ist

1. Für jeden Artikel der Liste `body_html` in `db/seed/help-bundle.json` durch den neuen Text ersetzen, Deutsch und
   Englisch. `topic`, `title` und `summary` bleiben.
2. Die 84 Bilder nach `public/assets/help/img/` legen, gleiche Namen werden überschrieben. Es gibt sie nur auf
   Englisch; beide Sprachen zeigen dasselbe Bild.
3. Bilder löschen, auf die danach kein Artikel mehr verweist (Liste unten, vorher im ganzen Bundle und im Code prüfen).
4. Prüfen: jedes `img` in den Artikeln hat eine Datei, jeder interne Link ein Ziel, beide Sprachen haben dieselben Bilder.
5. Erst auf Live bringen, wenn das Plugin 2.0.0 veröffentlicht ist, vorher beschreibt die Hilfe eine Oberfläche, die
   noch niemand hat.

## Quelle

`C:\Users\User\Documents\ClaudeCode\FF14\Dalamud\Eorzea-Arsenal-Plugin\docs\help`, nur lesen:
`texte\<topic>.de.html` und `.en.html`, `bilder\fertig\*.png`. Den Ordner `bilder\roh` nicht verwenden, dort sind Namen
zu sehen.

## Artikel

`geraete-kopplung`, `plugin-was-gesendet-wird`, `plugin-sync`, `plugin-gear-bis`, `plugin-kaufberater`,
`plugin-zuordnen`, `plugin-ziele`, `plugin-ziele-rechtsklick`, `plugin-relikte`, `plugin-teams`,
`plugin-einstellungen`, `plugin-melden`.

## Bilder

- **Bleiben, wie sie auf der Webseite sind** (sie zeigen die Webseite oder den Installer, nicht das Plugin):
  `geraete-kopplung-3`, `-5`, `-6`, `plugin-sync-1`, `plugin-sync-2`.
- **Neue Namen:** `plugin-config-9`, `plugin-gear-bis-14`, `plugin-purchase-advisor-5`, `plugin-relics-4`, `-5`,
  `plugin-sync-7`, `-8`, `-9`, `plugin-teams-23`, `-24`.
- **Fallen weg:** `geraete-kopplung-1`, `plugin-config-5`, `plugin-goals-2`, `-9`, `-10`, `-11`, `plugin-goals-menu-4`,
  `-8`, `-9`, `plugin-sync-6`, `plugin-teams-13`, `-16`, `-21`. `plugin-config-5` liegt noch in `bilder\fertig`, wird
  aber nicht übernommen.
