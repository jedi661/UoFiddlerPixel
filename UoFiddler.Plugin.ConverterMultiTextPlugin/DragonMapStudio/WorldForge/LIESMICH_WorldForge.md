# WorldForge – Welt-Generator für Dragon Map Studio

WorldForge baut ganze Ultima-Online-Welten in **Phasen**. Das Vorbild ist der Ablauf aus dem Video
„CentrED_Wizard: Building a world – step by step making of the Sundered Sea“:

1. Grob-Gelände
2. Übergänge
3. Wasser
4. Wege und Orte
5. Bewuchs
6. Höhlen und Dungeons

Das Ergebnis ist eine **Dragon-Farbkarte** plus **Statics-Ebene** (`<karte>.statics.bin`). Dragon Map Studio baut daraus wie gewohnt die Übergänge, die Item-Regeln und die MUL-Dateien.

WorldForge ist ein **eigenes Teilprojekt** im Ordner `DragonMapStudio/WorldForge/`. Am übrigen Studio wurde nur wenig geändert:

* der Menüeintrag **WorldForge** (`DragonMapStudioForm.WorldForge.cs`),
* eine Zeile `InitWorldForge()` im Load,
* der Eintrag in der `.csproj`,
* die englischen Texte.

## Öffnen

Dragon Map Studio → Menü **WorldForge → WorldForge öffnen …**. Das Fenster läuft neben dem Studio (nicht modal).

## Bedienung

| Bereich | Was |
|---|---|
| Werkzeugleiste | Neu ▸ (Zufalls-Archipel, leere Welt, aus Skizze / Bild, aus der Studio-Karte, neuer Seed), Öffnen / Speichern (`*.worldforge.json`), **Vorschau (F5)**, **Welt bauen (F6)**, Phasen an / aus, Abbrechen, **Ins Studio übernehmen**, **Übernehmen + MUL bauen**, Extras, Hilfe (F1) |
| Links oben | Liste der Elemente, `+ Element`, Kopie, Löschen, Reihenfolge |
| Links unten | Reiter **Element** (Eigenschaften des gewählten Elements), **Welt & Phasen** (Größe, Seed, Grundlage, Skizze, Einstellungen jeder Phase, Dragon-Gruppen), **Bewuchs-Regeln** (Gelände → Item-Datei, Dichte, Gruppen, Abstand) |
| Mitte | Vorschau mit den Ansichten Gelände (mit Relief), Höhe und Dragon-Farben. Mit der **linken Maustaste** zieht man ein Element (Mitte = verschieben, weißer Griff = Größe, beim Gebirgszug den Endpunkt). Die **rechte Maustaste** verschiebt die Ansicht, ein Klick mit ihr öffnet das Menü „Hier: …“. Das **Mausrad** zoomt. |
| Unten | Protokoll: jede Phase mit Zahlen, z. B. „Wasser: 7 Flüsse …“ |

Die Vorschau rechnet dieselbe Welt nur kleiner und ohne Statics. Bei eingeschalteter „Auto-Vorschau“ rechnet sie nach jeder Änderung neu.

## Elemente

| Element | Wirkung |
|---|---|
| Insel / Kontinent | Ellipse mit verwirbelter Küste: Rauheit, Eckigkeit, Drehung |
| Ring-Insel | Ring mit Bucht in der Mitte und Lücke zum Meer (Richtung, Breite) |
| Vulkan-Insel | Kegel, Lava-Krater, Fels-Hänge, Asche, Lava-Ströme |
| Atoll | Kranz kleiner Inseln, optional eine Marmor-Insel in der Mitte (Tempel-Platz) |
| Gebirgszug | Kamm von A nach B; Breite = Radius X; oben Schnee |
| See | Wasser im Land |
| Stadt | Stadt an fester Stelle. Sonst setzt WorldForge Städte selbst (Element-Einstellung „Städte“) |
| Dungeon-Bereich | schwarze Fläche mit erzeugten Dungeons |

**Themen:** Gemäßigt, Dschungel, Schnee, Wüste, Sumpf, Savanne, Vulkanisch, Ödland oder Automatisch. Bei Automatisch richtet sich das Klima nach der Lage: Norden kalt, Süden warm, die Höhe kühlt.

## Phasen

1. **Grund**
   * Formen, Höhe (an der Küste flach, im Inland höher, Hügel, Gebirge aus „ridged noise“)
   * Gelände je Thema (Wald- und Lichtungsflecken, Sumpf in feuchten Senken), Strände
   * Einzel-Tiles werden entfernt (Mehrheits-Filter)
2. **Wasser**
   * Flüsse suchen den Weg vom Gebirge zum Meer (Dijkstra über das Gelände, schlängeln über Rauschen). Sie werden zur Mündung breiter, haben Sandufer und einen Bergsee an der Quelle. Das Land daneben wird flach.
   * Am Vulkan entstehen Lava-Ströme.
   * Schelf: Sand mit Wasser-Statics darüber wie im Video (Einstellung „Schelf-Breite“).
3. **Orte & Wege**
   * Städte entstehen an einem Platz mit viel flachem Land nahe der Küste. Dort wird eingeebnet, ein Straßenraster gelegt (Pflaster), ein Platz angelegt (Marmor), Häuser aus `multi.mul` gesetzt (0x64–0x9F oder eine eigene Liste), Laternen aufgestellt und ein Hafensteg aus Planken gebaut.
   * Wege verbinden die Städte einer Insel (Minimum-Spannbaum + Wegsuche, Berge werden gemieden). Wo ein Weg einen Fluss kreuzt, entsteht eine Holzbrücke. Planken und Laternen sucht WorldForge über `BridgeKit` in der TileData.
4. **Bewuchs**
   * Die Pflanzen kommen aus den Dragon-Item-Dateien (`jungle.txt`, `forest.txt`, `snowforest.txt` …).
   * Es gibt Haine und Lichtungen, Abstand um große Bäume und Gärten in den Städten.
   * Die Dichte ist je Gelände einstellbar (Dschungel ab Werk 0,55, wie im Video sehr dicht).
5. **Höhlen & Dungeons**
   * unsichtbare Höhleneingänge (2×2, Gruppe 1d) an Berghängen nach Süden oder Osten
   * Dungeons im Dungeon-Bereich (`Builders.Plan`, Räume + Gänge)

## Neu in „WorldForge 86“: Bauteil-Editor, Burg / Haus, Wegenetz, Gelände-Bauten

* **Bauteil-Editor** (Sammelkasten ▸ „✎ Bearbeiten / ausrichten …“): Teile anklicken (Strg = mehrere, Strg+A alle), Pfeiltasten
  verschieben, Bild↑/Bild↓ heben/senken (Umschalt = 5), Entf löscht, Strg+D kopiert, Strg+Z zurück. Tabelle zum Eintippen,
  Knöpfe Boden = 0, Mitte = 0,0, Spiegeln, Z-Schnitt. Reiter **Andockpunkte**: Ufer, Tor, Weg, Mauer (mit Richtung).
  **Protokoll kopieren / speichern**: Plan je Höhe und alle Teile – zum Schicken als Muster (z. B. eine Burgmauer).
* Sammelkasten: **Löschen** (eigene; mitgelieferte werden ausgeblendet, „Ausgeblendete zeigen“ holt sie zurück; Kategorie gewählt = alle darin; Taste Entf),
  **Import …** (Bauteil-Dateien oder Sammelkasten-ZIP), **Export …** (Bauteil als XML / Text-Multi / CSV, Kategorie oder alles als ZIP),
  **🎨 Einfärben …** (ganzes Bauteil, als eigenes gespeichert). Im Editor: **🎨 Einfärben** (Auswahl) und **Stockwerk +** (Auswahl oder alles
  noch einmal darüber, z. B. „20“ = +20 Z, „20 2“ = zwei Stockwerke).
* CGI-Ansicht ▸ **🏰 Burg / Haus**: Burg (Mauern, Ecktürme – auch ein eigener Turm aus dem Sammelkasten –, Torhaus, Bergfried, Graben)
  oder Haus; Stil aus einem Sammelkasten-Bauteil lernen; „In CGI setzen“ (Klick), „In markierten Bereich“, „In den Sammelkasten“.
  Tore werden Andockpunkte „Tor“.
