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
| `OSI-Carmen.txt` | 4 Reihen Meeresboden hell → braun → dunkel → dunkel (die braunen IDs der Original-Karte, siehe unten), dann Kartenwasser |
| `OSI-Map0.txt` | wie die Original-Karte map0 (aus zwei Bereichs-Auswertungen der echten map0): Land-Ringe `OSI-Ufer`, 6 Reihen brauner Meeresboden auf −15 mit 44er auf −5, äußerer Rand steigt auf −5, Kartenwasser am Rand mit 1796 auf −5 und +5 |

## Der braune OSI-Meeresboden (map0)

Ausgewertet aus der echten map0 (Sandküste x 11–63 / y 13–54, Grasküste x 2076–2110 / y 2735–2774). Alle Tiles „NoName“, Impassable, Textur 004c.

* **Ring 1** (hell, direkt am Ufer). Die Lage zeigt, wo das Ufer liegt:

  | Lage | IDs |
  |---|---|
  | Kante N / O / S / W | 0050 / 0051 / 0052 / 0053 |
  | Ecke N+W / N+O / O+S / S+W | 004c / 004d / 004e / 004f |
  | Spitze NW / NO / SO / SW | 0054 / 0055 / 0056 / 0057 |

* **Ring 2** (braun). Die Lage zeigt, wo die dunkle Füllung liegt:

  | Lage | IDs |
  |---|---|
  | Kante N / O / S / W | 005e / 005f / 005c / 005d |
  | Ecke N+W / N+O / O+S / S+W | 0062 / 0063 / 0060 / 0061 |
  | Spitze NW / NO / SO / SW | 005a / 005b / 0058 / 0059 |

* **Füllung** (dunkel): 0064.
* **Nur abgeleitet:** 0052, 004f, 0057, 005e, 0063 und 005b kamen in den beiden Ausschnitten nicht vor. Sie folgen aus der Nummernfolge der anderen.
* **Rand zum Kartenwasser:**
  * Meeresboden-Felder mit Kartenwasser im W / N / NW liegen auf −5 (Ecken-Modell).
  * Kartenwasser mit Meeresboden im N oder W trägt 1796 zweimal (−5 und +5).
* Die braune Zone ist bei OSI etwa 6 Reihen breit, an manchen Stellen bis 14.

Einstellungen dafür (Abschnitt „3 Meeresboden“): **Übergangs-Ringe**, **Äußeren Rand anheben**, **Kartenwasser-Rand** und **Kartenwasser-Rand (Z)**.

## Neue Küstenform anlegen

* Schnellleiste ▸ **Küsten-Stil** ▸ Stil wählen ▸ Werte ändern ▸ **Speichern als …**
* Oder eine `.txt` hier kopieren und ändern.

Was sich einstellen lässt:
* Höhen relativ zum Land, Uferkachel-Modell, Eck-Versatz,
* Reihen, Texturen je Reihe, Übergangs-Ringe, Kartenwasser und dessen Rand,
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
* **Schnellleiste:** Küsten-Stil (für „Küste bauen“). Der Dialog zeigt rechts eine **Test-Insel** mit dem Stil (echte Ansicht, Mausrad = Zoom),
  einen **Schnitt** durch die Insel (Land, Meeresboden, Wasserhöhe) und **in Worten, was der Stil macht** und wofür er gut ist.
  Eine geänderte Einstellung ist sofort auf der Test-Insel zu sehen (gespeichert erst mit „Speichern“).

## Stile mischen (Küsten-Bereiche)

Ein Strand mit Low-Küste, eine Insel wie die OSI-Karte, der Rest Caeri-High – das geht mit **Küsten-Bereichen**:

1. In der CGI-Ansicht einen Bereich markieren (Bereich aufziehen, Lasso oder Zauberstab – genommen wird das umgebende Rechteck).
2. Schnellleiste ▸ **Küsten-Bereiche** (Insel mit zwei farbigen Rahmen) ▸ Stil wählen ▸ „Markierten Bereich hinzufügen“.
   Oder im Küsten-Stil-Dialog „Für markierten Bereich“.
3. „Küste bauen“ – jeder Bereich bekommt seinen Stil, alles andere den **Standard-Stil**. Strg+Z nimmt alles in einem Schritt zurück.

* Die Bereiche stehen als **farbige Rahmen mit Stil-Namen** in der Karte (jeder Stil hat seine feste Farbe, auch in der Liste und in der Vorschau).
  Abschalten: Haken „Bereiche in der Karte zeigen“.
