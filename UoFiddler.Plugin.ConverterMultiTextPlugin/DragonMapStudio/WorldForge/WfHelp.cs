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