* CGI-Ansicht ▸ **🛤 Wegenetz**: Klick setzt einen Punkt (verbunden mit dem gewählten), Umschalt+Klick verbindet, Ziehen verschiebt,
  Rechtsklick auf Punkt löscht, Rechtsklick auf Weg gibt ihm den aktuellen Stil, Strg+Rechtsklick löscht den Weg.
  Stile: Erdweg, Pflaster, Pfad (schmal), Holzsteg, eigene (Kacheln, Breite, Randkacheln, Laternen, Brücken-Bauteil).
  Bauen sucht den Weg übers Gelände; über Wasser kommt eine Brücke (eigenes Bauteil mit zwei Andockpunkten „Ufer“ oder der Brücken-Plan).
  „Alles neu bauen“ nimmt den letzten Bau zurück und baut neu. Gespeichert neben der Karte (`map<N>.wegenetz.json`).
* CGI-Ansicht ▸ **⛰ Gelände-Bauten**: Punkte A / B mit „A wählen“ / „B wählen“ und Klick in die Karte, Bereich = markierter Bereich.
  * Bergpfad: von A nach B in Serpentinen, nie steiler als „Steigung“, Geländer, wo es daneben abfällt.
  * Hängebrücke: von A nach B ohne Pfeiler, hängt in der Mitte durch, Pfosten an den Enden (Teile aus dem Brücken-Plan).
  * Geländer: an allen Abhängen im Bereich.
  * Wasserfall: an jeder Fluss-Stufe im Bereich (Wasserfall-Statics, Gischt, Becken). IDs werden über den tiledata-Namen
    „waterfall“ gesucht – oder selbst eintragen.
  * Zeltlager: Zelte (Multi 0x70 oder eigenes Bauteil), Feuer, Deko, Palisade mit Tor; setzen oder in den Sammelkasten.
  Jeder Bau ist ein Undo-Schritt (Strg+Z).
* WorldForge: Rechtsklick in die Karte ▸ **Sammelkasten-Bauteil hier** legt ein Bauteil als Multi-Element an (wird bei jedem Generieren mitgebaut).

## Neu in „WorldForge 85“: Sammelkasten (Bauteile)

* CGI-Ansicht ▸ **▦ Sammelkasten** (oder Rechtsklick ▸ Sammelkasten): fertige Bauteile nach Kategorien (Brücken, Zelte, Brunnen,
  Burgmauern, Türme …) mit Bild, Größe und Höhe. „In die CGI-Karte setzen“ / Doppelklick → Klick in die Karte setzt die Mitte
  des Bauteils, auf Wunsch mit geebnetem Boden. Strg+Z nimmt es zurück.
* Eigene Bauteile: Statics auswählen oder Bereich markieren ▸ „Auswahl … speichern“ (z. B. eine selbst gebaute runde Burgmauer).
  Dateien hinzufügen: Text-Multi, Static-Export (XML), UOA, CSV. Dazu multi.mul-Nummern und MultiEditor-Vorlagen.
* Multi-Dateien mit Flag 0 bei allen Teilen werden jetzt ganz gelesen (vorher leer); Static-Export (XML) als Multi-Quelle in WorldForge.
* Näheres: `DragonData\Sammelkasten\LIESMICH.md`.

## Neu in „WorldForge 84“: Küsten-Stil im Kontextmenü, Test-Insel-Knopf

* Rechtsklick ▸ **Küste (Küsten-Stil)** in WorldForge, im Karten-Editor und in der CGI-Ansicht: Stil für die Markierung, Bereich entfernen,
  Test-Insel zeichnen, Küsten-Stile ansehen.
* WorldForge: Strg+Ziehen markiert, die Bereiche stehen als farbige Rahmen in der Vorschau und im Projekt; sie wirken mit der Küsten-Art
  „Küsten-Baukasten“ (auch in Ausschnitten) und gehen bei der Übernahme in den Karten-Editor mit.
* Karten-Editor: „Auswahl“ ziehen ▸ Rechtsklick ▸ Küste. Rahmen auf der Farbkarte, Datei `<karte>.kuesten-bereiche.txt`, jeder Bau nimmt sie.
* Neuer Knopf **„Küste / Test-Insel“** (WorldForge- und Editor-Leiste): Stile mit Test-Insel und Erklärung ansehen und die Test-Insel
  mit einem Küsten-Bereich des Stils in die Karte zeichnen.
* Die Burghöhe bleibt wie sie ist (Server / Client).

## Neu in „WorldForge 83“: Küsten-Stile mischen, Vorschau je Stil

* **Küsten-Bereiche** (Schnellleiste, neuer Knopf neben „Küsten-Stil“): einen Bereich in der Karte markieren (Strand, Insel …), einen Stil wählen,
  „Markierten Bereich hinzufügen“. „Küste bauen“ baut jeden Bereich mit seinem Stil, den Rest mit dem Standard-Stil – ein Rückgängig-Schritt.
  Die Bereiche stehen als farbige Rahmen mit Stil-Namen in der Karte und werden je Karte gespeichert (`map<N>.kuesten-bereiche.txt`).
* **Vorschau und Erklärung je Stil** (im Bereichs-Fenster und im Küsten-Stil-Dialog): eine Test-Insel (links Wiese, rechts Sandstrand, Bucht, Landzunge)
  mit dem Stil gebaut, in der echten Ansicht (Mausrad = Zoom, mittlere Maustaste = verschieben), dazu ein Schnitt durch die Insel und ein Text:
  was der Stil macht (High / Low, Höhen, ganzes Meer oder Reihen, Übergangs-Ringe, Land-Ringe …) und wofür er gut ist.
* „Küste prüfen“ prüft jede Kachel nach dem Stil ihres Bereichs.
* Behoben: Ein Stil mit Land-Ringen (OSI-Map0) senkte bei jedem neuen „Küste bauen“ eine weitere Reihe Land ab – die Ringe zählten die schon gebauten
  Uferkacheln als Wasser. Jetzt sehen sie das Wasser wie der Küsten-Baukasten; ein zweiter Bau ändert nichts.
* Mehr dazu: `DragonData\Kuesten\LIESMICH.md`, Abschnitt „Stile mischen“.

## Neu in „WorldForge 80“: Burgen und Multis auf der Welt, Häuser aus Vorlagen

* **Multi / Burg einsetzen:** Rechtsklick in die Vorschau ▸ „Hier hinzufügen ▸ Multi / Burg …“ oder „Meine Sets“ (Filter „Multis / Burgen“).
  Quelle ist eine gelernte Vorlage des MultiEditors („Nach Vorlage bauen“), eine TXT-Datei (Burg-Baukasten: „Als TXT speichern“,
  am besten in den Ordner `WorldForge\Multis`), eine andere Datei oder eine multi.mul-ID.
* Der Boden darunter wird auf die mittlere Höhe eingeebnet (Rand weich), Wasser darunter wird Land. Städte und Bewuchs halten Abstand.
  Einstellungen am Element: Boden einebnen, Rand, Boden-Höhe (0 = automatisch).
* **Häuser der Städte:** „Orte & Wege ▸ Häuser von“: multi.mul (wie bisher), die gelernten Vorlagen des MultiEditors, der Ordner
  `WorldForge\Multis` oder alle zusammen (Größe 3–26 Felder).

## Neu in „WorldForge 79“: Meine Sets – eigene Stempel, Vorlagen und Streu-Sets aus Dragon platzieren

**„Meine Sets“** (WorldForge-Werkzeugleiste) zeigt in einer Liste:
* die **Farb-Stempel** des Karten-Editors (`*.dmstamp.json`, aus dem Farbstempel-Ordner des Studios): Farben, Höhen und Statics genau wie gespeichert,
* die **WorldForge-Vorlagen** (`*.wftemplate.json`, z. B. aus der CGI ▸ „Bereich als Vorlage speichern“),
* die **Streu-Sets** des Pinsels „Streuen“: deine eigenen und die aus den Dragon-Item-Dateien.

So setzt du sie:
* Eins oder mehrere markieren (Strg / Umschalt), dann **„Platzieren“** und **in die Vorschau klicken**. Jeder Klick setzt das nächste Markierte an diese Stelle; Rechtsklick oder Esc beendet.
* Ein Streu-Set wird zu einer **Streu-Fläche** (Kreis mit Radius und Dichte). Der Bewuchs-Schritt füllt sie mit genau diesem Set.
* **„Zufällig verteilen“** setzt die gewünschte Anzahl auf zufälliges Land. Vorher die Vorschau rechnen (F5).
* Alle gesetzten Stücke sind normale Elemente: verschieben, ändern oder löschen wie jedes andere.

Außerdem:
* Im Bewuchs (Welt & Phasen ▸ Bewuchs ▸ Regeln) kann eine Regel statt einer Item-Datei `Streu-Set: <Name>` benutzen.
* Im Welt-Rezept ▸ „Vorlagen auf den Inseln“ gehen jetzt auch Farb-Stempel (`*.dmstamp.json`).
* Neue Bereichs-Aktion „Streu-Set setzen“ (Felder Streu-Set, Streu-Dichte, Rund).

