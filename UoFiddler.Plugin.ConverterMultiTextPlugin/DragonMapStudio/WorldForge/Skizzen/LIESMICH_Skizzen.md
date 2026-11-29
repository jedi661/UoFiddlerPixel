# Skizzen für WorldForge

Eine Skizze ist ein ganz normales Bild (PNG, BMP oder JPG), von oben gesehen wie eine Landkarte.

* **Größe ist egal.** Das Bild wird auf die Weltgröße gestreckt.
  * Am besten im **gleichen Seitenverhältnis** wie die Welt malen. Für 2304 × 1600 zum Beispiel 576 × 400 (¼) oder 1152 × 800 (½).
  * Ein Pixel bei ¼ sind 4 × 4 Kacheln.
* **Wasser ist alles, was du nicht als Land malst.** Durchsichtige Pixel zählen auch als Wasser.
* Laden über WorldForge ▸ Neu ▸ „Aus Skizze / Bild …“ oder im Welt-Rezept unter „Skizze statt Inseln“.

## Drei Arten (Einstellung „Skizzen-Art“)

| Art | Wie malen | Wofür |
|---|---|---|
| **Gelände-Farben** (ab Werk) | mit den Farben aus `Farbtabelle.png` | Du bestimmst genau, wo Wald, Dschungel, Wüste, Berge, Schnee … sind |
| **Nur Umriss** | Land in **irgendeiner** hellen Farbe, Wasser blau / dunkel | Nur die Form der Inseln. Themen, Berge, Wald usw. kommen von WorldForge bzw. aus den Elementen |
| **Gerendertes Bild** | Screenshot einer UO-Karte, Foto, Galerie-Bild | Die Farben werden erkannt: Blau = Wasser, Grün = Wiese / Wald, Grau = Fels, Weiß = Schnee, Sandfarben = Wüste / Strand, Rot = Lava |

## Regeln für „Gelände-Farben“

* **Nur die Farben der Tabelle** benutzen (`Farbtabelle.png` / `Farbtabelle.txt`). Abweichende Farben werden der **nächsten** Tabellenfarbe zugeordnet.
* Zum Malen die Palette laden:
  * `WorldForge-Farben.gpl` für GIMP, Krita und Inkscape,
  * `WorldForge-Farben_PaintNET.txt` für Paint.NET.
* **Harte Kanten:** Kantenglättung (Anti-Aliasing) beim Pinsel ausschalten und lieber PNG statt JPG nehmen. Weiche Ränder erzeugen Mischfarben, die als falsches Gelände erkannt werden.
  * Ein wenig Rauschen glättet WorldForge selbst: Welt & Phasen ▸ „Skizze glätten“.
* **Strand** musst du nicht malen. WorldForge legt ihn selbst an (Strand-Breite).
* **Berge:** Fels-Flächen werden zu Gebirge, Schnee obendrauf zu Gipfeln. Die Höhe kommt aus dem Gelände bzw. den Berg-Ringen.
* **Flüsse, Städte, Wege, Bewuchs und Höhlen** entstehen automatisch auf der Skizze. Zusätzlich kannst du Elemente darauf setzen (Stadt, Gebirgszug, See, Vorlage …).
* Isometrische Bilder (Raute auf Schwarz, wie die Galerie): Welt & Phasen ▸ „Ansicht des Bildes“ = isometrisch und die Kartengröße angeben.

## Beispiel

`Beispiel_Skizze_576x400.png` (für 2304 × 1600) zeigt:
* einen Kontinent mit Wiese, Wald, Gebirge mit Schneegipfel und einem See,
* eine Dschungel-Insel,
* eine lange Wüsten-Insel mit Felsen,
* eine Sumpf-Insel und kleine Eilande.

Der Strand ist hier mitgemalt, das ist aber nicht nötig.