* Rechts im Fenster: Test-Insel, Schnitt und Erklärung des gewählten Stils – so sieht man den Unterschied vor dem Bau.
* Überlappen sich Bereiche, gewinnt der **untere** in der Liste (▲ / ▼). „= Markierung“ setzt einen Bereich auf die aktuelle Markierung.
* „Küste prüfen“ prüft jede Kachel nach dem Stil ihres Bereichs.
* Gespeichert je Karte neben den MUL-Dateien: `map<N>.kuesten-bereiche.txt` (Karte im Speicher: `WorldForge\kuesten-bereiche-<B>x<H>.txt`):
  ```
  Standard = Caeri-High
  Bereich = 120 340 60 40 OSI-Map0      // x y Breite Höhe Stil
  ```
* So passen die Stile an den Grenzen zusammen: Das Wasser wird einmal mit den Regeln **aller** beteiligten Stile erkannt, die Grundhöhe eines
  Gewässers wird mit dem Ring-Wert des Stils jeder Uferkachel gemessen, erst laufen die Land-Ringe aller Stile, dann die Küsten.
  Jeder Stil ändert nur die Kacheln seines Bereichs. Ein zweiter Bau ändert nichts (getestet: alle 12 Paare der 4 Stile, je 40 Inseln, Prüfen ohne Befund).
* Stil wechseln auf einer **schon gebauten** Küste geht, Prüfen ist danach sauber. Aber: Land-Ringe senken nur (ein Wechsel weg von OSI-Map0 hebt den Keil
  nicht wieder an), und ein Meeresboden außerhalb der Reihen bleibt Meeresboden. Ganz genau wie neu gebaut wird es auf der Rohkarte.
* Die Bereiche gelten überall – je Ort mit dem **Kontextmenü „Küste (Küsten-Stil)“** (Rechtsklick):
  * **CGI-Ansicht:** markieren ▸ Rechtsklick ▸ Küste ▸ „Küsten-Stil für die Auswahl“ ▸ Stil. Danach „Küste bauen“ (Schnellleiste).
  * **Karten-Editor (Farbkarte):** mit dem Werkzeug „Auswahl“ ein Rechteck ziehen ▸ Rechtsklick ▸ Küste ▸ Stil. Die Bereiche stehen als
    farbige Rahmen auf der Farbkarte und liegen neben ihr als `<karte>.kuesten-bereiche.txt`. **Jeder Bau** dieser Karte nimmt sie
    (MUL-Bau, CGI-Ansicht aktualisieren, Ausschnitte).
  * **WorldForge:** Strg+Ziehen markiert ▸ Rechtsklick ▸ Küste ▸ Stil. Die Bereiche stehen im Projekt und als Rahmen in der Vorschau.
    Sie wirken bei der Küsten-Art **„Küsten-Baukasten“**; bei der Übernahme in den Karten-Editor gehen sie mit.
  * „Küsten-Bereich hier entfernen“ (Rechtsklick in einen Rahmen) nimmt ihn wieder heraus.
* **Test-Insel:** dieselbe 48×48-Insel wie in der Vorschau (links Wiese, rechts Sand, Bucht, Landzunge) in die Karte zeichnen:
  * eigener Knopf **„Küste / Test-Insel“** in der Werkzeugleiste des Karten-Editors und von WorldForge – Stil wählen, ansehen, „Test-Insel … zeichnen“;
  * im Fenster Küsten-Bereiche (Schnellleiste) der Knopf „Test-Insel mit diesem Stil in die Karte“;
  * oder Rechtsklick ▸ Küste ▸ „Test-Insel hier zeichnen“ – nur die Insel oder mit einem Küsten-Bereich des gewählten Stils.
  Die Insel liegt in der Mitte der sichtbaren Karte (bzw. an der Maus). Strg+Z nimmt sie zurück. Im Karten-Editor zeigt „CGI-Ansicht aktualisieren“
  die gebaute Küste, in der CGI-Ansicht wird sie gleich gebaut, in WorldForge ist sie ein Element „Insel“ (ohne Berge, Flüsse, Städte).

Hinweis zur Low-Küste: Wird eine schon gebaute Low-Küste noch einmal gebaut oder geprüft (Schnellleiste), erkennt der Baukasten die Wasserfelder ohne 44er an ihrem Randstück und der Meeresboden-Textur. Ist der Strand aus derselben Textur wie der Meeresboden (Sand auf Sand), können dabei einzelne Felder kippen. Beim Bau über Dragon / WorldForge tritt das nicht auf.