## Skizzen: wie sie aussehen müssen

Im Ordner `WorldForge/Skizzen` liegen eine Anleitung (`LIESMICH_Skizzen.md`), die Farbtabelle (`Farbtabelle.png` / `.txt`), Paletten für GIMP / Krita / Paint.NET und eine Beispiel-Skizze (`Beispiel_Skizze_576x400.png` für 2304 × 1600).

## Neu in „WorldForge 78“: Welt-Rezept und „Aufbau zeigen“

**Welt-Rezept** (WorldForge ▸ Werkzeugleiste „Welt-Rezept“ oder Neu ▸ „Aus Welt-Rezept …“). Ein Rezept legt fest:
* **Land-Gruppen** (beliebig viele, z. B. Kontinente / Inseln / Eilande), jede mit:
  * **Anzahl** und **Größe** von / bis (Anteil der Kartenseite),
  * **Form**: rund, oval, länglich (mit „Streckung“ = Länge : Breite), lang und schmal, zerklüftet, eckig, Ring-Insel, Atoll, Vulkan oder gemischt,
  * **Küsten-Rauheit**,
  * **Themen mit Gewicht** (z. B. `Jungle 2, Temperate 1, Desert 1`),
  * **Gebirge**-Anteil und **Gipfelhöhe** von / bis,
  * **Gebirgszüge**, **Flüsse**, **Seen** und **Städte** je Insel, **Wald**-Anteil.
* **Skizze statt Inseln:** ein Bild; Farben = Gelände, oder nur der Umriss.
* **Dungeons** (Anzahl) und **Höhleneingänge**.
* **Strand-Breite**, **Küsten-Stil** und **Berg-Ringprofil**.
* **Eigene Vorlagen** (`*.wftemplate.json`, z. B. aus der CGI ▸ „Bereich als Vorlage speichern“) mit Anzahl, auf Wunsch nur auf Inseln eines Themas.

Bedienung:
* **„Erzeugen + Vorschau“** macht daraus die Elemente und zeigt die Vorschau. Die Elemente lassen sich danach wie immer in der Vorschau verschieben und ändern.
* **„Neu würfeln“** nimmt dasselbe Rezept mit einem neuen Seed. Gleicher Seed = gleiche Welt.
* **Speichern / Laden** in `WorldForge\Rezepte\*.wfrezept.json`. „Standard“ = 2 Kontinente, 5 Inseln, 18 Eilande, 6 Dungeons.

**„Aufbau zeigen“** (Werkzeugleiste und im Rezept-Fenster): Die Vorschau entsteht Schritt für Schritt: Grund → Wasser → Orte & Wege → Bewuchs → Höhlen & Dungeons.

## Neu in „WorldForge 77“: Wasser umschalten, Absturz behoben

* **Wasser umschalten** (Schnellleiste, Zeile Statics):
  * Ein Klick macht **alle Wasser-Statics** der Auswahl (gezeichnete Region / Bereich, sonst ganze Karte) durchsichtig. Ein zweiter Klick macht sie wieder deckend. Es ist ein Rückgängig-Schritt.
  * Fehlende durchsichtige Kopien werden im Speicher angelegt, und die CGI-Ansicht zeigt das sofort, ohne vorher zu speichern.
  * Nur für den Client danach „Grafiken speichern“ (art + tiledata) und die Karte speichern.
* „Wasser durchsichtig zeigen“ bleibt die reine Ansicht: Es ändert nichts an der Karte.
* **Absturz behoben** (`ArgumentException: Parameter is not valid` in `IsoMapView.RenderScene`):
  * Beim Anlegen einer durchsichtigen Kopie wurde der ganze Bild-Cache geleert und dabei auch die Original-Bilder aus dem Art-Speicher von UO Fiddler freigegeben. Die CGI-Ansicht zeichnete danach ein freigegebenes Bild.
  * Jetzt gibt der Cache nur seine eigenen eingefärbten Kopien frei, und eine neue Kopie vergisst nur die Bilder ihrer eigenen IDs (`UoArtCache.Forget`).

## Neu in „WorldForge 76“: Licht in der CGI-Ansicht wie CentrED#

Nachgebaut aus CentrED# (`CentrED/Map/LandObject.cs`, `Renderer/Shaders/MapEffect.fx`, `Lights/LightsManager.cs`), das die Karte wie der Client zeigt:
* **Licht je Ecke:** Jede der 4 Ecken einer Kachel bekommt eine Normale aus den 4 Nachbarhöhen dieser Ecke. Das Licht verläuft weich über die Kachel; CentrED# rechnet es je Pixel, hier ein Verlauf über die Kachel.
* **Richtung und Stärke** wie im Shader: Licht von Süden und oben (0, 1, 1), Faktor = Basis + 0,5 · (Basis − 0,854).
  * Flache Textur: 0,85.
  * Hang zum Licht (Land im Norden, fällt nach Süden): bis 1,07.
  * Hang vom Licht weg (Land im Süden): bis 0,34.
* **Nur Texturen bekommen Licht.** Das Kachelbild (Art) hat sein Licht eingebacken, wie in CentrED#.
* **Zwei Normalen-Modelle** wie in CentrED# (Optionen ▸ Licht ▸ „ClassicUO Terrain Lighting“): Original-Client (ab Werk) und ClassicUO.
* **Lichtstärke** 0–30 wie CentrED# „Light Level“ (30 = Tag).
* Schnellleiste, Zeile Textur / Land: **„Licht“** (Original-Client / ClassicUO / aus) und **„Lichtstärke“**. „Immer Textur“ entspricht CentrED# „Prefer Texture Map for land tiles“. Das alles gilt nur für die Ansicht.
* Wann eine Kachel als Textur gezeichnet wird, war schon wie in CentrED# / ClassicUO: sobald sie gestreckt ist oder eine Ecken-Normale nicht flach ist (12 Nachbarhöhen). Wasser ohne Textur bleibt flach.

## Neu in „WorldForge 75“: schneller, Licht und Texturen in der CGI-Ansicht, Textur ersetzen

* **Schneller:** Die Küsten-Prüfung nach dem CGI-Bau brauchte bei einer Welt 1536² **64 s** und lief vor der Anzeige.
  * Jetzt braucht sie etwa 7 s und läuft **im Hintergrund**. Die CGI-Ansicht ist sofort da, das Ergebnis kommt danach ins Protokoll.
  * Die Statics werden einmal je Bereich eingelesen statt je Kachel gesucht. Die Eigenschaften je ID (nass, Deko, durchsichtige Kopie) werden zwischengespeichert. Vorher wurde für jedes der 1,7 Mio Wasser-Items die Liste der durchsichtigen Kopien durchsucht.
  * Der Compiler selbst baut die ganze Küste in rund 3 s (1536², 1,9 Mio Statics).
* **Warum die Küste wie ein Schachbrett aussah (und die hellen Streifen):**
  * Die CGI-Ansicht zeichnet wie ClassicUO. Eine ganz flache Kachel bekommt ihr **Kachelbild** (Art). Sobald eine der 12 Höhen ringsum abweicht, bekommt sie die **Textur** (texmaps), und Kachelbild und Textur sehen verschieden aus. Am Strand mit Höhen 0 / 1 / 2 wechseln sich beide ab.
  * Schräge Kacheln bekommen **Licht** nach ihrer Neigung. Die Uferkachel von Land-Höhe auf −15 ist steil und zum Licht geneigt, daher hell. Tiefer gesetzt wird sie dunkler.
* **Schnellleiste (Textur / Land):**
  * **„Licht an Hängen“** (ein / aus) und **„Immer Textur“** (auch flache Kacheln mit Textur, also ein einheitliches Bild). Beide gelten nur für die Ansicht; der Client zeichnet weiter wie ClassicUO.
  * **„Textur ersetzen“:** Kacheln (z. B. alle Sand-Varianten) gegen die aktuelle Textur tauschen, in der Auswahl oder auf der ganzen Karte. Vorgeschlagen werden die Varianten mit demselben Namen wie die aktuelle Textur.
* Den Meeresboden einheitlich machen: im Küsten-Stil **„Texturen je Reihe“** auf eine ID setzen, z. B. `0016`.

## Neu in „WorldForge 74“: Ring-Profile (Küsten-Keil, Berg-Ringe), OSI-Original, Regionen

