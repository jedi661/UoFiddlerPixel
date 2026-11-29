# Auswertung: UO-Caeri-Render `map_render_20261127_205103_1448x1448`

Diese Karte hat der Besitzer am 29.11.2026 geschickt. Die Dateien waren:
* `.uop` – die Karte, map0
* `.staidx.mul`
* `.statics.mul` – leer
* `.statics.ext.mul` – 19 MB

Ausgewertet wurde mit eigenem Code (wftest `caeri` / `caeri2` / `caeri3` / `caeri4`).
Die Beispiel-Ausschnitte liegen in `Kueste/Caeri_*`, `Insel/Caeri_*` und `Berg/Caeri_*`.

## Dateiformat `statics.ext.mul` (Caeri, für Item-IDs über 0xFFFF)

* Kopf, 32 Bytes: `"UOSX"`, Version 1, `0x00010000`, Anzahl Einträge (hier 1 593 725), Satzlänge 12, dann Nullen.
* Satz, 12 Bytes: `x` (uint16), `y` (uint16), `z` (sbyte), 3 Bytes 0 (Hue?), `id` (uint32).
* `staidx.mul` hat nur leere Einträge (−1). Alle Statics stehen in der ext-Datei.

## Höhen

| Was | Z | Anzahl Tiles |
|---|---|---|
| Land (Grundhöhe) | **−50** | 502 345 |
| Meeresboden (das ganze Meer) | **−65** = Land − 15 | 1 593 106 |
| Wasser-Items | **−55** = Land − 5 | 1 593 358 |
| verschobene Eck-Items | **−44** = −55 + 11 | 367 |
| Berge | −46 … 43 | 1 253 |

**Es gibt kein Kartenwasser.** Das ganze Meer ist Sand 0016–0019 auf −65 mit dem durchsichtigen Mitte-Item 0x13040 auf −55 darüber.
Uferkacheln (Übergangs-Texturen 0335–0340, 008d–0099, 01c5, 0187 …) liegen fast alle auch auf −65. Nur 501 bleiben auf −50.
Das Land wird **nicht** abgesenkt. Weil die erste Wasser-Reihe direkt 15 tiefer liegt, wird die Land-Kachel davor gestreckt gezeichnet (das „Cliff“).

## Welches Wasser-Item wo liegt

Alle Items liegen auf der **ersten Wasser-Kachel** neben dem Land. Ausgewählt werden sie danach, auf welchen der 8 Nachbarn Land liegt:

| Item | Land beim Feld | Art |
|---|---|---|
| 13040 | kein Land | Mitte (44er) |
| 1304d / 1304e | N (+ NO / NW) | Kante, zwei Varianten |
| 13049 / 1304a | W (+ SW / NW) | Kante |
| 1304b / 1304c | S (+ SO / SW) | Kante |
| 1304f / 13050 | O (+ NO / SO) | Kante |
| 13041 | nur NW | Spitze |
| 13042 | nur SW | Spitze |
| 13043 | nur SO | Spitze |
| 13044 | nur NO | Spitze |
| 13045 | S + SW + W (+ NW / SO) | Ecke |
| 13046 | O + SO + S (+ NO / SW) | Ecke |
| 13047 | N + NW + W (+ NO / SW) | Ecke |
| 13048 | N + NO + O (+ NW / SO) | Ecke |

Weitere Beobachtungen:
* Die Ecken 13045 und 13048 liegen zum Teil auf dem Feld (x+1, y+1) mit Z −44. Das ist Caeris Trick für die Zeichenreihenfolge: 129 + 61 + 51 Stück bei 13045, 102 + 24 bei 13048.
* An schrägen Küsten entsteht eine Treppe aus Ecke und Spitze, zum Beispiel 47 / 41 im Beispiel `Caeri_Kueste_Ecken_Spitzen_01`.

## Was WorldForge / Dragon daraus übernimmt

* **OSI-Küste, Voreinstellung „Caeri (ganzes Meer)“** (Schnellleiste ▸ OSI-Einstellungen, oder „Meeresboden-Reihen“ = 0):
  * Das ganze Meer wird Sand auf −15 mit 44er auf −5, ohne Kartenwasser.
  * Die letzte Land-Reihe wird auf −15 abgesenkt und trägt die Randstücke.
  * Geometrisch ist das dieselbe Küste wie bei Caeri: Die abgesenkte Reihe wird zur ersten Wasser-Reihe, nur eine Kachel weiter innen.
* Die Randstücke kommen aus der CentrED-Tabelle (klassische IDs 179d–17ac, die passen in die normale statics.mul). Durchsichtig werden sie mit „Wasser-Kopien anlegen“.
* **Offen:** die genaue Zuordnung Caeri-Item ↔ klassische ID.
  * Dafür bräuchte ich Caeris `Skripte/ItemTransition-Translucent.txt` und `ItemTransition-Water.txt`.
  * Beide haben dieselben Reihen / Positionen / Extras, nur andere IDs. Damit lassen sich Caeri-Karten 1:1 ins Studio laden und auch dort die Kacheln mit Wasser-Items wie bei Caeri belegen (statt der abgesenkten Land-Reihe).

## Berge (laut Besitzer noch nicht ausgebaut)

* 1 253 Tiles über der Grundhöhe, Fels 022c–023c, Z −46 bis 43.
* 356 Stufen über 10 Z zum östlichen Nachbarn, die größte ist 44. Das zeigt sich im Client als schwarze Streifen.
* Für Beispiele lieber eine ausgebaute Bergstelle speichern, mit „Beispiel speichern“ aus der Schnellleiste.
