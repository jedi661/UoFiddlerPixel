# Küsten-Stile (Küsten-Baukasten)

Jede `.txt` in diesem Ordner ist eine **Küstenform**. Der Küsten-Baukasten (`Core/CoastBuilder.cs`) baut sie als letzten Schritt jedes Baus:
* Dragon-Compiler: MUL-Bau, CGI-Ansicht, Live-Vorschau,
* WorldForge: Übernehmen, Ausschnitte, Selbsttest,
* Schnellleiste: „Küste bauen“ im markierten Bereich.

Die Logik stammt aus UO-Caeri (`src/Bmp/B2MRender.cs`: `PickSlot`, `PickItem`, `BuildHeights`). Sie ist in deiner Caeri-Karte nachgeprüft.
**Alle Höhen sind relativ zum Land an der Küste.** Dieselbe Küste funktioniert deshalb auf jeder Z-Ebene, zum Beispiel an einem See auf einem Plateau.

## Die Logik

1. **Uferkachel** = die Kachel am Wasser, die das Land/Wasser-Übergangs-Tile trägt.
   * **Höhe nach dem Ecken-Modell:** Eine Kachel wird zwischen ihren vier Ecken gezeichnet.
     * Liegt im Westen, Norden oder Nordwesten Land, bleibt die Uferkachel auf Land-Höhe.
     * Sonst geht sie auf den Meeresboden.
     * Die Uferkachel ist dadurch **immer gestreckt** (das Cliff), das Land bleibt flach.
   * Sie trägt **genau ein Randstück** und kein Mitte-Item. Welches, entscheidet die Lage des Landes:
     * kein gerader Land-Nachbar → **Spitze** (Land nur schräg; Reihenfolge SO, SW, NW, NO),
     * zwei gerade Nachbarn an einer Ecke → **Ecke** (S+O, S+W, N+W, N+O),
     * sonst → **Kante** (Reihenfolge S, W, N, O), zwei Varianten zufällig.
   * **Eck-Versatz (High-Küste):** Die kleinen Eck-Items rücken auf das Feld rechts unten (x+1, y+1) mit Z + 11, wenn dort Wasser ist. Dann werden sie nach den Nachbarn gezeichnet und nicht verdeckt (11 × 4 = 44 Pixel = dieselbe Stelle im Bild).
   * **Low-Küste** (Einstellung „Küstenlinie“ = Low, Stil `Caeri-Low`): Die Randstücke der Küsten unten links und unten rechts rücken ein Feld nach unten (x+1, y+1), mit derselben Höhe.
     * Betroffen sind: Kante mit Land im Norden oder Westen, Ecke N+W und die unterste Spitze (Land nur NW).
     * Das 44er-Wasser auf dem Zielfeld entfällt.
     * Wo eine verschobene Küste auf eine unverschobene Treppe trifft, gelten Caeris Anschlussregeln: rechte und linke Spitze, Treppen-Ende, Treppen-Anfang, Bucht-Ecken, große Ecke auf einer Geraden.
2. **Wasser:** Meeresboden auf Land + `SeabedDepth` (−15), Textur je Reihe vom Ufer. Darüber ein Mitte-Item (44er) auf Land + `SurfaceDepth` (−5).
   * `Rows = 0`: das ganze Meer (Caeri).
   * `Rows > 0`: nur so viele Reihen, danach Kartenwasser auf der Wasserfläche (OSI nach Carmen).
3. **Höhe des Landes:** Jedes zusammenhängende Gewässer nimmt die häufigste Land-Höhe an seinem Ufer.

## Land-Ringe und Grundhöhe

* **Land-Ringe:** Name eines Ring-Profils (`DragonData\Ringprofile`), das vor der Küste angewendet wird. Das Land fällt dann wie ein Keil zum Meer ab, z. B. `Kueste-Keil`: −8 −6 −4 −2.
  * Die Wasserhöhe bleibt auf der Land-Höhe vor dem Keil. Sie wird aus dem Land direkt hinter dem Ufer minus dem Wert seines Rings berechnet, vor und nach dem Bau gleich.