* **Ring-Profile** (`Core/RingProfile.cs`, Dateien `DragonData/Ringprofile/*.txt`, Anleitung dort in `LIESMICH.md`): Höhen in Ringen um eine Kante, alles relativ.
  * **Küste – Land:** Ringe vom Wasser ins Land. Die Küste fällt wie ein Keil zum Meer ab, Ring 1 am Wasser am tiefsten.
  * **Küste – Meer:** Meeresboden in Stufen.
  * **Region:** Ringe vom Rand der gezeichneten Region nach innen, z. B. ein Berg aus der Grashöhe ansteigend.
  * Was du festlegst: Anzahl Ringe + Stufe je Ring oder Höhen je Ring (`-8 -6 -4 -2`, `3x-2`), Reihen je Ring, Bezugshöhe (gemessen oder fest), Setzen / nur senken / nur heben, Statics mitnehmen, nur bestimmte Texturen.
* **Schnellleiste:**
  * „Ring-Profil“: wählen, bearbeiten, speichern, Speichern als, auf die Auswahl anwenden.
  * „Ringe anwenden“: das gewählte Profil auf die Auswahl.
  * Die Auswahl ist eine **gezeichnete Region** (Lasso / Zauberstab) oder der markierte Bereich. Das gilt jetzt auch für „Küste bauen“ und „Küste prüfen“, also kann man auch einen Küsten-Stil nur in einer Region bauen.
* **Küsten-Stil ▸ Land-Ringe:** Ein Ring-Profil wird vor der Küste angewendet (Keil). Das gilt für Dragon-Bau, WorldForge und die Schnellleiste. Die Wasserhöhe bleibt dabei auf der Land-Höhe vor dem Keil.
  * Neuer Stil **OSI-Original**: wie die Original-Karte, Land-Ringe `OSI-Ufer` (−3, −1), 6 Reihen Meeresboden, dann Kartenwasser.
* **WorldForge:**
  * Korrektur-Lauf ▸ **Berg-Ringprofil**: Die Berg-Höhen je Ring kommen aus einem Profil (z. B. `Berg-Ringe`).
  * Ring-Profile stehen in der Automatik-Liste („Bei WorldForge“ = nach jedem Bau).
* Schmale Landzungen ohne echtes Land werden vor dem Zählen der Meeresboden-Reihen zu Meer. So zählen Bau und Prüfung von derselben Uferlinie.
* Tests (echter Compiler bzw. Testkarten):
  * Insel-Keil −8 −6 −4 −2 0.
  * Küste mit Keil: Wasser bleibt auf −5, Prüfung ohne Fehler.
  * Berg in gezeichneter Region: 10 → 14 19 25 32 40 48 56.
  * OSI-Original und Caeri-High im Compiler ohne Fehler, Selbsttest-Ablauf 0 Probleme.

## Neu in „WorldForge 73“: Küsten-Prüfung, Selbsttest mit Küsten, Altlasten entfernt

**Küsten-Prüfung** (`CoastBuilder.Verify`):
* Sie rechnet die Küste nach dem Stil neu und vergleicht jede Ufer- und Meer-Kachel mit dem, was gebaut ist: Höhe (Ecken-Modell / Meeresboden), Textur, Randstück, Mitte-Item, Anzahl Wasser-Statics.
* Dazu prüft sie Deko auf der Uferkachel und alte Wasser-Statics unter dem Land.
* Ergebnis mit Ort je Fehlerart.

Wo sie läuft:
* **Studio:** Nach jedem CGI-Bau mit Küsten-Stil. Das Protokoll zeigt das Ergebnis, `<karte>.kuesten-pruefung.txt` enthält Orte und ein Raster, und die Fehler sind in der CGI magenta markiert.
* **Schnellleiste:** „Küste prüfen“ (Bereich oder ganze Karte).
* **Selbsttest:**
  * Er wählt jetzt die Küstenstellen selbst aus dem Ufer: 8 Richtungen, Landzunge, Bucht, Schnee-Küste, **Ufer auf Höhe** und Flussmündung. Vorher kam er nur über den Ring der alten CentrED-Küste an Küstenstellen, deshalb fehlten die Küsten im Test.
  * Jede Stelle wird geprüft, `stellen_raster.txt` enthält das Küsten-Raster (Land-Z / Wasser-Static @ Z).

Altlasten, die gefunden und behoben wurden:
* **Deko auf der gestreckten Uferkachel** (Steine, Treibholz, Muscheln vom Strand): Sie wird jetzt geräumt, wie bei Caeri. Stege, Brücken, Mauern und Böden bleiben.
* **Schmale Landzungen ohne echten Land-Nachbarn:** Sie werden ganz zu Meeresboden. Vorher bekamen sie ein Mitte-Item, behielten aber Ufer-Textur und Höhe.
* **Pfützen aus Dragons Item-Dateien** (Wasser-Statics auf Bodenhöhe, z. B. `jungle.txt`) gelten nicht mehr als Meer. Als Meer zählt nur Wasser über dem Boden.
* Die alte Plan-Prüfung (CentrED-Küste) läuft mit Küsten-Stil nicht mehr. Eine alte `-kueste.txt` wird beim Übernehmen gelöscht.

Test (echter Compiler):
* Ganze WorldForge-Welt: 3 706 Uferkacheln und 211 558 Meer-Kacheln, **keine Abweichung**. Drei absichtlich eingebaute Fehler werden gefunden.
* Selbsttest-Ablauf mit 15 Stellen (13 an der Küste): **0 Probleme**.

**Durchsichtiges Wasser wie bei Caeri:** Schnellleiste ▸ „Wasser-Kopien anlegen“ ▸ „Grafiken speichern“ ▸ Karte neu bauen. Ohne diese Kopien sind 1797–17ac deckend: Der Meeresboden ist nicht zu sehen, und das Wasser wirkt dunkelblau.

## Neu in „WorldForge 72“: Küsten-Baukasten nach UO-Caeri – für Dragon und WorldForge

Die Küste wird jetzt nach der Logik aus Caeris Quellcode gebaut (`B2MRender.cs`: `PickSlot`, `PickItem`, `BuildHeights`). Die Logik ist an der Caeri-Karte nachgeprüft und **relativ zur Land-Höhe**, gilt also auf jeder Z-Ebene.
Beschreibung und Tabelle: `DragonData/Kuesten/LIESMICH.md`.

* **Neu im Kern:** `Core/CoastBuilder.cs` mit Stil-Dateien `DragonData/Kuesten/*.txt`. Mitgeliefert: `Caeri-High` (ab Werk) und `OSI-Carmen`. Eine neue Küstenform ist eine neue Datei (Schnellleiste ▸ Küsten-Stil ▸ Speichern als …).
* **Dragon-Compiler:** Neue Einstellung „Küsten-Stil“ (ab Werk Caeri-High).
  * Sie ersetzt die alte Küste: Küsten-Profil, Dragon-Wasser-Statics und Küste glätten wirken dann nicht mehr mit.
  * `Dragon (alt)` schaltet die alte Küste wieder ein.
* **WorldForge:** Küsten-Art „Küsten-Baukasten“ ist Standard, alte Projekte werden beim Laden darauf umgestellt. CentrED-Küste, Schelf und Galerie wirken dann nicht mehr mit.
  * Der Compiler baut die Küste beim Übernehmen, in der CGI-Ansicht, bei Ausschnitten und im Selbsttest.
  * Den Stil wählst du unter Wasser ▸ Küsten-Stil.
* **Schnellleiste:** „Küste bauen“ (Bereich / ganze Karte, schrittweise sichtbar) und „Küsten-Stil“ (wählen, bearbeiten, als neue Form speichern).
* **Test (echter Compiler, WorldForge-Welt 512²):** 3 738 Uferkacheln, 1 480 Kanten, 1 079 Ecken (296 versetzt auf Z+11), 1 155 Spitzen, 211 526 Meeresboden-Kacheln.
  * See auf einem Plateau mit Land Z 20: Uferkachel 20 (gestreckt), Meeresboden 5, Wasser 15, versetzte Ecken 26 – dieselbe Logik, nur höher.
* Die Zuordnung Caeri-IDs ↔ klassische IDs ist geklärt: Die Caeri-Nummern laufen umgekehrt, 13041 + k ↔ 17ac − k.
* WorldForge-Karten, die vor Version 72 übernommen wurden, bitte **neu übernehmen**. Sonst liegen die alten Küsten-Statics im Statics-Layer noch mit drin.

## Neu in „WorldForge 71“: Caeri-Karte ausgewertet, Voreinstellung „ganzes Meer“

