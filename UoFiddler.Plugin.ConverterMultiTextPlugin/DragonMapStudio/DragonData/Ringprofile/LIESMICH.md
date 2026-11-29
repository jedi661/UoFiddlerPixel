# Ring-Profile

Jede `.txt` in diesem Ordner ist ein **Ring-Profil**: Höhen in Ringen um eine Kante.
Schnellleiste ▸ **Ring-Profil** (wählen, Werte ändern, speichern, „Speichern als …“, auf die Auswahl anwenden) und ▸ **Ringe anwenden**.

## Arten (`Mode`)

| Art | Ringe | Beispiel |
|---|---|---|
| `CoastLand` | auf dem Land, vom Wasser nach innen (Ring 1 = Reihe am Wasser) | Küste fällt wie ein Keil zum Meer ab |
| `CoastSea` | auf dem Meeresboden, vom Ufer hinaus | Meeresboden in Stufen |
| `Region` | in der gezeichneten Region, vom Rand nach innen | Berg aus der Grashöhe ansteigend, Plateau, Krater |

## Werte

* `Heights`: ein Wert je Ring vom Rand aus, z. B. `-8 -6 -4 -2` (Keil) oder `4 9 15 22 30` (Berg). `3x-2` = dreimal −2.
* Ist `Heights` leer, gilt `Rings` × `Step`:
  * Küste: 4 × 2 ergibt −8 −6 −4 −2.
  * Region: 5 × 4 ergibt +4 +8 +12 +16 +20.
* `RowsPerRing`: Breite eines Rings in Reihen (Kacheln).
* `Reference`: leer = gemessen, eine Zahl = feste Höhe.
  * Küste: die häufigste Höhe gleich hinter dem letzten Ring.
  * Region: das Land rund um die Region.
* **Alle Werte gelten relativ zur Bezugshöhe, also auf jeder Z-Ebene.**
* `Apply`:
  * `LowerOnly`, nur senken (Keil): Wo das Land schon tiefer liegt, bleibt es so.
  * `RaiseOnly`, nur heben (Berg).
  * `Set`, genau setzen.
* `MoveStatics`: Pflanzen, Deko und Bauten gehen mit dem Land mit. Wasser-Statics bleiben.
* `Textures`: nur Kacheln mit diesen Land-IDs, z. B. Fels für Berge. Bereiche mit `-` sind erlaubt.

## Region

* Mit dem Lasso oder Zauberstab gezeichnet: Nur diese Kacheln ändern sich.
* Sonst der mit „Bereich“ markierte Teil.
* Sonst die ganze Karte (das wird vorher gefragt).

## Zusammen mit der Küste

* Im **Küsten-Stil** unter **Land-Ringe** ein Profil eintragen, z. B. `Kueste-Keil`. Dann fällt das Land zuerst in Ringen ab, danach baut der Küsten-Baukasten die Küste. So läuft es im Dragon-Bau, in WorldForge und bei „Küste bauen“.
* Die Wasserhöhe bleibt auf der Land-Höhe vor dem Keil.
* `OSI-Original` (Küsten-Stil) nutzt `OSI-Ufer` (−3, −1) wie die Original-Karte.
* Ein Ring-Profil allein (Schnellleiste „Ringe anwenden“) ändert nur Höhen. Danach „Küste bauen“, damit die Wasser-Statics wieder passen.

## Zusammen mit WorldForge

* Korrektur-Lauf ▸ **Berg-Ringprofil**: Die Berg-Höhen je Ring werden aus einem Profil gelesen, z. B. `Berg-Ringe`.
* Ring-Profile stehen auch in der **Automatik-Liste** der Schnellleiste. Mit „Bei WorldForge“ ✔ laufen sie nach jedem Bau.

## Mitgeliefert

`Kueste-Keil` (−8 −6 −4 −2), `Kueste-Keil-sanft` (−6 … −1), `OSI-Ufer` (−3 −1), `Meeresboden-Stufen` (−15 … −23, Art Meer), `Berg-Ringe` (4 9 15 22 30 38 46 54 62 70, nur heben), `Berg-Fels` (nur Fels 022c–023c; eigene Fels-IDs eintragen).