* **Grundhöhe:** leer = gemessen je Gewässer, eine Zahl = fest für alle Gewässer.

## Mitgelieferte Stile

| Datei | Form |
|---|---|
| `Caeri-High.txt` | wie UO-Caeri: ganzes Meer Sand 15 unter Land mit 44er 5 unter Land, Eck-Versatz 11 (ab Werk für Dragon und WorldForge) |
| `Caeri-Low.txt` | wie Caeri-High, aber Küstenlinie Low: Ränder unten links / unten rechts ein Feld tiefer, mit Caeris Anschlussregeln |
| `OSI-Original.txt` | wie die Original-Karte map0 (altes Dragon-Küsten-Profil): letzte Land-Reihen −3 / −1 (Land-Ringe `OSI-Ufer`), 6 Reihen Meeresboden auf −15 mit Wasser auf −5, dann Kartenwasser |
| `OSI-Carmen.txt` | 4 Reihen Meeresboden, dann Kartenwasser. **Die braunen Land-IDs je Reihe bei `RowTextures` eintragen** (hell → braun → dunkel → dunkel) |

## Neue Küstenform anlegen

* Schnellleiste ▸ **Küsten-Stil** ▸ Stil wählen ▸ Werte ändern ▸ **Speichern als …**
* Oder eine `.txt` hier kopieren und ändern.

Was sich einstellen lässt:
* Höhen relativ zum Land, Uferkachel-Modell, Eck-Versatz,
* Reihen, Texturen je Reihe, Kartenwasser,
* die Wasser-Statics je Lage (Mitte, 4 Kanten mit Varianten, 4 Spitzen, 4 Ecken).

So kann eine Küste zum Beispiel andere Randstücke bekommen, ein Lava-Ufer oder Sumpf-Wasser.

Klassische IDs (passen in die normale statics.mul) und die Caeri-IDs aus der ext.mul:

| Lage | klassisch | Caeri durchsichtig |
|---|---|---|
| Mitte | 1797–179c | 13040 |
| Kante Land N / W / S / O | 179f 17a0 / 17a3 17a4 / 17a1 17a2 / 179d 179e | 1304d 1304e / 13049 1304a / 1304b 1304c / 1304f 13050 |
| Spitze Land NW / SW / SO / NO | 17ac / 17ab / 17aa / 17a9 | 13041 / 13042 / 13043 / 13044 |
| Ecke Land S+W / S+O / N+W / N+O | 17a8 / 17a7 / 17a6 / 17a5 | 13045 / 13046 / 13047 / 13048 |

Die Caeri-Nummern laufen genau umgekehrt zu den klassischen (13041 + k ↔ 17ac − k). Durchsichtig werden die klassischen mit Schnellleiste ▸ „Wasser-Kopien anlegen“ und danach „Grafiken speichern“.

## Wo man den Stil wählt

* **Dragon:** Bau-Einstellungen ▸ 6 Küste ▸ **Küsten-Stil** (ab Werk `Caeri-High`).
  * `Dragon (alt)` = die alte Küste (Küsten-Profil, Dragon-Wasser-Statics, Küste glätten).
  * Mit einem Stil sind diese alten Schritte aus.
* **WorldForge:** Wasser ▸ Küsten-Art „Küsten-Baukasten“ (ab Werk; alte Projekte werden beim Laden umgestellt) und ▸ **Küsten-Stil**.
* **Schnellleiste:** Küsten-Stil (für „Küste bauen“).

Hinweis zur Low-Küste: Wird eine schon gebaute Low-Küste noch einmal gebaut oder geprüft (Schnellleiste), erkennt der Baukasten die Wasserfelder ohne 44er an ihrem Randstück und der Meeresboden-Textur. Ist der Strand aus derselben Textur wie der Meeresboden (Sand auf Sand), können dabei einzelne Felder kippen. Beim Bau über Dragon / WorldForge tritt das nicht auf.
