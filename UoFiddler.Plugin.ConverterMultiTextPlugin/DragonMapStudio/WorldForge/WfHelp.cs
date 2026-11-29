// /***************************************************************************
//  *
//  * WorldForge – help text (F1).
//  *
//  ***************************************************************************/

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    internal static class WfHelp
    {
        public const string Text =
@"WORLDFORGE – WELT-GENERATOR FÜR DRAGON MAP STUDIO

WorldForge baut eine ganze Ultima-Online-Welt in Phasen – so wie im Video 'Building a world – the Sundered Sea':
erst das Grob-Gelände, dann Wasser, Orte und Wege, Bewuchs und Höhlen. Das Ergebnis ist eine Dragon-Farbkarte plus
Statics-Ebene; Dragon Map Studio macht daraus wie gewohnt Übergänge, Statics und die MUL-Dateien.

ABLAUF
 1. Neu ▸ Zufalls-Archipel – oder eigene Elemente anlegen ('+ Element', Rechtsklick in die Vorschau).
 2. Elemente in der Vorschau ziehen (Mitte = verschieben, weißer Griff = Größe, Gebirgszug: Endpunkt ziehen).
    Rechts im Raster (Reiter 'Element') Thema, Form, Gebirge, Wald, Flüsse, Städte einstellen.
 3. Die Vorschau rechnet automatisch (oder F5). 'Phasen' schaltet einzelne Phasen ab.
 4. Welt bauen (F6) rechnet die volle Größe mit allen Statics.
 5. 'Ins Studio übernehmen' öffnet Farbkarte + Statics-Ebene im Karten-Editor
    ('Übernehmen + MUL bauen' startet danach direkt den Bau).
 6. Projekt speichern (*.worldforge.json) – gleicher Seed + gleiche Elemente = gleiche Welt.

ELEMENTE
 Insel / Kontinent   Ellipse mit verwirbelter Küste (Küsten-Rauheit, Eckigkeit, Drehung).
 Ring-Insel          Ring mit Bucht in der Mitte und Lücke zum Meer (Richtung und Breite der Lücke).
 Vulkan-Insel        Kegel mit Lava-Krater, Fels-Hänge, Asche, Lava-Ströme (Phase Wasser).
 Atoll               Kranz kleiner Inseln, optional eine Marmor-Insel in der Mitte (Tempel-Platz).
 Gebirgszug          Kamm von A nach B (Breite = Radius X, Höhe = Höchste Höhe); oben Schnee.
 See                 Wasserfläche im Land.
 Stadt               Stadt an fester Stelle (Radius X = Größe). Sonst setzt WorldForge Städte selbst
                     (Element-Einstellung 'Städte', −1 = nach Größe der Insel).
 Dungeon-Bereich     Schwarze Fläche mit erzeugten Dungeons (wie der Dungeon-Bereich rechts in Felucca).

THEMEN
 Gemäßigt, Dschungel, Schnee, Wüste, Sumpf, Savanne, Vulkanisch, Ödland – oder Automatisch
 (Klima nach Lage: Norden kalt, Süden warm, Höhe kühlt). Das Thema wählt Boden, Strand, Bewuchs und Gebirge.

PHASEN
 1 Grund     Formen, Höhen (Küste flach, Inland höher, Hügel, Gebirge), Themen-Gelände, Strände.
 2 Wasser    Flüsse suchen ihren Weg von den Bergen zum Meer (Breite wächst, Sandufer, Bergsee an der Quelle),
             Lava-Ströme am Vulkan, Schelf (Sand unter Wasser-Statics, Einstellung 'Schelf-Breite').
 3 Orte      Städte: Ort mit viel flachem Land nahe der Küste, eingeebnet, Straßenraster (Pflaster),
             Platz (Marmor), Häuser aus multi.mul (IDs 0x64–0x9F oder eigene Liste), Laternen, Hafensteg.
             Wege: zwischen den Städten einer Insel (kürzeste Wege über das Gelände, meiden Berge),
             Holz-Brücken über Flüsse. Planken / Laternen werden in der TileData gesucht.
 4 Bewuchs   Pflanzen aus den Dragon-Item-Dateien (jungle.txt, forest.txt …) – Reiter 'Bewuchs-Regeln':
             Dichte je Gelände, 'Gruppen' = Haine und Lichtungen, Abstand großer Bäume.
             Hinweis: die Item-Regeln von Dragon setzen beim Bau zusätzlich ihre eigenen Pflanzen.
 5 Höhlen    Unsichtbare Höhleneingänge (2×2) an Berghängen, Dungeons im Dungeon-Bereich.

GRUNDLAGE (Reiter 'Welt & Phasen')
 Elemente        nur die Liste.
 Skizze / Bild   ein Bild bestimmt das Land:
                   Gelände-Farben  – gemalt in den WorldForge-Farben (Extras ▸ Legende als PNG),
                   Gerendertes Bild – ein Bild einer UO-Karte (Screenshot, Galerie-Bild): Wasser, Wald, Wiese,
                                      Sand, Fels, Schnee, Lava werden an der Farbe erkannt,
                   Nur Umriss      – nur Land / Wasser; Themen kommen aus den Elementen.
                 'Isometrisch' für Bilder in UO-Ansicht (Raute auf Schwarz, z. B. die Galerie 'Sundered Sea',
                 Karten-Größe im Bild angeben: 2304 × 1600).
 Aktuelle Karte  die in Dragon Map Studio offene Karte (Farben → Gelände; unbekannte Farben bleiben).
                 Flüsse, Städte, Wege, Bewuchs und Höhlen kommen darauf – das eigene Gemalte bleibt.

SCHNELLLEISTE (seit WorldForge 67: breit, Symbole mit Tooltip, Layout im Designer: WfQuickBar.Designer.cs)
 Zeile 1: Speichern, Grafiken speichern, Rückgängig / Wieder · Statics: Z ±1 / ±5, schieben N/S/W/O, Kopieren, Einfügen,
          Kopie Ost / Süd, Löschen, Gleiche im Bereich, Durchsichtig / Deckend (nur die gewählten Statics: Kopie der Grafik
          mit TileData-Flag Translucent, danach 'Grafiken speichern'), Statics zeigen, Wasser durchsichtig zeigen.
 Zeile 2: Textur (Katalog, Pipette = Textur + Höhe, malen – Rechtsklick = Pipette, Bereich füllen), Land ±1, Nur Land ±1,
          Glätten · Pinsel (seit 69): gleichmäßig senken / heben (jede Kachel genau 1 Stufe pro Strich, halten =
          weitere Stufe), ebnen, Radius 0–30, Stufe 1–20, Statics mit, Halten wiederholt.
 Zeile 3: Automatik – Korrektur lernen (Statics, Höhen, Texturen), Besetzung lernen (Wald, Büsche, Steine je Textur),
          Höhenprofil lernen (Höhe je Reihe vom Ufer), Beispiel speichern (Ordner für das Projekt, siehe
          WorldForge\Beispiele\LIESMICH_Beispiele.md),
          auf Bereich / ganze Karte, 'Bei WorldForge' (✔ = nach jedem Bau anwenden), Schrittweise (sichtbar, magenta
          markiert), Exportieren (ZIP mit Übersicht zum Schicken).

OSI-KÜSTE (seit WorldForge 70) – Schnellleiste ▸ Küste, oder WorldForge ▸ Wasser ▸ Küsten-Art 'OSI'
 Land (0) | Uferreihe −15 mit Randstücken 179d–17ac auf −5 (Land davor gestreckt = Cliff) | Meeresboden-Reihen −15
 (Texturen je Reihe hell → braun → dunkel) mit 44er 1797–179c auf −5 | letzte Reihe gestreckt zum Kartenwasser −5.
 Seit 74: Ring-Profile (DragonData\Ringprofile\LIESMICH.md) – Küsten-Keil, Meeresboden-Stufen, Berg-Ringe; Schnellleiste
 'Ring-Profil' / 'Ringe anwenden' auf gezeichnete Region (Lasso / Zauberstab) oder Bereich; Küsten-Stil ▸ Land-Ringe.
 Seit 72/73: Küsten-Baukasten nach UO-Caeri (DragonData\Kuesten\LIESMICH.md), 'Küste prüfen' vergleicht jede Kachel mit dem Stil.
 'Küsten-Stil': Höhen, Reihen, Texturen je Reihe ('0016-0019 | … | …'). 'Wasser-Kopien anlegen': durchsichtige
 Kopien der Wasser-Statics (danach 'Grafiken speichern') – dann scheint der braune Boden durch.

KORREKTUR-MUSTER (seit WorldForge 66)
 WorldForge ▸ Schnellleiste (CGI) ein / aus, oder Rechtsklick in der CGI-Ansicht. Das Fenster ist frei verschiebbar,
 Lage und Größe bleiben gemerkt. Knöpfe: Z ±1 / ±5, Kopieren, Einfügen, Löschen, Kopie → / ↓, Gleiche im Bereich,
 Statics ein/aus, Land ±1 (mit Statics), Nur Land ±1, Auswählen, Bereich, Zurück / Wieder.
 Korrektur-Muster: Bereich markieren ▸ '1 Vorher merken' ▸ von Hand korrigieren ▸ '2 Korrektur lernen' (Name) ▸
 Muster wählen ▸ 'Auf Bereich anwenden' (z. B. um eine Insel) oder 'Auf ganze Karte'. Wo dieselbe Lage vorkommt
 (Wasser-Richtungen + dieselben Statics), wird genauso geändert. Nur die beim Lernen geänderten Statics werden angefasst.
 Gespeichert in WorldForge\Korrekturen\*.wfkorrektur.json. Jede Anwendung ist ein Rückgängig-Schritt.

KÜSTEN (seit WorldForge 59: wie das Coastline-Werkzeug von CentrED#)
 Jede Land-Kachel am Wasser (Strandrand) bekommt ein Wasser-Static auf Z −5: Kante 179d–17ac je nach Richtung des
 Wassers, sonst 1797–179c. Die Kachel wird nach Richtung abgesenkt (−15 / −9 / −5 / −3), der Sand scheint durch und
 die Küste blendet über. Pflanzen auf dieser Reihe werden entfernt. Klippen (Land über 'nur bis Land-Höhe') bleiben.
 Beim Bauen bleiben für diese Welt aus: Küsten-Profil des Compilers, Dragons Wasser-Statics (Water2x / x2Water),
 und die genauen Höhen werden nach den Land-Übergängen noch einmal gesetzt (Datei <karte>.worldforge.txt).
 Andere Küsten-Arten: 'Flachwasser-Schelf' (breit, Sand unter Wasser) oder 'Nur Dragon'.
 PRÜFUNG: jedes Static, das es im Client nicht gibt ('unused' / ohne Grafik), wird am Ende entfernt (Protokoll).

KÜSTEN-ART 'GALERIE' (seit 60): erst ein Flachwasser-Band vor dem Sandstrand (Sand-Boden −8, Wasser-Statics −5, weicher
 Rand), dann die Küstenlinie wie CentrED am Strandrand. Findet WorldForge in der TileData Flachwasser-Grafiken (Name mit
 'shallow'), nimmt es diese – das helle Flachwasser der Galerie braucht solche Grafiken (dort 3cae–3cb1; die fehlen in
 manchen Clients und erscheinen dann als UNUSED – solche IDs werden erkannt und nie gesetzt).

SELBSTTEST (Knopf 'Selbsttest (Bilder + Bericht)')
 Baut typische Stellen (Küsten in 8 Richtungen, Landzunge, Bucht, Schnee-Küste, Mündung, Stadt, Berg) mit dem Compiler,
 prüft sie, macht Bilder der CGI-Ansicht mit deinen Client-Grafiken, lädt Galerie-Bilder zum Vergleich und packt alles in
 WorldForge/Pruefung/<Datum_Zeit>.zip – dieses ZIP zum Auswerten schicken.

KORREKTUR-LAUF (wie im Video: noch einmal über die Karte)
 Am Ende geht WorldForge mit der Dragon-Reparatur über die ganze Welt: Einzel-Tiles / 1-Tile-Streifen, Gruppen ohne
 Übergang (Brücken-Gruppe), Sumpf mit Gras umgeben, Berge zu Bergen (Höhe steigt in Ringen), zu große Sprünge.
 Das Protokoll nennt je Art die Anzahl und Beispiel-Koordinaten. 'Korrekturen zeigen' färbt in der Vorschau
 korrigierte Tiles magenta und die Küstenlinie türkis. Einstellungen: Welt & Phasen ▸ Korrektur-Lauf.

BEREICHE MARKIEREN (Strg + Ziehen in der Vorschau, dann Rechtsklick in die Auswahl)
 Bereich: neu würfeln (nur dort anderer Seed, Küste bleibt), Bewuchs entfernen, alle Statics entfernen, zu Meer,
 zu Land (Thema), keine Städte / Wege, Bewuchs verdichten. Jeder Bereich ist ein Element: verschieben, ändern, löschen.
 Rechtsklick auf ein Element: neu würfeln, kopieren, aus- / einschalten, löschen.

UO-KARTEN LADEN, LERNEN, VORLAGEN
 Extras ▸ UO-Karte als Grundlage öffnen: map#.mul / .uop mit staidx / statics (Felucca, eigene Shards …), auch nur ein
 Ausschnitt. Genaue Höhen und Statics bleiben; unbekannte Übergangs-Tiles werden aus den Nachbarn erraten.
 Extras ▸ Stil lernen (nach F6): je Gelände die echten Pflanzen-Muster (IDs, Höhe, Häufigkeit), Dichte, Haine;
 Küsten-Profil (Höhe je Abstand zum Meer), Strand-Breite, Flachwasser-Statics → *.wfstyle.json.
 Extras ▸ Stil anwenden: in jeder anderen Welt (Zufalls-Archipel, Skizze …) – dann wächst dort derselbe Bewuchs.
 Auswahl ▸ Vorlage speichern: ein Stück (Stadt, Insel, Burg …) mit Gelände, Höhen und Statics → *.wftemplate.json;
 Rechtsklick ▸ Hier hinzufügen ▸ Vorlage setzt es in neue Welten (Element 'Vorlage', ziehbar). So entstehen
 Musterbeispiele aus echten Karten zum Mischen.
 Genaue Höhen: weicht ein Tile 2 oder mehr von seiner Farb-Höhe ab, kommt die Höhe in die Höhen-Ebene.

DRAGON-GRUPPEN
 'Welt & Phasen' ▸ Gruppen: welche Dragon-Gruppe jede Gelände-Klasse bekommt (IMod13-Vorgabe).
 Die Höhe wird über die Farbe mit der passenden Höhe der Gruppe gesetzt.

TIPPS
 · Erst klein probieren (Vorschau), dann bauen. Gleicher Seed = gleiches Ergebnis.
 · 'Neuer Seed' ändert Küsten, Flüsse und Wälder, die Elemente bleiben.
 · Nach dem Übernehmen alles mit den Werkzeugen von Dragon Map Studio nacharbeiten.
";
    }
}