* Die Caeri-Karte des Besitzers ist ausgewertet: `Beispiele/Analyse_Caeri_Karte.md`.
  * Inhalt: Format von `statics.ext.mul`, Höhen (Land −50, Meeresboden −65, Wasser-Items −55, Eck-Items −44), welches Item bei welcher Land-Lage liegt, Berge.
* Sieben Beispiel-Ausschnitte als Text: `Kueste/Caeri_Kueste_gerade_LandNord/West/Sued/Ost_01`, `Kueste/Caeri_Kueste_Ecken_Spitzen_01`, `Insel/Caeri_Insel_Kueste_gemischt_01`, `Berg/Caeri_Berg_01`.
  * Dateien: `hoehen.txt`, `texturen.txt`, `wasser.txt` (Wasser-Item je Kachel) und `statics.txt`.
* **OSI-Küste, „Meeresboden-Reihen“ = 0:** Das ganze Meer wird Meeresboden (Sand auf −15 mit 44er auf −5), ohne Kartenwasser, wie bei Caeri.
  * In „OSI-Einstellungen“ gibt es zwei Knöpfe: „OSI (4 Reihen)“ (Carmen) und „Caeri (ganzes Meer)“.
  * Test mit WorldForge-Welt 512²: 207 621 Meeresboden-Tiles, alle Wasser-Statics auf −5, Randstücke 2 497.

## Neu in „WorldForge 70“: OSI-Küste (High Coast) mit Meeresboden-Reihen

Nach den Regeln aus UO-Caeri und den Notizen von Carmen Schier. Aufbau von außen nach innen:

| Reihe | Boden | Höhe | Wasser-Statics |
|---|---|---|---|
| Kartenwasser | Wasser-Tiles (a8–ab) | −5 | keine |
| letzte Meeresboden-Reihe | dunkelbraun | −15 (gestreckt bis −5 zum Kartenwasser) | 44er auf −5 |
| Meeresboden 1–3 | Texturen je Reihe (hell → braun → dunkel) | −15 | 44er (1797–179c) auf −5 |
| Uferreihe (letzte Land-Reihe) | Ufer-Textur | −15 → das Land davor wird gestreckt (Cliff) | Randstücke 179d–17ac auf −5 |
| Land | reine Textur | eigene Höhe (0) | – |

**Wo es die OSI-Küste gibt:**
* **Schnellleiste ▸ Küste ▸ „OSI-Küste“:** baut sie im markierten Bereich, ohne Bereich auf der ganzen Karte. Mit „Schrittweise“ siehst du den Lauf, ein Rückgängig-Schritt nimmt alles zurück.
* **„OSI-Einstellungen“:** Meeresboden-Z (−15), Wasser-Z (−5), Reihen (4) und Texturen je Reihe, getrennt mit `|`, Bereiche wie `0016-0019` sind erlaubt.
  * Beispiel: `0016-0019 | <hellbraun> | <braun> | <dunkelbraun>`.
  * Ab Werk ist es überall Sand (wie Caeris Standard `Sand_LBR`). Deine braunen IDs zeigt dir die Pipette.
  * Weitere Einstellungen: Höhe der Uferreihe (−15 / nach Richtung wie CentrED / bleibt), Randstücke, 44er-IDs, durchsichtige Kopien, Pflanzen an der Uferreihe entfernen.
* **„Wasser-Kopien anlegen“:** Legt einmalig durchsichtige Kopien aller Wasser-Statics 1797–17ac an (Art + TileData mit Flag Translucent). Danach „Grafiken speichern“. Ab dann setzt die OSI-Küste die durchsichtigen Kopien, und der braune Boden scheint durch.
  * UO-Caeri nimmt dafür Items über 0xffff (ext.mul). Die passen nicht in die klassische statics.mul, deshalb die Kopien unter 0xffff.
* **WorldForge ▸ Wasser ▸ Küsten-Art „OSI“** (Einstellungen unter „OSI-Küste“ im Projekt):
  * Der Compiler baut die Küste als letzten Schritt, beim MUL-Bau, in der CGI-Ansicht und bei Ausschnitten und Selbsttest.
  * Dafür gibt es den neuen Haken `BuildOptions.PostProcess`, ab Werk leer. Die Karte merkt es sich in `<karte>.worldforge.txt` (`OsiCoast=…`).
* Test (WorldForge-Welt 512², echter Compiler): 3 902 Tiles Uferreihe, 17 155 Meeresboden-Tiles in 4 Reihen auf −15, 2 497 Randstücke, 17 165 × 44er auf −5.

**Inzwischen eingebaut** (Küsten-Baukasten, siehe `DragonData\Kuesten\LIESMICH.md`):
* Versetzen der äußeren Eck-Items auf (x+1, y+1) mit Z+11 (Stil Caeri-High).
* „Low-Küste“ (WorldForge 81): Stil `Caeri-Low` bzw. Einstellung „Küstenlinie = Low“. Die Randstücke unten links / unten rechts liegen eine Reihe tiefer, mit Caeris Anschlussregeln.

## Neu in „WorldForge 69“: gleichmäßige Pinsel, Pipette, Höhenprofil, Beispiele

**Pinsel** (Schnellleiste, Zeile „Textur / Land“, rechts):
* **Gleichmäßig senken / heben:**
  * Jede Kachel im Kreis ändert sich um genau die **Stufe**, und zwar einmal pro Strich. Wer über dieselbe Stelle zieht, gräbt keine Löcher.
  * Ein Klick ergibt eine Stufe. Hältst du die Maus still gedrückt, kommt alle 0,45 s eine weitere Stufe für den ganzen Kreis dazu (abschaltbar mit „Halten wiederholt“).
* **Ebnen:** Alle Kacheln im Kreis bekommen die Höhe der Kachel, auf der du den Strich beginnst.
* **Radius** 0–30 und **Stufe** 1–20 stellst du in der Leiste ein. Der Radius gilt auch für die alte Werkzeugleiste (dort bis 16).
* **Statics mit:** Pflanzen und Deko gehen mit dem Land hoch und runter. Wasser-Statics bleiben immer auf ihrer Höhe.
* Ein Strich ist ein Rückgängig-Schritt. Die alten Pinsel (Heben / Senken mit Härte) sind unverändert.

**Pipette:**
* Klick in die Karte übernimmt Textur **und Höhe**, danach malst du sofort damit.
* Beim Textur-Malen ist ein Rechtsklick wieder Pipette.

**Höhenprofil lernen** (Zeile Automatik):
* Markiere eine von Hand gebaute Küste. WorldForge lernt je Boden, welche Höhe jede Reihe vom Ufer hat:
  * +1, +2 … für Land,
  * −1, −2 … für Land unter Wasser-Statics.
* Angewendet (auf einen Bereich, die ganze Karte oder „Bei WorldForge“) legt es jede Küste Reihe für Reihe so an.
* Test: Ein verwackeltes Küstenstück wich vorher im Schnitt 2,3 Z ab, nach dem Profil 0,9 Z.

**Beispiel speichern:**
* Speichert den markierten Bereich als Ordner `Beispiele\<Kategorie>\<Kategorie>_<Name>_01`.
* Inhalt: Höhen, Texturen, Statics und Reihe vom Ufer als Text, `bereich.json`, Bild, gelerntes Höhenprofil und Besetzung, deine Beschreibung.
* Kopiere den Ordner ins Projekt (`DragonMapStudio\WorldForge\Beispiele\…`). Namen und Ablauf stehen in `Beispiele\LIESMICH_Beispiele.md`.

## Neu in „WorldForge 68“: Schnellleiste reagiert sofort

* **Erster Klick zählt:** Nach dem Markieren in der Karte ist das Studio-Fenster aktiv. Eine normale Werkzeugleiste in einem anderen Fenster schluckt dann den ersten Klick. Die Schnellleiste nutzt jetzt `WfClickStrip`: Der Knopf wirkt sofort, und das Studio-Fenster bleibt aktiv. Auswahl, Bereich und Tastatur (Entf, Strg+Z) bleiben bei der Karte.
* **Aktives Werkzeug leuchtet** wie in der alten Werkzeugleiste: Auswählen, Bereich, Textur malen, Pipette. Beide Leisten zeigen dasselbe Werkzeug.
* **Knöpfe werden aktiv, sobald etwas markiert ist:**
  * Statics-Knöpfe, wenn Statics gewählt sind.
  * Bereichs-Knöpfe, wenn ein Bereich markiert ist.
  * Rückgängig und Wiederholen, wenn es etwas zurückzunehmen gibt.
  * Der Fenstertitel zeigt, was gerade gewählt oder markiert ist.
