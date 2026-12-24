# Kaufberater: ein Teil, das schon im Besitz ist, wird noch einmal zum Kauf empfohlen

Auftrag für das Webseiten-Repository. Gefunden am 2026-12-24 beim Test von Plugin 2.0 gegen Dev, durch Lesen
des Codes auf Stand `2083a3b6` eingegrenzt. Am Plugin ist dafür nichts zu ändern.

## Was zu sehen ist

Set `#14 MNK`, Platz Body. Das Ziel ist „Augmented Bygone Brass Jacket of Striking“. Getragen wird ein Teil mit
Stufe 660, das Basisteil „Bygone Brass Jacket of Striking“ (780) ist schon im Besitz.

- Das Raster im Plugin sagt richtig: „You own it“.
- Der erste Schritt vom Server sagt: „Buy: Bygone Brass Jacket of Striking, 825 tomestones, now“.

Der Spieler würde 825 Steine für ein Teil ausgeben, das er schon hat. Der falsche Kauf zählt auch in der
Warteschlange mit: Die Schuhe (495) stehen auf „in one week“. Ohne ihn reichen 1766 Steine für Beine und Schuhe.

## Ursache

`AdvisorEngine` prüft den Besitz nur für das Zielteil selbst (`openSlots`, `owns` = BiS in `$ownedPieces`). Bei den
Zwischenteilen zählt nur, was getragen wird:

1. Zweig `AugTome`: `elseif ($base !== null && $worn !== $base)` führt zu `buy`, auch wenn `$base` im Besitz ist.
2. Die Brücke aus `bestBridge()`: Liegt sie schon in der Tasche, wird sie trotzdem gekauft oder aufgewertet.
   `materialNeeds()` behandelt genau diesen Fall schon richtig („already worn or in the bag is finished“).
3. `targetNeeds()`: Die Steine entfallen nur, wenn das Basisteil getragen wird, nicht wenn es im Besitz ist.

## Was gelten soll

Ein Teil im Besitz wird nie zum Kauf empfohlen und nie mit Steinen berechnet.

- Basisteil im Besitz, Material vorhanden: `augment` auf das Zielteil.
- Basisteil im Besitz, Material fehlt, Basisteil besser als das getragene: `equip` auf das Basisteil, `final` ist das
  Zielteil, `cost` 0.
- Basisteil im Besitz, Material fehlt, Basisteil nicht besser als das getragene: `augment` auf das Zielteil, das
  fehlende Material steht dabei. Kein `equip` auf ein schwächeres Teil.
- Brücke im Besitz, aber nicht getragen: `equip` auf die Brücke, ebenfalls nur, wenn sie besser ist.
- `targetNeeds()`: keine Steine für ein Basisteil im Besitz, das Material bleibt.

Der Vergleich mit dem Extrem-Teil (`trial`) bleibt, wie er ist: Ist es besser als das Basisteil, gewinnt es.

Alle nötigen Werte (`equip`, `augment`, `final`) gibt es im Vertrag schon. Die Antwort behält ihre Form.

## Tests in `AdvisorEngineTest`

Je ein Test für die fünf Punkte oben, dazu einer für die Warteschlange: Ein Basisteil im Besitz verbraucht kein
Guthaben, ein späterer Kauf rückt dadurch nach vorn. Bestehende Tests bleiben unverändert grün.
