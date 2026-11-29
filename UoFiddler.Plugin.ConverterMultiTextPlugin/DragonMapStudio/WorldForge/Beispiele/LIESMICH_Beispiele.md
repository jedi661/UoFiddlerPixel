# WorldForge-Beispiele – so speicherst du von Hand gebaute Stellen

Hier kommen Stellen hinein, die du von Hand ordentlich gebaut hast: Küsten, Inseln, Berge, Wald, Städte und Ähnliches.
Aus ihnen lernt WorldForge, wie Höhen, Texturen und Statics liegen sollen. Ich kann sie im Projekt lesen und die Automatik danach verbessern.
Ziel: Irgendwann geht WorldForge jede Kachel durch und passt Höhen und Texturen automatisch richtig an.

## Ablauf

1. Eine Stelle in der CGI-Ansicht von Hand bauen.
   * Für Höhen: **Pinsel** in der Schnellleiste (gleichmäßig senken / heben / ebnen, Radius und Stufe einstellbar).
   * Für Texturen: Pipette und Textur malen.
2. Mit **Bereich** die Stelle markieren. Bei Küsten Wasser und Land mit markieren, etwa 10 bis 20 Kacheln auf jeder Seite des Ufers.
3. In der Schnellleiste **Beispiel speichern** drücken.
   * **Kategorie** wählen, zum Beispiel `Kueste`.
   * **Name** eingeben, zum Beispiel `Sand_flach`. Die Nummer `_01`, `_02` … kommt von selbst.
   * **Beschreibung** schreiben: Was ist hier richtig? Was soll automatisch so gemacht werden? Zum Beispiel:
     *„Strand 6 Reihen breit, Höhe steigt je Reihe um 2. Davor 3 Reihen Flachwasser auf −3 / −6 / −9, Seegras auf der 2. Wasser-Reihe.“*
4. Der Ordner landet zuerst im Einstellungs-Ordner des Studios: `…\WorldForge\Beispiele\<Kategorie>\<Name>`. „Beispiel-Ordner“ in der Schnellleiste öffnet ihn.
5. Den ganzen Beispiel-Ordner **ins Projekt kopieren**, nach
   `UoFiddler.Plugin.ConverterMultiTextPlugin\DragonMapStudio\WorldForge\Beispiele\<Kategorie>\`
   Danach committen und pushen, dann habe ich es auch.

## Namen

`<Kategorie>_<Art>_<Merkmal>_<Nr>`
* Nur Buchstaben, Ziffern und `_`.
* Statt Umlauten: ä → ae, ö → oe, ü → ue, ß → ss. Das macht „Beispiel speichern“ selbst.

| Kategorie (Ordner) | Beispiele für Namen |
|---|---|
| `Kueste` | `Kueste_Sand_flach_01`, `Kueste_Sand_steil_01`, `Kueste_Fels_steil_01`, `Kueste_Flachwasser_breit_01`, `Kueste_Bucht_01`, `Kueste_Landzunge_01`, `Kueste_Gras_Strand_01` |
| `Insel` | `Insel_klein_Sand_01`, `Insel_Dschungel_01`, `Insel_Berg_01` |
| `Berg` | `Berg_Fels_Hang_01`, `Berg_Gipfel_01`, `Berg_Fuss_Gras_01` |
| `Fluss` | `Fluss_schmal_01`, `Fluss_breit_01`, `Fluss_Muendung_01`, `Fluss_Ufer_Sand_01` |
| `See` | `See_klein_01`, `See_Ufer_Gras_01` |
| `Wald` | `Wald_dicht_01`, `Wald_Lichtung_01`, `Wald_Rand_01` |
| `Dschungel` | `Dschungel_dicht_01`, `Dschungel_Strand_01` |
| `Wiese` | `Wiese_Blumen_01`, `Wiese_Steine_01` |
| `Sumpf` | `Sumpf_01`, `Sumpf_Rand_01` |
| `Schnee` | `Schnee_Wald_01`, `Schnee_Kueste_01` |
| `Wueste` | `Wueste_Duenen_01`, `Wueste_Oase_01` |
| `Lava` | `Lava_Strom_01`, `Lava_Vulkan_01` |
| `Stadt` | `Stadt_Hafen_01`, `Stadt_Platz_01`, `Stadt_Strasse_01` |
| `Weg` | `Weg_Erde_01`, `Weg_Bruecke_01` |
| `Hoehle` | `Hoehle_Eingang_01`, `Hoehle_Gang_01` |
| `Sonstiges` | `Sonstiges_<was>_01` |

Mehrere Beispiele derselben Art sind gut, zum Beispiel `Kueste_Sand_flach_01` bis `_05` von verschiedenen Stellen.
Je mehr Beispiele es gibt, desto sicherer wird das Gelernte.

## Inhalt eines Beispiel-Ordners

| Datei | Inhalt |
|---|---|
| `info.txt` | Name, Kategorie, Karte, Koordinaten, Größe, **deine Beschreibung**, was daraus gelernt wurde |
| `hoehen.txt` | Land-Höhen als Raster (x nach rechts, y nach unten) |
| `texturen.txt` | Land-IDs (hex) als Raster |
| `statics.txt` | jedes Static: x y z id hue name (x / y relativ zur linken oberen Ecke) |
| `abstand.txt` | Reihe vom Ufer je Kachel: +1 erste Land-Reihe, −1 erste Reihe unter Wasser-Statics, 0 = tiefes Wasser |
| `bereich.json` | alles exakt (Land, Höhen, Statics), für Programme |
| `vorschau.png` | Bild der CGI-Ansicht |
| `<Name>.wfhoehen.json` | gelerntes Höhenprofil: Höhe je Reihe vom Ufer und je Boden |
| `<Name>.wfbesetzung.json` | gelernte Besetzung: welche Statics auf welcher Textur wie dicht stehen |

Die beiden `.json`-Muster kannst du nutzen, indem du sie in den passenden Muster-Ordner kopierst:
* `…\WorldForge\Hoehenprofile`
* `…\WorldForge\Besetzung`

Danach stehen sie in der Liste der Schnellleiste. Dort kannst du sie auf einen Bereich oder die ganze Karte anwenden oder mit „Bei WorldForge“ nach jedem Bau anwenden lassen.

`Kueste/_Format-Beispiel_Kueste_Sand_flach_01` zeigt nur das Format. Es stammt aus einer Testkarte und ist nicht von Hand gebaut.