* Die alte Werkzeugleiste bleibt unverändert. Die Schnellleiste ist nur ein zusätzlicher, schneller Zugriff.

## Neu in „WorldForge 67“: breite Schnellleiste mit Symbolen, Besetzung, Durchsichtig, Automatik

Die Schnellleiste ist jetzt ein eigenes, breites Fenster mit Symbol-Knöpfen. Hältst du die Maus auf einen Knopf, steht im Tooltip, was er macht.
* **Fenster:** frei verschiebbar und in der Größe änderbar. Lage, Größe und „Schrittweise“ bleiben nach dem Neustart erhalten.
* **Designer:** Das Layout steht in `WfQuickBar.Designer.cs` und lässt sich im Visual-Studio-Designer ändern.
  * Jeder Knopf hat im Feld `Tag` einen Schlüssel, zum Beispiel `zup`, `seethrough` oder `apply`.
  * Über den Schlüssel bekommt der Knopf sein Symbol (`WfQuickIcons`) und seine Aktion (`Run`).
  * Einen Knopf kannst du verschieben, entfernen oder mit einem bekannten Schlüssel neu anlegen.

**Zeile 1 – Datei und Statics**
* Speichern (Karte → MUL), Grafiken speichern (art + tiledata), Rückgängig, Wiederholen.
* Auswählen, Z +1 / −1 / +5 / −5, 1 Tile nach Norden / Süden / Westen / Osten schieben.
* Kopieren, Einfügen, Kopie nach Ost / Süd, Löschen, Gleiche im Bereich.
* **Durchsichtig / Deckend** (siehe unten), Statics zeigen, Wasser durchsichtig zeigen (nur Ansicht), Static-Katalog.

**Zeile 2 – Textur und Land**
* Aktuelle Textur (Bild + ID, klicken öffnet den Katalog), Textur-Katalog.
* Pipette: der nächste Klick in die Karte übernimmt die Textur.
* Textur malen, Bereich füllen, Werkzeug Bereich.
* Land ±1 (mit Statics), Nur Land ±1, Glätten.

**Zeile 3 – Automatik**
* **1 Vorher merken → von Hand korrigieren → 2 Korrektur lernen.** Gelernt werden Statics, Höhen und jetzt auch **Texturen**.
  * Hast du nur das Land geändert (Höhe oder Textur), unterscheidet WorldForge die Lage an den Statics, die dort standen. Die Statics selbst bleiben.
* **Besetzung lernen:** Markiere einen Bereich, der so aussieht, wie es werden soll, zum Beispiel ein Stück Dschungel oder einen Strand mit Treibgut.
  * WorldForge merkt sich je Textur, wie viele Tiles belegt sind, wie stark die Statics in Gruppen stehen und welche Static-Sätze es gibt.
  * Beim Anwenden werden nur **leere** Tiles mit derselben Textur besetzt.
  * Test: Ein dichtes Waldstück wurde geleert. Mit der Besetzung aus dem Nachbarstück standen danach 1 678 Statics darauf, vorher waren es 2 086.
* **Liste der Muster:** Korrekturen und Besetzungen stehen gemeinsam darin. Danach kommen:
  * **Auf Bereich** und **Auf ganze Karte**.
  * **Bei WorldForge** (✔ in der Liste): Das Muster wird nach jedem Bau einer WorldForge-Karte angewendet. Das gilt für die CGI im Studio und für Ausschnitte und den Selbsttest in WorldForge.
* **Schrittweise:** Das Anwenden läuft sichtbar Zeile für Zeile durch (orange Linie). Die Kamera folgt, geänderte Tiles werden magenta umrandet. Alles zusammen ist ein Rückgängig-Schritt.
  * „Markierungen weg“ entfernt die Rahmen.
  * Die Automatik nach dem Bau markiert ihre Änderungen genauso.
* **Exportieren:** Erstellt ein ZIP unter `WorldForge\Export` mit allen Mustern, `uebersicht.txt` (lesbar: welche Lage wird wie geändert) und den Einstellungen der Leiste. Das kannst du mir schicken.

### Durchsichtig – für einzelne Statics
Der Client zeichnet ein Static nur durchsichtig, wenn seine Grafik in der TileData das Flag **Translucent** hat. Das gilt dann für jedes Static mit dieser ID.

Damit nur die gewählten Statics durchsichtig werden, macht „Durchsichtig“ Folgendes:
1. Es legt eine **Kopie der Grafik** auf einem freien Platz in Art und TileData an: gleiches Bild, gleiche Werte, zusätzlich das Flag Translucent.
2. Es setzt diese Kopie nur auf den gewählten Statics ein.
* Welche ID zu welcher Kopie gehört, steht in `WorldForge\durchsichtig.json`. Die Kopie wird nur einmal angelegt.
* Danach **„Grafiken speichern“** (art.mul / artidx.mul / tiledata.mul in den Ausgabe-Ordner von UO Fiddler) und die Karte speichern. Der Client braucht die neuen art- und tiledata-Dateien.
* „Deckend“ setzt die gewählten Statics wieder auf die Original-ID.

## Neu in „WorldForge 66“: Schnellleiste und Korrektur-Muster

### Schnellleiste (CGI-Ansicht)
Einschalten über **WorldForge ▸ Schnellleiste (CGI) ein / aus** oder per Rechtsklick in die CGI-Ansicht: **„Schnellleiste ein / aus“**.
* Die Leiste ist ein eigenes kleines Fenster. Du kannst sie überall hinschieben und in der Größe ändern.
* Lage, Größe und ob sie offen war, merkt sie sich in `WorldForge\schnellleiste.json`. Beim nächsten Start ist sie wieder an derselben Stelle.
* Das Kreuz versteckt sie nur.
* **Statics (Auswahl):** Z +1 / Z −1 / Z +5 / Z −5, Kopieren, Einfügen (klicken setzt, Rechtsklick / Esc beendet), Löschen, Kopie → / Kopie ↓ (eine Kachel weiter), **Gleiche im Bereich** (wählt im markierten Bereich alle Statics mit der ID der Auswahl), Statics ein/aus.
* **Land im markierten Bereich:** Land +1 / −1 (Statics gehen mit), Nur Land +1 / −1 (Statics bleiben).
* **Werkzeug:** Auswählen, Bereich, Zurück, Wieder (auch Strg+Z / Strg+Y). Jeder Knopf ist ein Rückgängig-Schritt.

### Korrektur-Muster: einmal von Hand, dann überall automatisch
1. Mit dem Werkzeug „Bereich“ ein Stück Küste markieren, dann **„1 Vorher merken“** drücken.
2. Das Stück von Hand korrigieren: Statics tauschen, löschen, Z ändern, Land heben oder senken.
3. **„2 Korrektur lernen“** drücken und einen Namen geben.
   * WorldForge vergleicht vorher und nachher und merkt sich je Lage, was du geändert hast.
   * Eine Lage ist: Wasser oder Land, in welchen der 8 Richtungen Wasser liegt, und welche der betroffenen Statics dort stehen.
   * Gespeichert wird das Muster in `WorldForge\Korrekturen\<Name>.wfkorrektur.json`.
4. Muster in der Liste wählen und anwenden:
   * **„Auf Bereich anwenden“** geht durch den markierten Bereich, zum Beispiel einmal um die Insel.
   * **„Auf ganze Karte“** geht durch die ganze CGI-Karte.
   * Wo dieselbe Lage vorkommt, werden die Statics und die Land-Höhe genauso angepasst.

Was dabei gilt:
* Nur die Statics, die du beim Lernen geändert hast, werden angefasst. Bäume, Häuser und anderes bleiben.
* Zuerst wird eine genaue Lage gesucht (Bodenart, Höhe der Statics über dem Land). Fehlt sie, gilt eine grobe Lage (Wasser oder Land, Wasser-Richtungen, Static-IDs).
* Test: 10 Kacheln von Hand korrigiert (17a8 → 17a5, Land −1). Auf der ganzen Karte wurden danach 825 Kacheln angepasst; von 872 Kacheln mit 17a8 blieben 37.
* Das helle Flachwasser der Galerie sind dieselben Wasser-Statics, nur durchscheinend gezeichnet. Mit den Mustern stellst du die Höhen und Kanten ein; wie durchscheinend es aussieht, entscheidet der Client.

## Neu in „WorldForge 63“: Selbsttest mit Bildern

