# Sammelkasten (Bauteile)

Fertige Bauteile für die CGI-Ansicht und WorldForge: Brücken, Zelte, Brunnen, Burgmauern, Türme …

* Öffnen: CGI-Ansicht ▸ Knopf **▦ Sammelkasten** oder Rechtsklick ▸ **Sammelkasten (Bauteile)**.
* **In die CGI-Karte setzen** (oder Doppelklick): das Bauteil kommt auf das Werkzeug „Multi setzen“, ein Klick in die Karte setzt
  die **Mitte** des Bauteils dort. Höhen relativ zum Boden an der Klickstelle. Danach ist es ausgewählt (Pfeiltasten verschieben).
  Strg+Z nimmt es zurück.
* **Boden unter dem Bauteil ebnen:** Felder, auf denen ein Teil am Boden steht (Z ≤ 2), bekommen die Höhe der Klickstelle.
  Felder unter einer Brückenbahn bleiben wie sie sind.
* **Eigene Bauteile:** in der CGI-Ansicht Statics auswählen (oder einen Bereich markieren) ▸ „Auswahl der CGI-Ansicht speichern“ –
  Name, Kategorie, Hinweis. So lässt sich z. B. eine runde Burgmauer von Hand bauen und immer wieder einsetzen.
  Gespeichert als Static-Export (XML, mit Farbton) in `WorldForge\Sammelkasten\<Kategorie>\<Name>.xml`.
* **Datei hinzufügen:** Text-Multi (`0xID x y z flag`, UoFiddler-Export), Static-Export (XML), UOA, CSV.
  Steht bei allen Teilen Flag 0 (neuere Multi-Formate), zählen alle Teile.
* Dazu: jede Nummer aus multi.mul (oben „multi.mul 0x … Zeigen“) und die Vorlagen des MultiEditors.
* Mitgeliefert (dieser Ordner): Holzbrücke (0x51), Zelt (0x70), Brunnen (0xB4) und ein **ungeprüfter** Versuch eines runden Turms aus
  „jungle wall“ 0x253F–0x254D. Ein eigenes Bauteil mit gleicher Kategorie und gleichem Namen ersetzt das mitgelieferte.
* WorldForge: eine Bauteil-Datei kann als Quelle eines Multi-Elements eingetragen werden (Dateipfad).

## Bauteil bearbeiten und als Muster schicken

* Sammelkasten ▸ **✎ Bearbeiten / ausrichten …**: Teile anklicken (Strg = mehrere), Pfeiltasten verschieben, Bild↑/Bild↓ heben/senken
  (Umschalt = 5), Entf löscht, Strg+D kopiert, Strg+Z zurück; Werte auch in der Tabelle eintippen.
* **Andockpunkte**: „Ufer“ (Brücke: zwei Stück, je ein Ende), „Tor“, „Weg“, „Mauer“ mit Richtung. Das Wegenetz legt eine Brücke mit
  zwei Ufer-Punkten genau zwischen die Ufer.
* **Protokoll kopieren**: Plan je Höhe und alle Teile als Text – einfach in den Chat kopieren, dann sehe ich, wie das Bauteil aufgebaut ist
  (z. B. eine Burgmauer, die dann in andere Burgen eingebaut werden kann).
* Neue Kategorien entstehen von selbst: Burgen, Häuser, Zeltlager (aus „Burg / Haus“ und „Gelände-Bauten“).

Eine Zeile `# Hinweis: …` (Text) bzw. `<!-- Hinweis: … -->` (XML) wird im Sammelkasten als Erklärung gezeigt.