Der Knopf **„Selbsttest (Bilder + Bericht)“** in der Werkzeugleiste:
1. Baut die Welt, falls nötig.
2. Sucht typische Stellen aus:
   * Küsten in alle 8 Richtungen,
   * Landzunge, Bucht, Schnee-Küste,
   * Flussmündung, Stadt, Berg.
3. Baut jede Stelle mit dem echten Compiler und denselben Einstellungen wie beim Übernehmen.
4. Prüft jede Stelle:
   * Höhe der Küsten-Reihe,
   * Wasser-Static fehlt oder liegt unter dem Land,
   * Sand-Küste mit anderer Kachel,
   * Meeresgrund 0064.

   Dazu kommt eine Prüfung der ganzen Welt: Einzel-Kacheln, steile Stufen, Nachbarn ohne Dragon-Übergang.
5. Macht **Bilder der CGI-Ansicht** mit deinen Client-Grafiken (nah und weit), dazu die Übersicht.
6. Lädt vier Küsten-Bilder der Galerie zum Vergleich (`galerie_*.png`).
7. Packt alles in `WorldForge/Pruefung/<Datum_Zeit>.zip` und öffnet den Ordner.

Das ZIP enthält `bericht.txt`, `stellen_raster.txt` (IDs, Z, Statics je Stelle) und alle Bilder. Schick es mir, dann kann ich genau dort ansetzen.

## Neu in „WorldForge 62“: Fehler markieren als Text, Küste ohne braune Zacken

### Fehler markieren (Text zum Schicken)
* **In der CGI-Ansicht des Studios:** Rechtsklick auf eine Stelle ▸ **„WorldForge: Fehler hier markieren …“** und eine kurze Notiz schreiben. Für das 11×11-Feld um die Stelle landet alles als Text-Raster in `<karte>.worldforge-fehler.txt` (und in der Zwischenablage):
  * gebaut: Land-ID, Z, Statics mit Z und Namen,
  * Farbkarte: Farbe, Gruppe, Farb-Höhe,
  * Höhen-Ebene,
  * WorldForge-Küsten-Plan,
  * aktive Compiler-Einstellungen.

  Mehrere Marker werden untereinander angehängt. Öffnen und Leeren geht über das Menü WorldForge.
* **In WorldForge:** Mit Strg + Ziehen einen Bereich wählen, dann Rechtsklick in die Auswahl:
  * **„In CGI ansehen“** baut den Ausschnitt (bis 512×512) mit dem echten Compiler und denselben Einstellungen und zeigt ihn in einem eigenen Fenster. Unten stehen Land, Z, Statics, Küsten-Plan und WorldForge-Daten der Kachel unter der Maus. Ein Rechtsklick dort setzt einen Marker.
  * **„Als Text auswerten“** schreibt die WorldForge-Daten (Gelände, Höhe, Statics) der Auswahl als Text.

  Beides landet in `WorldForge/Protokolle/worldforge-fehler.txt`.

### Küste ohne braune Zacken
* Die Küsten-Reihe liegt jetzt knapp unter den Wasser-Statics (Wasser-Höhe − 1 = −6) und bleibt **Sand**. Dragons braune Sand/Wasser-Übergänge kommen für WorldForge-Küsten nicht darunter. Das Static deckt die Kachel ab, und der Strand dahinter steigt sanft an.
* Einstellbar unter Wasser:
  * „Küste: Absenken“: Sanft (ab Werk) oder wie CentrED (−15 / −9 / −5 / −3),
  * „Küste: Dragon-Ufer-Kacheln“ (ab Werk aus).
* Dragons Küsten für normale Karten sind **nicht** verändert. Die neuen Compiler-Optionen sind ab Werk aus und greifen nur bei Karten mit `.worldforge.txt` daneben.

## Neu in „WorldForge 61“: Küste kommt in der CGI-Ansicht an, Küsten-Prüfung

* **Was in deinen Bildern zu sehen war:** Meeresgrund 0064 auf −7 bis −15 und Dragons Übergänge mit Dragons Höhen. Das ist die Küste des Studio-Compilers. Die WorldForge-Einstellungen galten bisher nur beim MUL-Bau, nicht beim Bau der CGI-Ansicht. Jetzt gelten sie überall (CGI-Ansicht, Live-CGI, Vorschau, MUL).
* **Wichtig:** Übernimm die Welt **neu** aus WorldForge. Erst dann liegen neben der Karte die beiden Dateien `<karte>.worldforge.txt` (Einstellungen) und `<karte>.worldforge-kueste.txt` (Plan der Küste).
* **Küsten-Prüfung:** Nach „Aus Editor-Karte bauen“ vergleicht das Studio jede geplante Küsten-Kachel mit dem gebauten Ergebnis. Geprüft werden:
  * Höhe
  * Kachel-ID
  * Wasser-Static
  * Meeresgrund 0064
  * aktive Compiler-Einstellungen

  Der Bericht steht in `<karte>.worldforge-pruefung.txt` neben der Karte, eine Zusammenfassung im Protokoll. Schick mir diesen Bericht, wenn etwas nicht passt.
* **Mini-Teiche** (bis 4 Kacheln, kein Fluss oder See) werden zu Land. Dragon macht sonst eine einzelne Übergangs-Kachel mit Wasser-Static daraus, die blaue Raute am Strand.

## Neu in „WorldForge 60“: Fehler aus den Bildern behoben, Küsten-Art „Galerie“

* **Keine Wasser-Flecken mehr am Strand.** Der Korrektur-Lauf hat reparierte Sand-Kacheln intern als Flachwasser gezählt, und die Küstenlinie hat dann Wasser-Statics darumgelegt. Im Test sind es jetzt 3 statt 220 Wasser-Flecken; die 3 sind echte kleine Teiche.
* **Kein Gras-Ring mehr auf Schnee-Inseln.** Deine Dragon-Regeln haben keinen Übergang zwischen Schnee (07), Schneewiese (16) und Schneewald (17). Schnee-Land ist jetzt durchgehend Schnee, die Wälder kommen als Pflanzen in Hainen.

  Aus demselben Grund entfernt:
  * Savanne in Wüste (jetzt Erdflecken),
  * Lichtungen im Wald.
* **Keine schwarzen Streifen mehr in Bergen.** Nach dem Korrektur-Lauf werden die Hänge geglättet. Zwischen zwei Nachbarn liegt jetzt höchstens 10 Z.
* **Kein UNUSED.** WorldForge erkennt das Platzhalter-Bild des Clients und setzt solche IDs nie.
* **Küsten-Art „Galerie“:** Vor dem Sandstrand liegt erst ein Flachwasser-Band, dann folgt die Küstenlinie wie bei CentrED.
  * Das helle, durchscheinende Flachwasser der Galerie stammt von eigenen Flachwasser-Grafiken (im Video 3cae–3cb1). In deinem Client fehlen sie, deshalb erschien vorher „UNUSED“.
  * Findet WorldForge in der TileData Grafiken mit „shallow“ im Namen, nimmt es diese, sonst die normalen Wasser-Statics.

## Neu in „WorldForge 59“: Küste wie CentrED#, Korrektur-Lauf

### Küste wie das Coastline-Werkzeug von CentrED#
Das Video ist mit CentrED# gemacht. Dessen Coastline-Werkzeug ist in WorldForge nachgebaut (Wasser ▸ Küsten-Art = CentrED, ab Werk):
* **Statics:** Jede Land-Kachel am Wasser (der Strandrand) bekommt ein Wasser-Static auf Z −5. Ob Kante (179d–17ac) oder Wasser-Fläche (1797–179c), hängt davon ab, in welchen Richtungen Wasser liegt.
* **Absenken:** Die Kachel wird je nach Richtung auf −15, −9, −5 oder −3 abgesenkt. Der Sand scheint durch das Wasser, und die Küste blendet über.
* **Aufräumen:** Pflanzen auf dieser Reihe werden entfernt. Klippen bleiben, wie sie sind.
* **Beim Bauen bleiben aus:** das Küsten-Profil des Compilers und Dragons Wasser-Statics (Water2x / x2Water), damit es keine doppelte Küste gibt. Die genauen Höhen werden nach den Land-Übergängen noch einmal gesetzt. Das gilt auch beim Bauen über den Reiter „Bauen“.

### Korrektur-Lauf (wie im Video: noch einmal über die Karte)
Am Ende geht WorldForge mit der Dragon-Reparatur über die ganze Welt und behebt:
* Einzel-Tiles und 1-Tile-Streifen,
* Gruppen ohne Übergang (es wird eine Brücken-Gruppe eingesetzt),
* Sumpf ohne Gras drumherum,
* Berge, die nicht wie Berge ansteigen (Höhe steigt in Ringen),
* zu große Höhensprünge.

Das Protokoll nennt je Art die Anzahl und Beispiel-Koordinaten. Mit **„Korrekturen zeigen“** färbt die Vorschau korrigierte Tiles magenta und die Küstenlinie türkis.

## Neu in „WorldForge 57“: Küsten, Bereiche, UO-Karten lernen, Vorlagen

### Küsten wie in der Galerie
* **Sandstrand** etwa 6 Tiles breit, flach: Z 0 am Wasser, dann langsam ansteigend.
* **Flachwasser (Schelf)** davor, nur vor Sand (nicht vor Fels, Schnee oder Lava): Sand-Boden auf Z −8, darüber Wasser-Statics auf Z −5.
* Die Wasser-Statics wählt WorldForge **genau wie Dragon**:
  * Ufer-Kanten (17xx) kommen aus der Wasser-Übergangsregel deiner Dragon-Regeln (`Water2x.txt`, 8 Nachbarn),
  * in der Fläche liegen 1797–179c.
* **Prüfung (seit 58):** Jedes Static, das es in deinem Client nicht gibt („unused“ oder ohne Grafik), wird am Ende entfernt und im Protokoll genannt. Die Video-IDs 3cb0/3cb1 gab es in deinem Client nicht, daher kam „UNUSED“.
* Das Küsten-Profil des Studio-Compilers (Meeresgrund 0064 auf −15) bleibt für WorldForge-Welten aus (Wasser ▸ „Küste beim MUL-Bau“). Das gilt auch beim späteren Bauen über den Reiter „Bauen“; dafür liegt die Datei `<karte>.worldforge.txt` neben der Karte.
* **Deko:**
  * am Strand Treibholz, Muscheln, trockenes Gras und Steine,
  * im Flachwasser Seetang und Korallen.

  WorldForge sucht sie über ihre Namen in der TileData (Spalte „Namen“ der Bewuchs-Regeln, beliebig erweiterbar).

### Bereiche markieren
Mit **Strg + Ziehen** markierst du in der Vorschau einen Bereich. Ein **Rechtsklick** in die Auswahl bietet dann:
* neu würfeln (die Küste bleibt, nur das Innere ändert sich)
* Bewuchs entfernen
* alle Statics entfernen
* zu Meer
* zu Land
* keine Städte und Wege
* Bewuchs verdichten
* Dungeon-Bereich
* Vorlage speichern

Jeder Bereich wird ein Element und lässt sich ziehen, ändern und löschen.

Ein Rechtsklick auf ein Element bietet: neu würfeln, kopieren, aus- und einschalten, löschen.

### UO-Karten laden und daraus lernen
1. **Extras ▸ UO-Karte als Grundlage öffnen:** map#.mul oder .uop mit staidx und statics, wahlweise nur ein Ausschnitt (Welt & Phasen ▸ UO-Karte).
   * Genaue Höhen und Statics bleiben erhalten.
   * Unbekannte Übergangs-Tiles werden aus den Nachbarn erraten.
   * Alle Phasen sind zunächst aus; schalte ein, was dazukommen soll.
2. **F6**, dann **Extras ▸ Stil lernen**. Gelernt werden:
   * je Gelände die echten Pflanzen-Muster (IDs, Höhe, Häufigkeit), die Dichte und wie stark sie in Hainen stehen,
   * das Küsten-Profil (Höhe je Abstand zum Meer) und die Strand-Breite,
   * die Wasser-Statics des Flachwassers.

   Das Ergebnis wird als `*.wfstyle.json` gespeichert.
3. **Extras ▸ Stil anwenden** in jedem anderen Projekt. Dann wächst in einer neuen Welt derselbe Bewuchs wie in der geladenen Karte.
4. Nach „Stil lernen“ fragt WorldForge, ob es auch die **Städte und Gebäude-Gebiete** der Karte als Vorlagen speichern soll. Als Gebäude-Gebiet zählen Bereiche mit vielen gestapelten Statics.
5. **Auswahl ▸ Vorlage speichern** schneidet ein Stück (Stadt, Insel, Burg …) mit Gelände, Höhen und Statics aus. Es wird als `*.wftemplate.json` gespeichert. Mit **Rechtsklick ▸ Hier hinzufügen ▸ Vorlage** setzt du es in neue Welten. So entsteht eine Sammlung von Musterbeispielen aus echten Karten zum Mischen.

### Genaue Höhen
Weicht ein Tile um 2 oder mehr von der Höhe seiner Dragon-Farbe ab, schreibt WorldForge die Höhe in die Höhen-Ebene. Der Compiler setzt sie dann genau. Test: Welt → MUL → wieder geladen ergibt eine mittlere Abweichung von 0,5 Z.

## Grundlagen

* **Elemente:** nur die Liste.
* **Skizze / Bild:** Ein Bild legt das Land fest. Die Größe des Bildes ist egal, es wird gestreckt. Es gibt drei Arten:
  * *Gelände-Farben*: gemalt in den WorldForge-Farben (Extras ▸ Legende als PNG).
  * *Gerendertes Bild*: ein Bild einer UO-Karte. Wasser, Wald, Wiese, Sand, Fels, Schnee und Lava werden an der Farbe erkannt.
  * *Nur Umriss*: nur Land und Wasser, die Themen kommen aus den Elementen.

  „Isometrisch“ ist für Bilder in UO-Ansicht (eine Raute auf Schwarz). Dazu gibt man die Kartengröße im Bild an.

  Test: Die Übersicht der Galerie „Sundered Sea“ (2304 × 1600) ergibt dieselben Inseln, also Schnee-Gebirge, Wüste, Ring, Vulkan und Atoll, mit eigenen Flüssen, Städten und Bewuchs.
* **Aktuelle Karte:** die in Dragon Map Studio offene Karte. Ihre Farben werden in Gelände übersetzt, unbekannte Farben bleiben unverändert. Darauf kommen Flüsse, Städte, Wege, Bewuchs und Höhlen. Test: 99 % der Farben bleiben gleich.

## Dateien

| Datei | Inhalt |
|---|---|
| `WfModel.cs` | Gelände-Klassen, Elemente, Einstellungen, Dragon-Gruppen, Projekt (JSON) |
| `WfWorld.cs` | Welt im Speicher (Gelände, Höhe, Flags, Besitzer, Statics, Log), Abstandsfeld, Landflächen, Filter |
| `WfGround.cs` | Phase Grund, Skizze / Bild (`WfSketch`), Dragon-Karte → Welt, Zufalls-Archipel (`WfRandomWorld`) |
| `WfWater.cs` | Wegsuche (`WfPath`), Flüsse, Lava, Schelf |
| `WfSettlements.cs` | Städte, Häuser, Laternen, Hafen, Wege, Brücken |
| `WfFlora.cs` | Bewuchs (Item-Dateien, TileData-Namen, gelernte Muster), Höhleneingänge, Dungeon-Bereich |
| `WfLearn.cs` | Bereiche (`WfRegions`), Vorlagen (`WfTemplate`), UO-Karte laden (`WfMulMap`), Lernen (`WfLearn`, `WfStyle`) |
| `WfForge.cs` | Ablauf der Phasen, Farbkarte, Statics-Ebene, Vorschau-Bild, Legende |
| `WfPreviewControl.cs` | Vorschau mit Ziehen, Zoom und Verschieben |
| `WorldForgeForm.cs`, `WfHelp.cs` | Fenster und Hilfe |

Projekte liegen unter `<Einstellungs-Ordner>/WorldForge`. Übernommene Welten landen im Projektordner des Studios als `WorldForge_<Name>.bmp` + `.statics.bin`.

## Getestet (ohne Oberfläche, mit den mitgelieferten IMod13-Regeln)

* 2304 × 1600, Zufalls-Archipel: **3,7 s**, 25 % Land, 7 Flüsse, 6 Städte (mit Test-Häusern), 2 Wege, 2 Brücken, 8 Höhleneingänge, 6 Dungeons, ca. 220 000 Statics. Der Dragon-Compiler baut einen Ausschnitt ohne Fehler.
* Bild-Import der Galerie (isometrisch, gerendert): die Inseln der Vorlage werden richtig erkannt.
* Studio-Karte als Grundlage: die Karte wird übernommen, 99 % der Farben bleiben gleich.
* **Nicht getestet:**
  * die Oberfläche (Windows Forms), also Ziehen, Auto-Vorschau, Übernehmen
  * Häuser aus der echten `multi.mul`
  * Planken und Laternen aus der echten TileData
  * die gebauten MUL-Dateien im Client
