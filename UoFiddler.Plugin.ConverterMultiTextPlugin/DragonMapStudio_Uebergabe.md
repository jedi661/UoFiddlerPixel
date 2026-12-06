# Dragon Map Studio – Übergabe für ein neues Gespräch

**Bitte zu Beginn des neuen Gesprächs diese Datei mitgeben.**

## Rahmen

* **Repo:** `jedi661/UoFiddlerPixel`. Bis „Sprung 19“ lief die Arbeit auf `claude/zen-bell-vjuuhp`, der Besitzer hat das nach `master` übernommen. „Werkzeuge 20“ liegt auf `claude/relaxed-ramanujan-07n3sw`, abgezweigt von `master`. Im neuen Gespräch auf dem Branch arbeiten, den die Sitzung vorgibt.
* **Mein Teil:** nur `UoFiddler.Plugin.ConverterMultiTextPlugin/DragonMapStudio/**` und die `.csproj` des Plugins. Am restlichen UoFiddler ändere ich nichts.
  * Alles bis einschließlich Commit `4120625` („New design“) stammt vom Besitzer selbst.
  * Alles danach stammt von Claude.
* **Stand:** siehe letzter Commit auf dem Branch. Im Fenstertitel steht **„Stand 29.11.2026 – WorldForge 65“**. Das ist `BuildMark` in `DragonMapStudioForm.CgiLayout.cs` und wird bei jeder Änderung hochgezählt, damit man sieht, ob die neue DLL läuft.
* **Arbeitsweise:**
  * Antworten auf Deutsch.
  * Nach jeder Änderung `DragonMapStudio_Hoehleneingang.zip` im Repo-Hauptordner neu bauen.
  * Ins ZIP kommen **nur Dateien, die seit `4120625` geändert wurden**: `git diff --name-only 4120625 HEAD`, nur Dateien, die existieren. Die Pfade sind relativ zum Repo, die `.csproj` ist dabei.
  * Danach committen, auf den Branch pushen und dem Besitzer das ZIP schicken.
  * Der Besitzer baut das ZIP selbst ein.
* **Doku für den Benutzer:** `DragonMapStudio/LIESMICH_DragonMapStudio.md`. Neue Funktionen bitte dort beschreiben.
* **Prüfen ohne Oberfläche:**
  * Kompilieren mit `dotnet build`. Das Projekt zielt auf Windows Forms. Unter Linux: `apt-get install dotnet-sdk-8.0`, dann ein Prüfprojekt (net8.0) mit `PackageDownload Microsoft.WindowsDesktop.App.Ref 8.0.0` und `Reference`s auf dessen `ref/net8.0/*.dll` (System.Windows.Forms, Primitives, Drawing.Common, Design …). Es bindet `Ultima/**/*.cs`, `UoFiddler.Plugin.UopPacker/Classes/*.cs` und `DragonMapStudio/**/*.cs` ein, dazu einen Stub für `UoFiddler.Controls.Classes.Options.AppDataPath`.
  * Logik lässt sich mit kleinen Konsolenprogrammen testen, die `Core/*` nutzen, z. B. `DragonCompiler.BuildInMemory` mit den Regeln aus `DragonData/Scripts` und `DragonData/Addon/dragon-mod.act`.

## Grundlagen Dragon-Farbkarten

* Eine 8-Bit-Farbkarte, bei der jede Farbe für Gruppe, Höhe und Tiles steht (`maptrans`, `groups`).
* Übergänge über 8-Nachbar-Masken in der Reihenfolge NW N NE E SE S SW W. Dazu `betweentrans`, `statbetweentrans` und `items.txt`.
* **Eine Farbe hat genau eine Höhe.** Holzboden `1f` (0406–0409) gibt es z. B. nur mit Z 0. In der Palette sind nur noch 7 Plätze frei.

## Aufbau (Ordner `DragonMapStudio`)

* **Core:**
  * `DragonCompiler.cs`: Farbkarte → Land und Statics. `Build` und `BuildInMemory` nutzen denselben Weg. Optionen: `ExtraStatics`, `ExtraStaticsComplete`, `ExtraHeights`.
  * `StaticsLayer.cs`: Datei `<karte>.statics.bin` mit Magic „DMSL“. Enthält die Statics (x, y, dz, id, hue, Flag `Absolute`) und danach die **Höhen-Ebene** (x, y, z, Farbe).
  * Weitere Dateien:
    * `ColorStamp.cs`: Farb-Stempel `*.dmstamp.json`, transparent ist `0xFFFF`.
    * `TilePattern.cs`: Muster-Pinsel mit `PatternHeightMode`.
    * `CgiToColor.cs`: CGI → Farben.
    * `RuleLearner.cs`: lernt Regeln und Skripte.
    * `LandTransitions.cs`
    * `CaveEntranceBuilder.cs`, `CaveColorStamp.cs`: Höhlen und Eingänge.
    * `MountainShaper.cs`: Berg-Pinsel.
    * `CoastSmoother.cs`: Küste ohne Zacken (weiches Ufer-Profil nach euklidischem Abstand, Küstenlinie begradigen, Fehlersuche). Arbeitet in Blöcken von 128, wird auch vom Compiler genutzt (`CoastSoft`).
    * `StudioGuide.cs`: Inhalte des Hilfe-Fensters (DE / EN, einfache Auszeichnung).
    * `DungeonStyle.cs`: Dungeon-Stil lernen (`DungeonStyleTools.Analyze`: Lage-Schlüssel Boden/Leere + Nachbar-Maske N1 O2 S4 W8, Außenecken NO16 SO32 SW64 NW128 → Wand-Stapel 'id@dz', Deko, Void/Boden-Land) + Log, `Build` mit gelerntem Stil.
    * `Workshop.cs`: Kartenhöhe ermitteln, Leeren (Land → Leere auf eigener Höhe), Verschieben, Heben, eingebauter Stil `Classic()` (map0-Log).
    * `Builders.cs`: Dungeon-Generator (Räume + MST + Schleifen, L-Gänge), Keller unter der Karte (NoDraw 0002), Brücke, natürlicher Lauf; Sets `BridgeSet`, `StairSet`.
    * `CgiBrushes.cs`: Logik und Einstellungen der neuen CGI-Pinsel (Streuen, Wand, Hue, Fluss, Weg-Kurve, Rampe, Plateau, Unebenheit, Varianten, Drehen/Spiegeln, Ersetzen, auf Boden, Zauberstab, Lasso).
    * `CgiAreaAnalyzer.cs`: Bereichs-Auswertung als Log.
    * `MapData.cs`: CGI-Daten mit `StrokeGroup` und `UndoWholeGroup`.
* **Controls:**
  * `IsoMapView.cs` + `IsoMapView.Tools.cs` (partial): CGI-Ansicht; die neuen Werkzeuge hängen über `ToolMouseDown/Move/Up`, `ToolKeyDown`, `ApplyNewBrush`, `DrawToolOverlay` an.
  * `MapCanvas.cs`: 2D-Karten-Editor.
  * `StampBrowser.cs`: Stempel-Menü, andockbar für mehrere Monitore.
  * `CollapsibleSection.cs`, `MapNavigator.cs`
  * `ToolPalette.cs` (Werkzeug-Palette + `ToolPaletteDock` zum Ab- und Andocken), `ToolIcons.cs` (gezeichnete Symbole)
* **Dialogs:** `DungeonWorkshopForm.cs` (Dungeon-Werkstatt: Arbeitskopie `MapData.CopyRegion` / `WriteBack`, zwei `IsoMapView` oben/unten, `PlanEditor`, Skript-JSON, Log), `ReplaceDialog.cs`,
* **Dialogs (älter):** `CgiStampDialog.cs` (CGI → Farb-Stempel), `LearnRulesDialog.cs`, `SaveTemplateDialog.cs`, `HelpWindow.cs` (F1)
* **Formular-Teile `DragonMapStudioForm.*.cs`**, in der `.csproj` mit `DependentUpon` eingetragen:
  * `Cgi`: CGI-Bau.
  * `CgiLayout`: Seitenleiste, Werkzeugleisten, `BuildMark`.
  * `CgiToColor`: CGI ↔ Farbkarte, Aktualisieren.
  * `Caves`: Höhlen.
  * `EditorTools`: Karten-Editor mit Pinsel-Katalog, Bereichs-CGI-Vorschau und Einmal-Stempel.
  * `Pattern`: Muster-Pinsel, Live-CGI und Höhen-Ebene.
  * `Tools`: Karte bauen über `StartBuild`.
  * `Templates`: Vorlagen und Multis als Stempel.
  * `HeightLayer`: „Höhe behalten“ für die normalen Farb-Werkzeuge (`MapCanvas.CellColour`, `StepClosing`), Anzeige und Löschen der Höhen-Ebene.
  * `Workspace`: Paletten, Optionsleisten, 👁-Ansicht-Menüs, CGI-Kontextmenü, Küste-glätten-Bedienung, F1.
  * `Builders`: Formen im Karten-Editor (Halbkreis, Dreieck, Neigungs-Linie, natürlicher Lauf, Dungeon in Farben), CGI-Bauen (Brücke, Keller, Dungeon, Fluss-Lauf, „Unter der Karte“), Brücken-/Treppen-Sets.
  * `CgiBrushes`: Reiter „Pinsel“, Streu-/Wand-Sets, Ansicht-Filter, Lesezeichen, Verlauf-Fenster, Suchen & Ersetzen, Menü- und Leisten-Einträge der neuen Werkzeuge.
* **Rückgängig:**
  * 2D: `MapHistory` mit `Begin(name, group)`, `AddExtra(undo, redo)` und `UndoWholeGroup`, also schrittweise oder ganz.
  * CGI: `MapData.StrokeGroup`.

## Was bisher gebaut wurde

1. Höhlen und Höhleneingänge (CGI, 2D-Editor, Generator) mit Varianten, Übergängen, Entfernen und NODRAW-Statics. Dazu der Höhlen-Stempel mit Rahmen und Ziehen.
2. Berg-Pinsel bzw. Bereich zum Berg formen. Tile-IDs und Hex-Werte lassen sich in der CGI einblenden. Die Bereichs-Auswertung geht als Log in die Zwischenablage oder eine Datei.
3. Neue Seitenleisten mit Ein- und Ausklappen in CGI und Karten-Editor. Die Karte lässt sich abdocken und zoomen.
4. Karten-Editor: Rückgängig und Wiederholen, Pipette, Hover-Info, Kontextmenü, Pinsel-Katalog (Übergang, Küste, Höhe, Straße, Boden) und Bereich → schnelle CGI-Vorschau.
5. CGI → Farb-Stempel und ganze CGI-Karte → Farbkarte mit Statics-Ebene. Der Stempel-Ordner liegt im Projekt. Einmal oder mehrfach stempeln. CGI aktualisieren, ohne die Farbkarte zu löschen.
6. Regeln und Skripte lernen aus einem Stempel oder Bereich (Land, Statics, beides). Vorlagen und Multis direkt als Farb-Stempel.
7. Muster-Pinsel aus einem markierten Bereich:
   * einmal oder freihand
   * Land, Statics oder beides
   * Höhen-Modi: Original, Gelände behalten oder manuell
   * automatische Nachbesserung
   * Live-CGI-Fenster beim Zeichnen mit Höhe, IDs und Statics-Schalter, auch für alle normalen Werkzeuge
8. **Neu (Höhen 17), Höhen-Ebene:** Hat eine Farbe die gewünschte Höhe nicht, wird die Höhe pro Zelle in `.statics.bin` gemerkt (mit Rückgängig). Der Compiler setzt sie, solange die Zelle noch diese Farbe hat. Ohne Oberfläche getestet: Holzboden auf Gras Z 4 ergibt Z 4. **In der Oberfläche vom Besitzer noch nicht bestätigt.**

9. **Neu (Sprung 18), Sprung ins Live-CGI:** In der Editor-Werkzeugleiste gibt es den Knopf „⌖ Sprung“ mit „Maustaste belegen …“ und „Belegung löschen“. Belegt werden dürfen nur freie Tasten: Maustaste 4 und 5 sowie Strg oder Alt + Mitteltaste.
   * Speicherort: `StudioSettings.LiveJumpButton` und `LiveJumpModifiers`.
   * Ein Klick mit dieser Taste setzt `_livePin` und schaltet Live-CGI ein. Live-Zeichnen und „folgt Maus“ bleiben dabei an (Wunsch des Besitzers, „Sprung 19“).
   * `_livePin` wird gelöscht bei `MapEdited`, `StrokeEnded`, `Painting` und bei Mausbewegung mit „folgt Maus“.
   * Die Option „Sprung schaltet 'folgt Maus' aus“ (`StudioSettings.LiveJumpStopsFollow`, Standard aus) lässt die Ansicht stehen.
   * Code: `MapCanvas` hat `JumpButton`, `JumpModifiers`, `JumpClicked`, `CaptureNextButton` und `ButtonCaptured`, das Formular `AddLiveJumpButton` in `DragonMapStudioForm.Pattern.cs`.
   * Getestet vom Besitzer: Springen geht. „Sprung 18“ hatte Live-Zeichnen und „folgt Maus“ abgeschaltet, das ist in „Sprung 19“ behoben. Der Fix selbst ist nur kompiliert, in der Oberfläche noch nicht getestet.

10. **Neu (Werkzeuge 20):**
   * Werkzeug-Palette links in Editor und CGI, abdockbar (Lage in `StudioSettings.EditorPaletteWindow` / `CgiPaletteWindow`).
   * Optionsleiste oben je Werkzeug; die alten Werkzeug-Knöpfe sind nur versteckt.
   * „Höhe behalten“ für Pinsel, Formen und Füllen; die Höhen-Ebene wird im 2D-Editor angezeigt.
   * CGI-Kontextmenü.
   * Hilfe-Fenster DE / EN.
   * „Küste glätten“: Pinsel `IsoTool.CoastSmooth`, Bereich J, ganze Karte, nur Fehler, Fehler zeigen, Build-Option `CoastSoft` (Standard aus).
   * Englische Texte stehen in `DragonData/Lang/en.txt`.
   * **Alles nur kompiliert und der Küsten-Kern getestet, die Oberfläche hat der Besitzer noch nicht gesehen.**

11. **Neu (Pinsel 21):**
   * **CGI-Pinsel:** Streu-Pinsel (Sets aus den Dragon-Item-Dateien und eigene), Hue-Pinsel, Wand/Zaun, Fluss, Weg als Kurve, Rampe, Plateau/Terrassen, Unebenheit, Varianten, Übergänge-Pinsel, Härte.
   * **Auswahl:** Rahmen-Auswahl, Statics ziehen, Alt-Pipette, Lasso und Zauberstab als Maske (`MapData.EditMask`).
   * **Bearbeiten:** Bereich und Auswahl drehen/spiegeln (R X Y), Suchen & Ersetzen (E), auf Boden (D), Messen.
   * **Komfort:** Ansicht-Filter, Lesezeichen, Verlauf-Fenster (`MapData` hat jetzt Schritt-Namen).
   * Alles steht in Palette, Optionsleiste, Kontextmenü und Hilfe.
   * Der Kern ist getestet, die Oberfläche hat der Besitzer noch nicht gesehen.

12. **Neu (Bauen 22):**
   * **Karten-Editor:** Halbkreis, Dreieck, Neigungs-Linie, natürlicher Lauf (Pinsel oder Muster-Stempel), Dungeon in Farben.
   * **CGI-Ansicht:** Brücke, Keller unter der Karte mit Treppe, Ansicht „Unter der Karte“ mit Banner und Bau-Ebene, Dungeon-Generator (Höhle, gebaut, unter der Karte), Fluss-Lauf.
   * Der Kern ist getestet, die Oberfläche hat der Besitzer noch nicht gesehen.

13. **Neu (Dungeon 23):**
   * Der frühere „Höhle“-Dungeon heißt jetzt **Bergwall** (eigenes Werkzeug).
   * Der Dungeon-Generator baut nur noch mit Boden-Textur, Void-Land und Wand-Statics.
   * Stil lernen aus einem echten Dungeon und Analyse-Log (Datei + Zwischenablage).
   * Test: 390 von 390 Wandstücken richtig nachgebaut.

14. **Neu (Dungeon 24):**
   * Auswertung des echten map0-Logs.
   * Innenwände gelernt (Masken `WallRule.InnerAlongX/Y/Post`).
   * Rollen Wand / Wand-Deko (`Extras`) / Deko / Einrichtung / Boden.
   * Grundriss „Gitter“ (BSP, Zellart `DungeonPlan.Inner`, Türen).

15. **Neu (Werkstatt 25):**
   * Dungeon-Werkstatt als eigenes Fenster.
   * Zoom bis 1:32 (Farb-Übersicht unter 1:4).
   * Berg-Dungeon und Bergwall als Arten.
   * Keller mit Loch nur auf Kartenhöhe.
   * Etagen-Regler.
   * Leere wählbar (NoDraw / Schwarz / Katalog).

16. **Neu (Werkstatt 26):**
   * Fluss-Lauf: Breite am Anfang / Ende (`CourseSettings.Width/EndWidth/WidthAt`), die Mitte bleibt nach den Übergängen Wasser (`CgiBrushes.River(..., core)` + `RestoreWater`), optional Wasser-Statics.
   * Brücken aus Statics: `Core/BridgeKit.cs` – Teile-Suche in der TileData (Namen + Flags), Richtung aus dem Art-Bild (Kovarianz), `BridgeTemplate` (Anfang / wiederholte Mitte / Ende, Pfeiler bis zum Boden, Treppen), Vorschau der echten Teile beim Ziehen.
   * Brücken-Designer `Dialogs/BridgeDesignerForm.cs` (Testfeld, Muster von Hand, aus Karte / Multi, speichern nach Kategorie unter `SettingsFolder/Bruecken`).
   * Katalog `Controls/ArtCatalog.cs` + `Core/ArtCategories.cs` (Statics / Land / Multis, Suche, eingebaute und eigene Kategorien in `katalog_kategorien.json`).
   * Neue CGI-Werkzeuge `IsoTool.Eraser` (Radierer-Pinsel) und `IsoTool.Stairs` (`Builders.BuildStairs`).
   * Werkstatt: Werkzeugleiste mit Radierer / Treppe / Höhe / Rampe / Multi, Pinselgröße, Gitter, Statics, Katalog unten, Hilfe-Knöpfe (`ws-generate`, `ws-2d`, `ws-3d`), fremde Karte (`Dialogs/ForeignMapForm.cs`), Vorlagen `Core/WorkshopPiece.cs` (`SettingsFolder/Werkstatt`).

17. **Neu (Werkstatt 27):** `DragonMapStudioForm.ToolOptions.cs`
   * Schnell-Einstellungen je CGI-Werkzeug in der Optionsleiste (`UpdateQuickOptions`, per Reflection aus den Settings-Klassen, DisplayName = Beschriftung), ⚙ = alle.
   * Seitenleiste ein / aus (F8), als eigenes Fenster mit Rückgängig / Wiederholen, Paletten ein / aus (F7).
   * Hue: Farbfeld, Name, `Dialogs/HuePickerForm.cs`, Favoriten (`CgiBrushSettings.FavoriteHues`).
   * Radierer `OnlyIds` (Auswahl merken), Multi-Reiter mit Katalog + sofortigem Bild + Auswahl löschen.
   * Weg-Vorlagen (`RoadPreset`), Weg mit Stempel (`IsoMapView.RoadWithStamp`, `FindStampPattern`), Varianten-Muster (`VariantSet`, `VariantsFromSet`), Wand Dicke + Punkt zu Punkt (`CgiBrushes.WallPath`), Unebenheit-Muster (`NoisePattern`, `NoiseValue`), Fluss-Grund wie Küste (`RiverSettings.BedDepth/BedTiles`).
   * 2D: Lauf-Arten (`CoursePreset`, `MapCanvas.CourseColours`: Kern / Rand / Außen), Editor `Dialogs/NamedListEditor.cs`.

18. **Neu (Werkstatt 28):**
   * Treppenhaus `Core/Staircase.cs` (Läufe 4 × 5 Z, Absatz, Wende gerade / rechts / links / U, gefüllt, nach unten) und `Staircase.Learn` (Treppen-Set aus Auswahl, `StairSet.Block/Landing`).
   * Brücke: `BridgeSettings.ArchStairs` (Bogen aus Stufen), Regler Länge / Breite / Bogen im Designer, Testfeld 112×112.
   * Werkzeug-Optionen als eigenes Fenster (Tabs je Einstellung + Skript JSON, Position gemerkt), Seitenleisten-Fenster merkt Position.
   * Drehen 90° tauscht gerichtete Teile (`CgiBrushes.TurnedId` über `BridgeKit.Turned`), Wand-Ecken (`WallSet.Corner`), Streu-Sets mischen + Rand ausdünnen, Übersichtskarte zeigt Lesezeichen + Fehler (`MapNavigator.Markers`).
   * Dungeon mit Etagen (`DungeonSettings.Floors`, `ConnectFloors` in der Werkstatt), Einrichtung lernen und an Wänden setzen (`DungeonLook.Furniture/FurniturePercent`).
   * `CoastSoft` ab Werk an (einmalig über `StudioSettings.SettingsLevel` 28), Vorlagen-Browser mit Bildern `Dialogs/TemplateBrowserForm.cs`.
   * Französisch `DragonData/Lang/fr.txt` jetzt vollständig (alle Texte wie en.txt).

19. **Neu (Werkstatt 29): Test-Assistent**
   * `Core/SelfTests.cs`: 17 automatische Tests auf Karten im Speicher mit den Client-Dateien des Besitzers, jeder Wert im Protokoll.
   * `Dialogs/TestAssistantForm.cs`: Prüfliste (21 Schritte) mit Vorbereiten, 📷 Aufnehmen (Bildschirmfoto aller Fenster, Werkzeug + Einstellungen, alle Änderungen seit Schritt-Beginn über `MapData.RecentSteps`), ✔ / ✖ / ? + Kommentar, Fehler-Mitschnitt (FirstChanceException), Bericht-ZIP in „Dokumente“.
   * `Workshop.ConnectFloors` (Treppen zwischen Etagen) aus der Werkstatt in den Kern verschoben, damit es testbar ist.
   * **Wenn der Besitzer einen Testbericht schickt:** `bericht.txt` zuerst, dann `automatisch_details.txt`, dann die `schrittNN_daten.txt` der ✖-Schritte.

20. **Neu (Werkstatt 30) nach dem ersten Testbericht:**
   * Bericht zeigte: Brücken-Bretter W-O / N-S gemischt → `BridgeGenSettings.DeckY`, `AutoPieces` wählt Bretter nach Bild-Richtung (z. B. acb9 / acba „log bridge“).
   * Wand-Set des Besitzers „Mauer“ hatte X = 0001 (nodraw) → `BridgeKit.AutoWall` + Knopf „Wand-Set aus TileData“ (z. B. 0025 / 0026 stone wall), Test warnt bei kaputten Sets.
   * `AutoStairs` nur Stufen mit Höhe 5 (03ee ist h10). Kategorien ohne Missing_Name / nodraw / Fenster im Licht.
   * Automatische Tests machen jetzt Bilder (`TestPicture`, gezeichnet mit `IsoMapView` und der echten Art, `autoNN_*.png`), Knopf „Automatisch + Bericht“.
   * Daten aus dem Bericht (Client des Besitzers): TileData 1 114 112 Items (erweitert), höchste ID ffdc; Geländer 07d7 / 07d8 „railing“, Pfosten 0013, Pfeiler 00db, Treppen 03ef–0402 „stone stairs“, 070a… „marble stairs“.

21. **Neu (Werkstatt 31):** Treppen-Neigung aus dem Art-Bild (`BridgeKit.StairUp`: Oberkante links / Mitte / rechts gegen einen flachen Block, mit künstlichen Bildern geprüft), `AutoStairs` ordnet danach zu (Fallback: alte Reihenfolge, als „geraten“ markiert), `FixStairs` + Knopf „Richtungen aus Bild“ beim Werkzeug Treppe. Test protokolliert die Messwerte je Stufe; Testbilder je Richtung / Wende einzeln und größer. Anlass: Testbericht 20261123_2155 zeigte falsch geneigte Treppen (03ef–03f2 nur der Reihe nach zugeordnet).

22. **Neu (Werkstatt 32):** Treppen-Designer (`Dialogs/StairDesignerForm.cs`) mit Modellen `Core/StairModel.cs` (`SettingsFolder/Treppen/<Kategorie>`; Drehen: Positionen + Stufen nach `StairUp`, sonst `Turned`), Werkzeug Treppe mit „Modell“ und „Modell mehrmals“ (`StaircaseSettings.Model/Repeats`, `IsoMapView.StairPieces`). „📋 Log + Bild“ (`Dialogs/DesignLog.cs`, `SettingsFolder/Logs`) in Treppen- und Brücken-Designer. Selbsttest „Treppen-Modell“, Prüflisten-Schritt Treppen-Designer.

23. **Neu (Werkstatt 33):** Treppen-Designer „Höhe: auf den Stapel (TileData-Höhe)“ / „feste Höhe“ (vorher addierten sich Z + und Stapeln → Stufe 5 zu hoch), Teil-Höhe aus der TileData angezeigt, Auswahl ▲ h / ▼ h / ±1 / z = …; `StaircaseSettings.HeightFromTileData` (Stufen-, Block-, Absatz-Höhe aus der TileData, Blöcke von unten gestapelt).

24. **Neu (Werkstatt 34)** nach dem Log des Besitzers (Treppe_20261123_225537): Steinblock `03ee` h10 / Holz `0721` h10 haben das Flag Bridge → der Client stapelt sie mit halber Höhe (5). Neu `UoArtCache.StackHeight` (= `ItemData.CalcHeight`) für das Stapeln in der CGI-Ansicht und im Treppenbau. Erkannte Neigungen stimmen mit den Treppen des Besitzers überein (03ef N, 03f0 W, 03f1 S, 03f2 O; Holz 0722 N, 0723 W; Ecken 03f3–03f6). Treppen-Modelle haben eine Dreh-Tabelle (`StairTurn4`, auto + von Hand), `GuessUp`, Blöcke werden beim Drehen nicht mehr getauscht. Werkzeug Treppe: Ziehen = `Staircase.Run` (je Feld eine Stufe, Blöcke darunter). Designer: Auswahl verschieben / löschen, Rückgängig mit Text + Strg+Z/Y, „Markierte Treppe speichern“, Modell aus Auswahl.
25. **Neu (Werkstatt 35) Muster-Baukasten:** `Core/Motif.cs` (Motif mit North/East/South/West-Listen von `PieceStatic`, `Capture`, `Turn`, `AutoVariants`, `StairRise`, `HeightOf`, `Layout` – Wiederholung entlang der Zieh-Achse mit Periode = Breite/Tiefe + `Gap`, Höhe Level/Ground/Rise, Etagen –, `Build` für die CGI-Karte, Speichern in `SettingsFolder/Muster/<Kategorie>`). `MotifDrawSettings` in `CgiBrushSettings.MotifDraw` (+ `Motif` = „Kategorie / Name“). Fenster `Dialogs/MotifDesignerForm.cs` (Testfeld wie Treppen-Designer, Baum Kategorie ▸ Name ▸ Richtung, Richtung wählen, übernehmen, automatisch drehen, Probe ziehen, Log + Bild). Werkzeug `IsoTool.Motif` (Klick/Ziehen, R dreht, Geist-Vorschau) und `MapTool.Motif` im Karten-Editor (`MapCanvas.MotifRequested` / `MotifPreview` → `DragonMapStudioForm.Motifs.cs` schreibt in die Statics-Ebene mit Undo über `_history.AddExtra`). Selbsttest „Muster“, Hilfe-Thema `motif`, en/fr.
26. **Neu (Werkstatt 36)** nach dem ersten Test: `MotifDrawSettings.Repeat` (`Along` = Reihe fortsetzen, Standard / `Across` = Kopien nebeneinander). `Motif.ChooseVariant(want, alongDrag)` wählt eine erlaubte, gebaute Version, deren Lauf-Achse (`AxisOf`: Fußabdruck, bei Quadrat Bild-Richtung über `BridgeKit.Orientation`) zur Zieh-Achse passt; sonst wird entlang der Achse des Musters gesetzt. `AllowNorth/East/South/West` + `Allowed`, `SetAllowed`, `NextAllowed` (R). Designer: Achsen-Prüfung beim Übernehmen, Häkchen erlaubte Richtungen. Fix: `ClearQuickItems` (erst alle entfernen, dann per BeginInvoke entsorgen) gegen ObjectDisposedException in der Überlauf-Leiste.
27. **Neu (Werkstatt 37)** Muster: `MotifPart` (Middle/Start/End/Corner, Extra-Dictionary „Start.East“ …, Ecken unter Nord=NO, Ost=SO, Süd=SW, West=NW; `CornerOf(in, out)`), `Path(points)` (Strecken achsen-gerastert, Ecke am Knick-Feld, Strecken davor immer genau angepasst), `FitLast`, `MotifAlt` (Zufalls-Varianten mit Gewicht, `MainWeight`), `MotifMode` Line/Points/Radius (`Scatter` mit Seed – nach jedem Setzen neuer Seed), `MotifFlatten` + `FlattenLand` / `Level` (Land + Statics mitnehmen), `Build(..., out land)` / `BuildPath`. Projekt-Muster `DragonData\Muster` (Shipped, eigene gewinnt), Export .json/.zip, Import, `ExportToFolder`. CGI: Punkt-Modus im Werkzeug Muster, Begradigen-Dialog (`LevelGroundDialog`), „→ Muster“. Karten-Editor: `MapCanvas.MotifPointMode` / `MotifPathRequested` / `MotifPathPreview`. Neu `Core/DirectionGroups.cs` + `Dialogs/DirectionGroupsForm.cs` (Richtungs-Tabelle Item/Land, Treppe = hinauf nach; Haken in `BridgeKit.StairUp`, `StairModel.UpOf/TurnedPiece` (+ `ClearCaches`), `CgiBrushes.TurnedId`, `TransformArea` für Land). Selbsttest „Burgmauer Punkt zu Punkt“.
28. **Neu (Werkstatt 38)** Gebiete als Stempel: `Controls/IsoMapView.AreaMark.cs` (Bereich: Strg+Klick ×2 = Ecken mit Scrollen dazwischen, Umschalt+Ziehen = Vereinigung mit dem alten Bereich, Rand-Scrollen per Timer beim Ziehen, `SetAreaAndShow`, `AskArea`, `LastTile`), `Dialogs/AreaDialog.cs` (Koordinaten). `ForeignMapForm(configure, workshop: false)` = Quelle für Gebiets-Stempel: Events `TemplateTaken` (→ `SaveTemplate`) und `ColorStampRequested` (→ `AreaToColorStamp(map, area)`, aus `CgiAreaToColorStamp` herausgelöst), Grenze 1024×1024. `MapTemplate.OriginX/Y/Z` (von `CaptureArea` gesetzt) + `IsoMapView.PlaceTemplateAtOrigin(originalHeight)`, Knöpfe beim Werkzeug Vorlage. Palette „Gebiet aus fremder Karte“, „Bereich per Koordinaten“; Hilfe-Thema `areastamp`; `DragonMapStudioForm.AreaStamps.cs`.
29. **Neu (Werkstatt 39)** Bereichs-Fenster: `DragonMapStudioForm.Region.cs` (`OpenRegion`: `CopyRegion(area ± 8)`, die Controls von `tabCgi` (toolStripCgi, toolStripCgiLand, splitCgi) wandern in `RegionEditorForm.WorkspaceHost`, Platzhalter im Tab, `SetCgiMap(copy)`; `EndRegion(apply)`: Controls zurück, `WriteBack` = ein Undo-Schritt, `SetCgiMap(main)`; `RegionBlocks()` sperrt `ConfirmDiscardCgi` / `SaveCgi`). `Dialogs/RegionEditorForm.cs` (Schnell-Werkzeuge, Ebenen-Ansicht = zweite IsoMapView mit `UnderView = !main.UnderView`, folgt `ViewChanged` / `MapChanged`; Gebäude-Liste; Panes per „⧉ lösen“ als eigene Fenster). `Core/TownTools.cs` (`FindBuildings` = 8-Nachbarn-Gruppen von Wand / Dach / Boden-Statics (`UoArtCache.ItemKind`), `Rearrange` = Regal-Packen in Reihen, Boden mitnehmen / begradigen / Freiflächen-Tile). `Controls/IsoMapView.Lines.cs` (`CoordLines`, `TileInfo`, `CoordOffset`). Selbsttest „Bereich“, Hilfe-Thema `region`.
30. **Neu (Werkstatt 40)** `DragonMapStudioForm.CaveTools.cs` (Schnell-Optionen Höhle / Eingang als Spiegel der Seitenleisten-Felder, Anleitung, Höhlen-Boden/-Items-Fenster, Ansicht-Menü). `IsoMapView.SurfaceHidden` (Land nur Umriss, Statics ab Bodenhöhe aus) und `HeightScale` (in `IsoMapView.Lines.cs`, Bildschirm-Koordinaten). `DragonMapStudioForm.Layout.cs` (`SaveLayoutSoon` = Settings nach 1,5 s schreiben; Paletten / Seite aus, Seitenbreite; Bereichs-Fenster `RegionWindow`, Teiler, gelöste Panes). `DragonMapStudioForm.Sync.cs` (`MapHistory.Edited` + `MapData.Edited` liefern das geänderte Rechteck; `_editorPending` / `_cgiPending`; Tab-Wechsel → `RebuildCgiArea` (aus `RefreshCgiFromEditor` herausgelöst, ohne Rückfrage) bzw. `CgiIntoEditorQuiet`; Konflikt-Frage; `WarnPending` in SaveMap / SaveCgi / FormClosing; Modus `SyncMode`; `_viewSyncing` unterdrückt eigene Änderungen).
31. **Neu (Werkstatt 41)** `Controls/IsoMapView.Layer.cs`: `LayerMode` / `LayerZ` / `LayerGrid` – `TileAt` rechnet im Ebenen-Modus mit der Ebene statt der Landhöhe, `PlaceZ` → `LayerPlaceZ` (Ebene oder Stapel der Höhlen-Statics), `GroundAt` für Multi / Vorlage, `WallFor(start)` legt die Wand gerade auf die Ebene, Muster mit `Build(..., fixedGround)`; `ShowBelow` = UnderView oder Ebene; `DrawLayerPlane`. `SurfaceHidden` aufgeteilt in `LandHidden` (Texturen) und `SurfaceStaticsHidden`. `Dialogs/ObjectBrowserForm.cs` (VirtualMode-Liste aller Items / Land, Suche Name / ID / Bereich, Schnellfilter, Bild, Benutzen). Keller-Leiste in `DragonMapStudioForm.CaveTools.cs` (`InitCellarBar`, in `tabCgi` zwischen Land-Leiste und Ansicht).
32. **Neu (Werkstatt 42)** `Controls/IsoMapView.CaveTools.cs` (`CaveWheel`: Mausrad bei gehaltener Taste verschiebt `_strokeZ` und alle `_strokeCells` des Zuges (Höhle merkt jetzt seine Zellen) + `RaiseCaveWalls`; Eingang: `CaveEntranceClick`, `CaveEntranceIndex` (0 = Stempel mit Höhe +), `CaveEntranceHeight`, `PlaceEntrance`, `CaptureEntrance` (Anker = tiefstes Feld vorn), `DrawEntranceGhost`, R = Richtung). `Core/CavePresets.cs` (`CaveTileSet`, `CaveEntrancePresets` in `Hoehleneingaenge`). `Dialogs/CaveToolForm.cs` (Seiten Höhle / Eingang, spiegelt die Seitenleisten-Felder). Öffnet über `CaveQuickItems` einmal je Werkzeugwahl (`_caveAutoFor`).
33. **Neu (Werkstatt 43)** Render: im `LandHidden`-Zweig Eingangs-Tiles (`CaveEntranceBuilder.IsEntrancePart`) mit Textur + orangem Rahmen, NoDraw schraffiert; Statics der `below`-Liste mit lila Rahmen (`MarkBelow`); Meldung beim Setzen unter der Karte; Tile-Info „↓“. `IsoMapView.CopyToolFrom(other)`. `RegionEditorForm`: Ebenen-Ansicht mit eigener Werkzeug-Leiste (Tool, Keller-Ebene, Land / Items / Gitter, `_levelManual` für eigenes Oben/Unten, `ShowLevel`), `MapChanged` → Hauptansicht neu zeichnen, `RegionHost.OpenObjects`. Keller-Leiste: Gitter, lila Rahmen.
34. **Neu (Werkstatt 44)** `IsoMapView.Layer.cs`: `PlaceCopyAxis` / `CopyDistance` / `CopyBothSides` + `WithCopies` (Static setzen, Wand gerade + Punkt zu Punkt), `StairLevelReached` aus `NoteStairLevel` (Treppe auf der Keller-Ebene, oberstes Stück + Stapelhöhe bzw. unterstes). Keller-Leiste: Ebenen-Liste (`ViewLayerStart` ± 20 · n, Zählung im sichtbaren Teil), „Zur Treppen-Ebene“, Kopie-Menü. `CopyToolFrom` nimmt die Kopie-Einstellungen mit.
35. **Neu (Werkstatt 45)** `Dialogs/LevelViewForm.cs` (+ `LevelViewHost`): Ebenen-Fenster = zweite `IsoMapView` derselben CGI-Karte in eigenem Fenster (zweiter Monitor). Folgt `MainView.ViewChanged`, Timer prüft Kartenwechsel (`_host.Map()`, auch Bereichs-Kopie mit `CoordOffset`) und zeigt die andere Ebene (`UnderView`/`SurfaceHidden`) außer von Hand gewählt. Eigene Werkzeuge über `CopyToolFrom`, Keller-Ebene, Land/Items/Gitter; Rückgängig über die Hauptansicht. Knopf in Keller-Leiste + Menü „Ansicht“ (`OpenLevelWindow` in `DragonMapStudioForm.CaveTools.cs`), Lage in `StudioSettings.LevelWindow`.
36. **Fix (Werkstatt 46)** `IsoMapView.CaveEntranceClick` Standard **aus** (Malen), Setter löst `CaveToolChanged` aus, gemerkt in `StudioSettings.CaveEntranceOneClick` (Schnell-Knopf + Höhlen-Fenster synchron). `TileAt`: Keller-Ebene nur für Nicht-Land-Werkzeuge (`!IsLandTool(Tool)`). Hilfe-Zeile nennt den Eingang-Modus.
37. **Fix (Werkstatt 47)** `CaveEntranceBuilder.FindFoot` (Suche ±6 um den Klick, Bewertung Wand / Boden davor / Berg dahinter / Breite / niedrig) – `Stamp` ohne Ziehen startet dort mit fester Richtung (vorher `FindFront` d = −1…4 → Eingang oben im Hang). Felder neben den Rahmen (Reihe 1) ≥ Rahmen-Höhe. `DrawEntranceGhost` zeigt die echten Felder. `CaveEntrancePresets.All` = eigene + mitgelieferte + `Extra` (Vorlagen-Kategorie Höhleneingang); `EnsureTemplateLibrary` beim Werkzeug Höhle / Eingang, `CaveToolForm.RefreshEntrances`. Test: Speichern/Laden identisch.
38. **Fix (Werkstatt 48)** Ein-Klick „Standard“-Eingang = `CaveEntranceBuilder.PaintEntrance` (gleiche Logik wie `RetileCaveEntrance` des Pinsels, `IsFrontCell` nach Core) am `FindFoot`; `IsoMapView.PaintEntranceAt`, Höhe = `CaveEntranceMouthHeight + CaveEntranceHeight`. `CaveEntrancePresets`: `SearchFolders` (alle Höhleneingang-Ordner) + `Extra` (Vorlagen-Kategorie), alle Formate über `TemplateIO.Load`; Seitenliste = `CaveEntrancePresets.All`, `FillCavePatterns` beim Werkzeug. `AddSection`: Relayout bei `CollapsedChanged` / `Body.VisibleChanged`.
39. **Werkstatt 49** Ein-Klick-Standard wieder `PlaceCaveStamp` (Stand W46 + `FindFoot`), W47-Seitenanhebung und W48 `PaintEntrance` entfernt. `PresetAnchor`: gespeicherte Eingänge per `FindFoot` (Richtung aus dem Schwerpunkt der Eingangs-Tiles). Mitgeliefert `DragonData/Hoehleneingaenge/Original nach Süden|Osten (Stempel).dmsv.json` (aus `Stamp` erzeugt). „Bereich → Muster“ → `CaptureEntrance`, Ordner `CaveEntrancePresets.Folder` (Einstellungen) statt Programm-Ordner. LIESMICH-/README-Dateien werden beim Laden übersprungen.
40. **Neu (Werkstatt 50)** Höhlen-Werkstatt: `CaveToolForm` normales Fenster mit `AddPage` / `ShowPage`, Host `Adopt` / `Release` (Form `DragonMapStudioForm.CaveWorkshop.cs`: Abschnitte per `_sectionKeys` in Reiter verschieben, Platzhalter, zurück beim `FormClosing`), `Dialogs/CaveEntranceEditor.cs` (Liste, `TemplatePreview`, Raster ID+Z, Statics-Text, Speichern in `CaveEntrancePresets.Folder`). `CaveEntranceBuilder.RebuildAll` + `IsoMapView.RebuildEntrances` (Remove + Stamp am Fuß). Nav-Texte „Höhle“ / „Stempel“, Knopf oben in beiden Reitern.
41. **Fix (Werkstatt 51)** `CaveEntranceBuilder.Stamp`: Berg-Felder neben beiden Rahmen (Reihe 1 = Rahmen-Höhe, Reihe 2 = Bogen-Höhe) werden genau gesetzt (auch abgesenkt) – vorher zogen hohe Nachbarn die O/S-Ecken von 01D5/01D6 (Ost 01D8/01D9) hoch → schwarze Löcher. Test: Eckenhöhen aller 01D3–01DB ≤ oben, 16 Fälle. Mitgelieferte Muster neu erzeugt.
42. **Neu (Werkstatt 52)** `Core/CaveLog.cs` (Write: vorher aus `RecentSteps` + Old-Werten, Raster, `Check` = Ecken O/S/W > Tile + 12 und Eingangs-Tiles ohne Mund; Snapshot; Datei `SettingsFolder/Protokolle`). `IsoMapView.LogCave` nach Stempel / Ein-Klick / Muster / Entfernen / Nachbauen / Pinsel-Zug (Höhle, Eingang), `LogAreaNow`, `CaveLogging` (`StudioSettings.CaveLogging`). `CaveEntranceBuilder.CloseHoles` + `IsoMapView.CloseEntranceHoles`. Werkstatt-Reiter „Protokoll & Quellen“.
43. **Fix (Werkstatt 53)** Aus dem Nutzer-Protokoll: Übergangs-Regeln (vermutlich gelernt) setzten Eingangs-Tiles in den Berg neben dem Eingang. `CaveEntranceBuilder.GuardTransitions` (Übergänge nach Stempel / Entfernen / Nachbauen: Berg- und Eingangs-Felder und neue Eingangs-Tiles zurück), `SuspiciousRules` → `CaveLog.RulesWarning` (Log + Protokoll), `CloseHoles`: Rahmen / Bogen ohne Mund (01DB / 0000–0002) in den 8 Nachbarn → Berg (Höhe bleibt). Test mit dem echten NACHHER-Raster: 10 Tiles zurück, Prüfung 0 / 0.
44. **Neu (Werkstatt 54)** `DragonMapStudioForm.EditorCaves.cs`: `EditorEntrance` (X, Y, Pattern, Height) in `<Karte>.eingaenge.json`, Knopf neben `tsbCaveStamp2D`, Markierungen per `MapCanvas.OverlayPaint` / `MapToClient`, `NoteEditorEntrance` aus `MapCanvas_ToolClicked`, `ApplyEditorEntrances` nach `BuildCgiFromEditor` / `RebuildCgiArea` → `IsoMapView.ReplaceEntrance` (Remove + Stamp am Fuß bzw. `PlacePresetCore`, Übergänge geschützt). `StudioSettings.EditorEntrancePattern/Height`. Abgleich-Modus 3 „Sofort“ (Timer 700 ms), `ThumbSoon` (Übersicht nach jeder Änderung).
45. **Fix (Werkstatt 55)** Kern: `CaveEntranceBuilder.PresetAnchor(..., out groundZ)` richtet am mittleren Mund aus (Feld davor = Fuß), `PlacePreset(keepMountain, groundZ)`, `ReplaceAt` (Remove + Stempel / Muster) – benutzt von `IsoMapView.ReplaceEntrance` und `ApplyEntrancesToPreview` (Live-CGI + V-Vorschau in `ShowPreviewWindow`). `MnuUndo/Redo` → `LiveAt`. `StudioSettings.PresetKeepMountain` ↔ `IsoMapView.PresetKeepMountain`.

46. **Neu (WorldForge 56)**
    * **Welt-Generator WorldForge** als eigenes Teilprojekt in `DragonMapStudio/WorldForge/`.
    * Am Studio geändert: nur `DragonMapStudioForm.WorldForge.cs` (Menü, `TakeWorldForgeResult` speichert BMP + `.statics.bin` im Projektordner, `SetMap`, optional `StartBuild`), eine Zeile `InitWorldForge()` in `DragonMapStudioForm_Load`, der `.csproj`-Eintrag und `en.txt`.
    * **Phasen** `WfForge.Build`: `WfGround` (Formen Insel / Ring / Vulkan / Atoll mit Domain-Warp, Gebirgszug, See, Themen-Gelände, Strände, Mehrheits-Filter), `WfWater` (Dijkstra-Flüsse zum Meer, Lava, Schelf mit Wasser-Statics), `WfSettlements` (Städte mit Raster, Häuser aus `UoArtCache.Multi` 0x64–0x9F, Laternen / Planken über `BridgeKit.Find`, Hafen, MST-Wege, Brücken), `WfFlora` (Dragon-Item-Dateien je Gelände, Haine), `WfDungeons` (Eingänge 2×2, `Builders.Plan` im Dungeon-Bereich).
    * **Ausgabe:** `ToColorMap` (`NearestIndex` Gruppe + Höhe), `ToLayer` (`Complete = false`, die Dragon-Item-Regeln bleiben aktiv).
    * **Grundlagen:** Elemente, Skizze / Bild (`WfSketch`: Gelände-Farben, gerendertes Bild per Farberkennung, Umriss; isometrisch für die Galerie-Raute), Studio-Karte (`FromColorMap`, unbekannte Gruppen bleiben als `WfTerrain.Keep`).
    * `WfRandomWorld.Archipelago` erzeugt einen Archipel wie die „Sundered Sea“.
    * **Getestet ohne Oberfläche** (Konsole mit IMod13-Regeln):
      * Archipel 2304×1600 in 3,7 s, Compiler-Ausschnitt ok.
      * Galerie-Bild → gleiche Inseln.
      * Studio-Karte → 99 % gleiche Farben.
      * Häuser nur mit Test-Multis (`WfSettlements.OverrideHouses`).
    * **Oberfläche, echte multi.mul / TileData und Client noch nicht getestet.**

47. **Neu (WorldForge 57)**
    * **Küsten:** Ursache der Zickzack-Streifen war das Küsten-Profil des Compilers (`CoastProfile` / `CoastWaterStatics` 1797–179c, Meeresgrund 0064 auf −15).
      * `StartBuild` hat dafür den optionalen Parameter `adjust`. „Übernehmen + MUL bauen“ schaltet die Compiler-Küste je nach `WfWaterSettings.CompilerCoast` ab oder setzt die WorldForge-IDs.
      * Schelf neu (`WfWater.Shelf`): nur vor Sand, Breite 6 mit Rauschen, Boden −8, Statics 3cb0/3cb1/3cae absolut auf −5, Rand-Ring abgedeckt, keine Einzel-Tiles.
      * Strand flach (Z 0 am Wasser), Breite 6.
    * **Bewuchs-Regeln:** `Names` (TileData-Namen-Suche `WfFlora.ByName`, ohne Wand/Dach/Tür/Fläche), `FixedZ`, `Patterns` (gelernt). Ab Werk Strand-Deko und Seetang/Korallen auf dem Schelf.
    * **Bereiche** (`WfFeatureKind.Region`, `WfRegionAction`):
      * zu Meer und zu Land in der Grund-Phase,
      * NoTowns,
      * DenseFlora,
      * nach den Phasen `WfRegions.ApplyAfter`: Reroll baut die Welt mit anderem Seed und übernimmt Tiles mit gleicher Land/Wasser-Art, mit Höhen-Naht; ClearFlora; ClearStatics.
    * **Vorlagen** (`WfTemplate`, `*.wftemplate.json` in `WorldForge/Vorlagen`): Gelände, Höhe, Farbe, Statics absolut. Eingesetzt mit `WfTemplates.PasteAll` (Protected).
    * **UO-Karte als Grundlage** (`WfBase.MulMap`, `WfMulMap`): `MulMapIO` + `MapToBitmapConverter`, unbekannte Tiles mit freier Farbe → aus den Nachbarn erraten (`WfWorld.Uncertain`), Land ≤ −3 → Schelf, genaue Höhen, Statics absolut.
    * **Lernen** (`WfLearn.Learn` → `WfStyle`, `*.wfstyle.json` in `WorldForge/Stile`):
      * Pflanzen-Muster je Gelände (Tile-Stapel ≤ 4, ohne Orte), Dichte, Gruppen (Nachbar-Statistik),
      * Wasser-Statics → `ShelfStatics`,
      * Küsten-Profil, Strand-Breite.
    * **Genaue Höhen:** `WfForge.ToLayer(w, map, rules, p)` schreibt Abweichungen ≥ 2 von der Farb-Höhe in `StaticsLayer.Heights` (Grenze 6 Mio.).
    * **Oberfläche:** Strg + Ziehen = Auswahl, Rechtsklick-Menü (Bereich-Aktionen, Vorlage, Element neu würfeln / aus / löschen), Extras (UO-Karte, Stil lernen / anwenden, Vorlage speichern / einsetzen), Raster der Bewuchs-Regeln mit Namen / Z / Quelle.
    * **Getestet:** Welt → MUL (Compiler) → als UO-Karte laden: mittlere Höhenabweichung 0,52. Stil lernen: Schelf-Statics erkannt, Küsten-Profil −0,7…10. Stil anwenden, Vorlage, Reroll, ClearFlora, ToSea laufen, Vorschau ok.

48. **Fix (WorldForge 58)** „UNUSED“ an den Küsten:
    * Die Video-IDs 3cb0/3cb1/3cae gibt es im Client des Besitzers nicht.
    * Neu `WfValid.Static`: ein Name, der mit „unused“ beginnt, oder fehlende Art macht ein Static ungültig. Am Ende von `WfForge.Build` werden alle ungültigen Statics entfernt (Protokoll). Auch die Namen-Suche und die Schelf-Statics prüfen damit.
    * Schelf-Statics wie Dragon: `WfWater.WaterEdges` liest die Static-Übergangsregeln der Wasser-Gruppe (Water2x.txt) und wählt die Maske (A = Wasser/Schelf, B = Land) → Ufer-Kanten 17xx, in der Fläche 1797–179c. `ShelfCoverEdge` ist ab Werk aus.
    * `<karte>.worldforge.txt` neben der übernommenen Karte; `StartBuild` → `ApplyWorldForgeHints` setzt Küsten-Profil, Wasser-Statics und Glätten auch beim normalen Bauen.
    * `WfLearn.ExtractTowns`: Gebäude-Gebiete (Tiles mit ≥ 3 Statics in 16er-Zellen) → Vorlagen. Dafür gibt es eine Frage nach „Stil lernen“.

49. **Neu (WorldForge 59)**
    * **Küste wie CentrED#** (`WfWater.Coastline`, Port des `CoastlineTool` aus kaczy93/centredsharp):
      * Land-Tiles am Wasser: Richtungen der Wasser-Nachbarn (N, Right, E, Down, S, Left, W, Up), Kontext-Tile NW.
      * Absenken auf −15 / −9 / −5 / −3, Static auf −5: Kanten 179d–17ac nach Tabelle, Wasser 1797–179c, wenn das Kontext-Tile Wasser ist oder abgesenkt ohne Kante.
      * Pflanzen der Reihe werden entfernt; die Reihe steht in `WfWorld.CoastRing`.
      * Modus `WfWaterSettings.CoastMode` (CentrEd ab Werk, Shelf, Dragon).
    * **Compiler:** neue Optionen, beide ab Werk aus:
      * `SkipStaticTransitionGroups` (hex, in `Compile` für Static-Regeln),
      * `ExtraHeightsAfterTransitions` (Höhen-Ebene nach Land-Übergängen / Unebenheit / Küste noch einmal setzen).

      Beide werden über `<karte>.worldforge.txt` gesetzt.
    * **Korrektur-Lauf** `WfFix.Run`: `MapFixer.Fix` auf der Farbkarte der Welt, Änderungen zurück in die Welt (Gelände aus der Gruppe, Höhe aus der Farbe), `WfWorld.Fixed`, Protokoll je `MapFixEntry`. Läuft vor der Küstenlinie. Einstellungen in `WfFixSettings`. Die Vorschau „Korrekturen zeigen“ färbt korrigierte Tiles magenta und die Küste türkis.
    * **Test** (1024², echter Compiler, MUL gelesen):
      * 14 967 Küsten-Tiles, 97 % genau auf der geplanten Höhe,
      * 9 429 Küsten-Statics, kein Tile mit doppeltem Wasser-Static,
      * Korrektur-Lauf 16 717 Tiles (Streifen, Brücken, Sumpf, Berg-Höhe, Sprünge).

50. **Fix (WorldForge 60)**, Fehler aus den Bildern des Besitzers, mit Test nachgemessen:
    * **Wasser-Flecken am Strand:** `WfFix.Run` übersetzte korrigierte Sand-Tiles (Gruppe 05) zu `Shelf` (Wasser) zurück. Die Küstenlinie setzte dort Wasser-Statics.
      * Rückweg jetzt Sand → Desert/Beach.
      * Kleine Wasserflächen im Test: von 220 auf 3.
    * **Gras-Ring auf Schnee:** IMod13 hat keine Übergänge zwischen 07/16/17, der Korrektur-Lauf setzte Gras als Brücke.
      * Das Schnee-Thema ist jetzt nur noch 07, Wälder kommen als Pflanzen (snowforest.txt in Hainen).
      * Ebenfalls ohne Übergang und darum entfernt: Wüste/Savanne → Dirt, Lichtung in Wald → Gras. Strand und Flussufer bei Schnee = Schnee.
    * **Schwarze Streifen in Bergen:** Die Berg-Farben haben grobe Höhenstufen (35 → 50), vom Fixer geänderte Tiles sprangen darauf.
      * Neu `WfFix.LimitSlopes` (Stufe ≤ 10, Küstenreihe ausgenommen).
      * Berg-Ringe 14…80 in Schritten von 6, MaxMountainStep 10.
      * Stufen > 12 außerhalb von Küste und Wasser: 0.
    * **UNUSED:** `WfValid.IsPlaceholder` erkennt das Platzhalter-Bild (dieselbe Art bei ≥ 6 namenlosen IDs, Hash der Pixel) → ungültig.
    * **Küsten-Art `Gallery`:** Schelf-Band + Küstenlinie. Band-Statics aus der TileData-Suche „shallow“, sonst 1797–179c. Rand-Ring abgedeckt, keine doppelten Wasser-Statics (auch nicht auf der Küstenreihe).

51. **Fix (WorldForge 61)** Keine Küste kam in der CGI-Ansicht an:
    * Die Hinweise (`ApplyWorldForgeHints`) hingen nur an `StartBuild`. CGI-Bau, Live-CGI und Vorschau nutzen `CurrentBuildOptions()` und bauten mit Küsten-Profil an.
    * Mit Test nachgestellt: ohne Hinweise 86 224 Tiles 0064, 0 % geplante Küsten-Höhe; mit Hinweisen 0 Tiles 0064, 100 %.
    * Jetzt wendet `CurrentBuildOptions()` die Hinweise der offenen Karte an (ohne Log, mit Log in `StartBuild`).
    * **Küsten-Prüfung:**
      * `TakeWorldForgeResult` schreibt `<karte>.worldforge-kueste.txt` (x y z static je Küsten-Tile).
      * Nach „Aus Editor-Karte bauen“ (`Cgi.cs` → `CheckWorldForgeCoast`) wird verglichen: Höhe, Tile-ID, Static, Meeresgrund 0064, Wasser-Statics, aktive Compiler-Optionen → `<karte>.worldforge-pruefung.txt` + Log.
    * `WfFix.RemovePonds`: Wasserflächen ≤ 4 Tiles ohne Fluss/See-Flag werden Land (sonst Dragon-Übergangskachel mit Wasser-Static = blaue Raute am Strand).

52. **Neu (WorldForge 62)** Text-Umgebung zum Fehler-Markieren, Küste ohne braune Zacken:
    * **Marker:** `WfInspect.Describe` gibt für ein (2r+1)²-Feld als Text-Raster aus: gebaut Land-ID / Z / Anzahl Statics, Farbkarte Farbe / Gruppe / Farb-Höhe, Höhen-Ebene, Küsten-Plan Z / Static, WorldForge Gelände / Höhe, alle Statics mit Z und Namen, Statics-Ebene, Compiler-Optionen.
      * Studio: CGI-Rechtsklick ▸ „WorldForge: Fehler hier markieren …“ (Notiz) → `<karte>.worldforge-fehler.txt` + Zwischenablage. Menü WorldForge ▸ Fehler-Datei öffnen / leeren.
      * WorldForge: Auswahl ▸ „In CGI ansehen“ (`WfCgiForm`, IsoMapView, Ausschnitt ≤ 512² mit dem echten Compiler und `AdjustBuild`, Hover-Info mit Plan + WorldForge-Daten, Rechtsklick-Marker) und „Als Text auswerten“ → `WorldForge/Protokolle/worldforge-fehler.txt`.
    * **Küste:** neue Option `CoastDepth` (Soft ab Werk: Küsten-Reihe = Wasser-Höhe − 1, also −6, Klippen eingeschlossen; CentrEd = −15/−9/−5/−3) und `CoastDragonShoreTiles` (ab Werk aus).
      * Neue Compiler-Option `SkipMapTransitionGroups` (ab Werk leer, über die Hinweise auf „02“). Unter den Wasser-Statics bleibt Sand, Dragons braune Sand/Wasser-Kacheln kommen nicht darunter.
      * Test (CGI-Weg): Küsten-Reihe 0016–0019 auf −6, Statics 17a3/17a8/17ab… auf −5, 100 % Höhe wie geplant, kein 0064.
    * `AdjustBuild` / `CoastPlan` aus `TakeOver` herausgezogen (auch für die CGI-Ansicht in WorldForge).

53. **Neu (WorldForge 63)** Knopf „Selbsttest (Bilder + Bericht)“ (`WorldForgeForm.RunSelfCheck`, `WfSelfCheck`):
    * Baut die Welt, falls nötig.
    * `PickSpots` wählt Küsten in 8 Richtungen (je Sektor eine lange Strecke, ≥ 120 Tiles auseinander), Landzunge, Bucht, Schnee-Küste, Flussmündung, Stadt und Berg.
    * Für jede Stelle: `BuildCutAsync` (64², echter Compiler, `AdjustBuild`), `CheckCut` (Küsten-Höhe, fehlendes / verdecktes Wasser-Static, Nicht-Sand unter Sand-Küste, 0064), `RenderCgi` (unsichtbare IsoMapView → `DrawToBitmap`, nah und weit) als PNG, `WfInspect`-Raster.
    * `CheckWorld`: Einzel-Kacheln, Stufen, Nachbarn ohne Übergang. `FetchGallery`: 4 Galerie-Küsten (Ebene 9, 3×3).
    * Ausgabe in `WorldForge/Pruefung/<Zeit>/` (bericht.txt, stellen_raster.txt, PNGs) + ZIP.
    * Test ohne Oberfläche (1024²): 11 Küsten-Stellen mit Höhe falsch 0, Static fehlt 0, verdeckt 0, 0064 = 0.

54. **Fix (WorldForge 64)** nach dem ersten Selbsttest-Paket des Besitzers (Bilder mit seinen Grafiken):
    * Zahlen alle in Ordnung (Höhe, Statics, kein 0064), aber die Küsten-**Form** war zerfranst: Sandzungen, Ein-Tile-Wasserlöcher, eckige Einschnitte.
      * Neu `WfGround.SmoothCoastline`: Box-Filter (Summed-Area) über die Land/Wasser-Maske, Schwelle 0,5, 2 Durchgänge, Radius `CoastSmooth` = 3.
      * Dann `RemoveSmall` für Land < 4r² und Wasserlöcher < 8r².
      * Feines Küsten-Rauschen von 0,35 auf 0,12 und Maßstab 26 → 60.
    * Quadrate im Sand = Strand-Deko „rock“ fand bodenartige Statics. „rock;rocks“ raus („boulder“ statt dessen), dazu `WfFlora.LooksLikeFloor` (Art 42–46 px breit, ≤ 46 hoch = Boden-Raute).
    * Fels-Klippen mit Stufen am Meer: Berg-Tiles nahe dem Meer höchstens Basis + 4·Abstand.
    * Flüsse in Geraden: Schlängel-Versatz quer (Perlin, Amplitude 14·Mäander, an Quelle und Mündung gedämpft).
    * Galerie-Bilder fehlten: Cloudflare lehnt Anfragen ohne User-Agent ab (403). User-Agent gesetzt, Fehlertext im Bericht.

55. **Neu (WorldForge 65)** nach dem zweiten Selbsttest-Paket:
    * Grüner 1-Tile-Strich zwischen Strand (05) und Savanne (1a): Dragon hat keinen Übergang, der Fixer setzte eine 1-Tile-Gras-Brücke.
      * Neu `WfFix.BridgeBelts` vor `MapFixer.Fix`: für Nachbar-Paare ohne Übergang eine Brücken-Klasse mit Übergang zu beiden (Gras, Dirt, Prärie, Ödland, Wald, Wüste, Fels), Radius 1–4 mit Rauschen, nie auf dem Strand.
      * Fixer-Brücken im Test: 6 336 → 2 779.
    * **Muster aus dem Editor:** CGI-Rechtsklick in einen markierten Bereich (Werkzeug „Bereich“):
      * „WorldForge: Bereich als Vorlage speichern“ (`SaveAreaAsWorldForgeTemplate`): Farben exakt (Terrain Keep), Höhe aus der CGI, Statics absolut.
      * „WorldForge: Stil aus dem Bereich lernen“ (`LearnWorldForgeStyleFromArea`, `CgiAreaToWorld`; bei geladenen MUL ohne Farbkarte Farben aus `MapToBitmapConverter`).
      * Test: Vorlage eingesetzt, 99,6 % gleiche Farben, alle Statics.
    * `WfLearn`: Wasser-Statics 1797–17b2 und nasse Teile zählen nicht als Pflanzen. Kleine Bereiche (< 40 000 Tiles) lernen ab 20 Tiles je Gelände.
    * `WfGround` ist jetzt public (Studio nutzt `FromColorMap`).
    * Galerie-Abruf beim Besitzer scheitert an der Windows-Firewall („Zugriff auf einen Socket … unzulässig“).
56. **Neu (WorldForge 66)** Schnellleiste und Korrektur-Muster (Wunsch des Besitzers: Statics schnell anpassen, Korrekturen merken und automatisch anwenden):
    * `WfQuickBar` (SizableToolWindow, Lage in `WorldForge\schnellleiste.json`, beim Start wieder offen, wenn sie offen war). Menü WorldForge ▸ „Schnellleiste (CGI) ein / aus“, CGI-Kontextmenü „Schnellleiste ein / aus“ (`ToggleQuickBar`).
    * `IsoMapView.QuickBar.cs`: `MapShown`, `ApplyChanges` (ein Undo-Schritt), `RaiseAreaLandOnly`, `SelectSameInArea`. Sonst werden vorhandene Funktionen genutzt (MoveSelection, CopySelection, BeginPaste, DeleteSelection, RaiseArea …).
    * `WfCorrection`: `Snapshot` (Bereich + 1 Rand), `Learn` (Vergleich vorher/nachher, relevante IDs = geänderte Statics, Abstimmung je Lage), `Plan` (StaticChange/LandChange).
      * Genaue Lage: `Boden/4|Wasser-Maske|id@relZ`. Grobe Lage: `~W/L|Maske|ids`. Erst genau, dann grob.
    * Test: 10 Tiles von Hand (17a8 → 17a5, Land −1) → ganze Karte 825 Tiles, 17a8 von 872 auf 37.
    * Besitzer: das helle Flachwasser der Galerie sind dieselben Statics, nur transparent gezeichnet (kein eigenes Grafik-Set).
57. **Neu (WorldForge 67)** Wunsch des Besitzers: breite, unabhängige Schnellleiste mit Symbolen und Tooltips, Textur-Zeile, Automatik-Skripte (auch bei der Erstellung), Wasser durchsichtig je Static, Speichern / Undo / Redo, sichtbares Abarbeiten:
    * `WfQuickBar` + `WfQuickBar.Designer.cs` (ToolStrips mit Flow-Layout, Tag = Schlüssel für Symbol + Aktion `Run`), `WfQuickIcons` (gezeichnete 24×24-Symbole, sonst `ToolIcons`), `WfQuickBarHost` (Studio-Funktionen: Katalog, Textur setzen, SaveCgi).
    * `WfAutomation.cs`:
      * `WfPopulation` (Besetzung: je Boden `GroundOf`, Chance belegt bei 0/1/2 belegten Nachbarn West/Nord, Static-Sätze).
      * `WfAutomation` (Liste, aktiv-Datei `automatik-aktiv.txt`, `ApplyActive`, `Describe`, `Export`).
      * `WfSeeThrough` (Zwilling mit Translucent in Art + TileData, `durchsichtig.json`, `SaveFiles`).
    * `WfCorrection`: `NewLand` (Textur) je Regel. Nur Land geändert → die Statics auf den Tiles sind die Lage. Statics werden nicht neu gesetzt, wenn sie gleich bleiben.
    * `IsoMapView.QuickBar.cs`: `SelectedStatics`, `ReplaceSelectionIds`, Markierungen (`SetAutoMarks`, `DrawAutoMarks` – eine Zeile in `OnPaint`), `ApplyStepwise` (BeginLand / EndLand = ein Undo-Schritt, Timer, orange Linie, Kamera folgt).
    * Automatik nach dem Bau: `ApplyWorldForgeAutomation` nach `CheckWorldForgeCoast` (nur Karten mit .worldforge.txt), `WorldForgeForm.BuildCutAsync`.
    * Test: Besetzung 2 086 → geleert → 1 678 Statics; Textur-Korrektur aus 10 Tiles → 839 von 872 Küsten-Tiles (17a8) bekommen 0019.
58. **Fix (WorldForge 68)** Besitzer: Schnellleiste reagierte nach dem Markieren nicht (erster Klick ging verloren, kein aktiver Zustand):
    * `WfClickStrip` (ToolStrip, WM_MOUSEACTIVATE → MA_NOACTIVATE, über der Muster-Liste MA_ACTIVATE); Designer nutzt sie für tsMain / tsLand / tsAuto.
    * `SyncState` (alle 200 ms): Werkzeug-Knöpfe Checked wie `isoView.Tool`, Knöpfe Enabled nach Auswahl / Bereich / CanUndo / CanRedo, Titel mit Zustand. Nach jedem Knopf Owner aktivieren + `isoView.Focus()`.
    * Alte CGI-Werkzeugleiste nicht verändert.
59. **Neu (WorldForge 69)** Wunsch: runde Pinsel mit Radius, die gleichmäßig senken / heben (Küsten in Schichten), Pipette zum Kopieren und Setzen der Textur, Vorlagen + Ordner für Beispiele im Projekt:
    * `IsoTool.EvenRaise / EvenLower / EvenLevel` (am Ende der Enum) → `IsNewBrush` → `ApplyEvenBrush` in `IsoMapView.EvenBrush.cs`. Je Kachel einmal pro Strich (`_strokeCells`), Halten = neuer Durchgang (Timer, nur bei stillstehender Maus), Pflanzen mit, Wasser-Statics bleiben. Alte Pinsel unverändert.
    * Schnellleiste: Pinsel-Knöpfe, Radius (0–30, `SetRadius` synchronisiert `tscCgiBrush` bis 16), Stufe, Statics mit, Halten wiederholt. Pipette übernimmt Textur + Höhe (`SetLand(id, z)`).
    * `WfHeightProfile` / `WfHeightPattern` (`*.wfhoehen.json`, Ordner Hoehenprofile): Abstand vom Ufer mit Vorzeichen (Land / unter Wasser-Statics, BFS 8er-Nachbarn bis 16), Median je Boden + Reihe, Plan setzt Höhen, Pflanzen mit. `WfAutoKind` statt IsPopulation.
    * `WfExamples` + Ordner `WorldForge/Beispiele` (LIESMICH, Kategorie-Ordner mit Namensvorschlägen, `_Format-Beispiel_Kueste_Sand_flach_01`).
    * Test: Profil am verwackelten Küstenstück 2,28 → 0,87 Z mittlere Abweichung.
60. **Neu (WorldForge 70)** OSI-Küste nach den Notizen des Besitzers (UO-Caeri `B2MRender`, Carmen Schier):
    * `WfOsiCoast.Plan(map, area, WfOsiSettings)`:
      * Uferreihe (Land mit Wasser in 8 Nachbarn) → −15 (oder CentrED / bleibt), Randstück nach CentrED-Tabelle auf −5.
      * Wasser-Reihen 1..Rows (BFS 8er) → Land-Tile aus `RowTextures` je Reihe auf −15 + 44er auf −5.
      * Reihe Rows+1 → Kartenwasser auf −5.
    * `BuildOptions.PostProcess` (neu, ab Werk null, JsonIgnore): läuft in `Build` vor `WriteFiles` bzw. vor der Rückgabe von BuildInMemory, auf einer MapData über `_tile` / `_z` / `_statics`.
    * `WfCoastMode.Osi`, `WfWaterSettings.Osi`. `AdjustBuild` → `WfOsiCoast.Attach` (ConditionalWeakTable für den Hinweis `OsiCoast=<json>` in `<karte>.worldforge.txt`, `ApplyWorldForgeHints` liest es).
    * `WfSeeThrough.KnownTwin` (legt nie an, sicher im Bau), `EnsureTwins`, `OriginalOfSafe`. Schnellleiste: OSI-Küste, OSI-Einstellungen (PropertyGrid, `osi-kueste.json`), Wasser-Kopien anlegen.
    * `ParseRange` (Bereiche `0016-0019`; `WfProject.ParseIds` / `HexList.Parse` können keine Bereiche).
    * Offen: Low-Küste (ShiftDownInLow + Anschlussregeln), Eck-Items (x+1, y+1) Z+11, braune Standard-IDs vom Besitzer.
61. **Neu (WorldForge 71)** Caeri-Karte des Besitzers ausgewertet (UOP map0 1448², `statics.ext.mul` „UOSX“, 12-Byte-Sätze x, y, z, 3×0, id uint32):
    * Land −50, ganzes Meer Sand −65 + 13040 auf −55, Randstücke auf der ersten Wasser-Kachel nach Land-Maske (Tabelle in `Beispiele/Analyse_Caeri_Karte.md`), Ecken 13045/13048 teils (x+1, y+1) Z −44.
    * Beispiel-Ausschnitte `Beispiele/*/Caeri_*` (Text). `WfOsiSettings.Rows = 0` = ganzes Meer (`CaeriPreset`), Knöpfe OSI / Caeri im Einstellungs-Dialog.
    * Offen: `ItemTransition-Translucent.txt` / `-Water.txt` vom Besitzer → 1:1-Zuordnung Caeri ↔ 179d–17ac, Caeri-Karten (ext.mul) ins Studio laden.
62. **Neu (WorldForge 72)** Küsten-Baukasten nach UO-Caeri-Quellcode (Besitzer hat `UO-Caeri-main.zip` geschickt; Repo privat):
    * `Core/CoastBuilder.cs` + `CoastStyle` (Stil-Dateien `DragonData/Kuesten/*.txt`, key = value, `CoastStyleNameConverter`).
      * Uferkachel = Land neben Wasser (Dragon setzt die Übergänge auf die Land-Seite) bzw. Gruppen-Maske aus dem Compiler.
      * Höhe nach Ecken-Modell (Land W / N / NW → Land-Höhe, sonst Boden).
      * Ein Randstück nach `PickSlot` (cnt 0 Spitze, 2 Ecke, sonst Kante S, W, N, O), Eck-Versatz (x+1, y+1) Z+11 wenn Wasser.
      * Wasser: Boden −15 / 44er −5 relativ zur häufigsten Ufer-Land-Höhe je Gewässer. `Rows` 0 = ganzes Meer.
    * `BuildOptions.CoastStyleName` (ab Werk Caeri-High, `Dragon (alt)` = alte Küste) + `CoastWaterGroups`. `NewCoast` schaltet CoastProfile / SmoothCoast / CoastWaterStatics und die Static-Übergänge der Wasser-Gruppen ab. Gebaut vor `PostProcess`.
    * WorldForge: `CoastMode` ab Werk Osi (= Baukasten), `WfWaterSettings.CoastStyle`, Migration `WfProject.CoastRules < 72`. `AdjustBuild` setzt `CoastStyleName` (alte Modi → Dragon (alt)). Hinweis-Datei schreibt / liest `CoastStyleName` / `CoastWaterGroups`. `WfOsiSettings` ist nur noch für alte Projekte da.
    * Test: siehe LIESMICH_WorldForge 72 (Plateau-See relativ korrekt).
    * Offen: Caeri-Low-Küste, Caeri-Karten (ext.mul) direkt laden, braune IDs für OSI-Carmen vom Besitzer.
63. **Neu (WorldForge 73)** Besitzer: „im Test ist nix von Küsten dabei, Altlasten raus“:
    * `CoastBuilder.Verify` (plant neu in Bereich + 1, vergleicht Land / Wasser-Statics je Zelle) und `Grid`. Eingehängt in: `CheckCoastStyle` (Studio nach CGI-Bau, Bericht `.kuesten-pruefung.txt`, Marken), Schnellleiste „Küste prüfen“, `WfSelfCheck.CheckCut` (mit `options`).
    * `WfSelfCheck.Ring(w)` statt `w.CoastRing` (der fehlt beim Baukasten → vorher keine Küstenstellen). Neue Stelle „Ufer auf Höhe“.
    * Behoben: Deko auf Uferkacheln (`IsDeco`: alles ohne Surface / Wall / Door / Roof / Bridge / Window), Landzungen ohne Land → Meeresboden, Pfützen (Wasser-Static auf Bodenhöhe) ≠ Meer (`IsSeaCell`: Mitte-Item über dem Boden). `CheckWorldForgeCoast` aus bei Küsten-Stil, alte Plan-Datei wird gelöscht.
    * Test: ganze Welt 0 Abweichungen, Selbsttest-Ablauf 15 Stellen 0 Probleme.
64. **Neu (WorldForge 74)** Wunsch: Küsten-Keil in Ringen, Berg-Ringe aus Grashöhe, alte OSI-Küste in gezeichneter Region, alles definierbar / einlesbar:
    * `Core/RingProfile.cs` (Mode CoastLand / CoastSea / Region, Values, RowsPerRing, Reference gemessen / fest, Apply Set / LowerOnly / RaiseOnly, Textures, Mask). Dateien `DragonData/Ringprofile/*.txt`.
    * `CoastStyle.LandRings` + `BaseHeight`. `CoastBuilder.Build` = Ringe, dann Küste. Wasserhöhe je Gewässer = Land am Ufer − `RingShoreOffset` (Wert Ring 2) → vor und nach dem Bau gleich.
    * Landzungen ohne Land-Nachbar werden vor dem Distanz-BFS zu Wasser (vorher zählten die Meeresboden-Reihen im Bau und in der Prüfung verschieden).
    * Schnellleiste: `Selection()` (Maske → Bounding-Box, `EditMask` begrenzt die Änderung), Ring-Profil-Dialog, Ringe anwenden. `WfAutoKind.RingProfile`. `WfFixSettings.MountainRingProfile`.
    * Stil `OSI-Original`. Tests siehe LIESMICH_WorldForge 74.
65. **WorldForge 75** (Besitzer: CGI-Bau dauert ewig, Schachbrett-Texturen, Licht):
    * `CoastBuilder`: `Index()` (Statics je Zelle in einem Durchgang), Caches je ID (`WetLandCache`, `WaterItemCache`, `DecoCache`, `OrigCache`, `TwinCache`; `ClearCache` bei neuer durchsichtiger Kopie). Verify 64 s → 7 s (1536²).
    * `CheckCoastStyle` läuft in `Task.Run`, Ergebnis per `BeginInvoke` (verworfen, wenn inzwischen neu gebaut).
    * `IsoMapView.SlopeLight` (Licht-Faktor). Schnellleiste: „Licht an Hängen“, „Immer Textur“ (`AlwaysTextures`), „Textur ersetzen“.
    * Erklärung Schachbrett: Art bei flacher Umgebung, Textur sonst (`NeighbourhoodFlat`, wie ClassicUO); Licht 1 + (zl − zr + zt − zb) · 0,035.
    * Ab jetzt bekommt der Besitzer nur die geänderten Dateien als ZIP.
66. **WorldForge 76** Licht wie CentrED# (`IsoMapView.Light.cs`): `CornerNormal` (Original: Kreuzprodukte der 4 Dreiecke um die Ecke in Welt-Einheiten 44/√2 und z · 4; ClassicUO: die CUO-Vektoren), `LightFactor` (Licht (0, 1, 1), Brightlight 1,5), `DrawLightOverlay` (PathGradientBrush über die Raute: Schwarz-Alpha zum Abdunkeln, Weiß-Alpha zum Aufhellen), `DrawGlobalLight` (Light Level 0–30). Nur Texturen bekommen Licht. Schnellleiste: Licht-Modell + Lichtstärke statt „Licht an Hängen“.
67. **WorldForge 77**
    * Schnellleiste „Wasser umschalten“ (`SwitchWater`: Mehrheit deckend → Zwillinge anlegen und tauschen, sonst zurück auf das Original; Auswahl / Maske / ganze Karte; ein Undo-Schritt).
    * Absturz behoben: `UoArtCache.Clear` gab die ungefärbten Statics frei. Das sind die Bitmaps des Ultima-Art-Caches, danach waren sie dort kaputt. Jetzt werden nur gefärbte Kopien freigegeben; `WfSeeThrough.TwinOf` ruft `UoArtCache.Forget(twin, id)` statt `Clear()`.
68. **WorldForge 78** Welt-Rezept (`WfRecipe`, `WfLandGroup`, `WfStampPlacement`, `WfRecipeForm`): Gruppen → `WfFeature` (Island / Ring / Atoll / Volcano + MountainRange / Lake je Insel, DungeonArea, Template), Formen über RadiusX / RadiusY (Streckung), Squareness, Roughness. Setzt BeachWidth, CoastMode Osi + CoastStyle, MountainRingProfile, CaveEntrances. „Aufbau zeigen“ (`ShowBuildUp`: Phasen nacheinander, je Bild 1,1 s). Test: Seed 4711 → 31 Elemente, gleiche Welt nach Speichern / Laden.
69. **WorldForge 79** „Meine Sets“ (`WfSetsForm`, `WfSetsHost`): Farb-Stempel (`ColorStampTools.LoadAll(ColorStampFolder)`), Vorlagen, Streu-Sets (`WfFlora.OwnScatterSets = AllScatterSets`). Platzieren per Klick (`WfPreviewControl.Placing`, Rechtsklick / Esc → `EndPlacing`), zufällig verteilen. `WfTemplate.Load` liest `*.dmstamp.json` (`FromColorStamp`: Terrain Keep + Farben, Alt, Statics). `WfRegionAction.Scatter` + `WfFeature.ScatterSet / ScatterDensity / RegionRound`, gesetzt in `WfFlora.Run`. Flora-Regel „Streu-Set: Name“. `WfFlora` ist jetzt public. Test: Stempel 12 × 8 mit Höhe 6 und 2 Statics, Streu-Fläche 291 Teile.
70. **WorldForge 80** Multis / Burgen auf der Welt und Häuser aus Vorlagen (`WfMultis`):
    * `WfFeatureKind.Multi` + `WfFeature.MultiSource` (multi.mul-ID, Datei, „Vorlage: Name“ = `plugins\MultiEditorTemplates.json` des MultiEditors), `MultiLevel`, `MultiMargin`, `MultiHeight`.
    * `WfMultis.PlaceAll` läuft vor `WfSettlements.Run`: Boden unter dem Multi auf die mittlere Landhöhe (Rand gemischt), Wasser → Dirt, `WfFlag.Building` (Städte / Bewuchs halten Abstand), Statics nur bei voller Größe.
    * Text-Multis: `0xID x y z flag` (Burg-Baukasten „Als TXT speichern“), UOA-Text, CSV; Ordner `WorldForge\Multis`.
    * Städte: `WfSettlementSettings.HouseSource` (multi.mul / Vorlagen / Ordner / Alle), `WfSettlements.AllHouses`.
    * Einsetzen: Kontextmenü „Hier hinzufügen ▸ Multi / Burg …“ (`InsertMulti`), „Meine Sets“ Filter „Multis / Burgen“.
    * Test: Burg 21×17 (429 Teile) auf Insel, Boden eben und Land, keine Bäume darauf; Städte 81 Häuser aus dem Ordner; Vorschau 0,3 ok.
71. **WorldForge 81** Caeri-Low-Küste im Küsten-Baukasten (`CoastBuilder`, nach UO-Caeri `src/Bmp/B2MRender.cs`: `ShiftDownInLow`, `ApplyLowJunctions`, `TargetHasOwnSameCorner`):
    * `CoastStyle.Line` (`CoastLine.High` / `Low`), Stil-Datei `Caeri-Low.txt` (Line = Low). High unverändert (Küsten-Test alt/neu gleich).
    * Plan rechnet erst die Randstücke aller Uferkacheln (Reihe 0 Kante S W N O, 1 Ecke SO SW NW NO, 2 Spitze SO SW NW NO), dann die Lage: High-Eck-Versatz, Low-Verschiebung nach (x+1, y+1) mit gleichem Z, 44er darunter entfällt; dann Caeris Anschlussregeln (rechte / linke Spitze, Treppen-Ende, Treppen-Anfang, Bucht-Ecken A/B, große Ecke auf Gerade).
    * Varianten wie bei Caeri: „base“ = kleinere Caeri-Nummer, „twin“ = größere (klassisch umgekehrt: 13041 + k ↔ 17ac − k).
    * Versetzte Stücke nur noch auf Felder im Bereich (deren alte Wasser-Statics werden entfernt); Stücke von Ufern knapp außerhalb kommen herein. Gleiche Stücke doppelt auf einem Feld fallen weg.
    * Erneutes Bauen / Prüfen ohne Wasser-Maske: Wasserfeld auch, wenn ein Low-Stück (Kante N / W, Ecke N+W, Spitze NW) oder ein Wasser-Stück auf Meeresboden-Textur über dem Boden liegt. Test: 200 Gras-Inseln zweiter Bau ohne Änderung, Prüfen ohne Befund. Grenzfall Sandstrand + Sand-Meeresboden: einzelne Felder (~1–2 je Insel) können beim zweiten Bau ohne Maske kippen; der Compiler gibt die Maske mit.
    * Braune Meeresboden-IDs: weder im Netz noch in UO-Caeri (dort „Wasser: OSI (noch nicht gebaut)“) – kamen dann aus den map0-Bereichs-Auswertungen des Besitzers (siehe 72).
72. **WorldForge 82** OSI-Meeresboden aus der echten map0 (Bereichs-Auswertungen x 11–63 / y 13–54 und x 2076–2110 / y 2735–2774):
    * `CoastStyle.SeabedRings` (Ringe mit |, je 12 IDs: Kante N O S W, Ecke N+W N+O O+S S+W, Spitze NW NO SO SW; „innen:“ = Richtung zum Ufer, „außen:“ = zur nächsten Reihe), `OuterRaise`, `MapWaterEdge` / `MapWaterEdgeZ`.
    * Ring 1 innen 0050–0053 / 004c–004f / 0054–0057, Ring 2 außen 005e 005f 005c 005d / 0062 0063 0060 0061 / 005a 005b 0058 0059, Füllung 0064 (0052, 004f, 0057, 005e, 0063, 005b nur aus der Nummernfolge abgeleitet).
    * Rand: Meeresboden mit Kartenwasser im W / N / NW auf −5; Kartenwasser mit Meeresboden im N / W: 1796 auf −5 und +5. Erneutes Bauen erkennt den angehobenen Rand (44er auf dem Boden einer Meeresboden-Textur).
    * Stil `OSI-Map0` (6 Reihen, Land-Ringe OSI-Ufer), `OSI-Carmen` mit den braunen IDs (4 Reihen). Test: Raster gleicht den map0-Mustern; 2×200 Inseln stabil, Prüfen ohne Befund.
73. **WorldForge 83** Küsten-Stile mischen (`CoastRegionSet` / `CoastRegion` in `Core/CoastRegions.cs`) und Vorschau je Stil (`CoastPreview`, `WfCoastStyleInfo`, `WfCoastRegionsForm`, `WfQuickBar.Coast.cs`):
    * Jede Kachel gehört dem letzten Bereich, der sie enthält, sonst dem Standard. `Build`: Wasser-Maske für die Ringe mit allen Stilen → Land-Ringe aller Stile (nur eigene Kacheln) → `CoastBuilder.WaterMask` mit allen Stilen → `Plan` je Stil über sein Rechteck mit `landHeight` (Landhöhe + Ring-Wert des Stils der Kachel), nur eigene Kacheln. Schnellleiste: alles in einem `BeginLand`/`EndLand` = ein Undo-Schritt, danach `IsoMapView.MapChangedOutside`.
    * `CoastBuilder.Plan(…, landHeight)`, `Verify(…, waterCells, landHeight)` (Verify nimmt jetzt auch die Maske für seine eigene Wassererkennung), `CoastBuilder.WaterMask(map, area, styles)`.
    * `RingProfile.Plan(…, waterCells)`: vorher zählte `IsWaterCell` die gebauten Uferkacheln (Randstück über dem Boden) als Wasser → der Keil wanderte bei jedem Bau eine Reihe landeinwärts (OSI-Map0 über die Schnellleiste). `CoastBuilder.Build` und `WfQuickBar.OsiCoast` geben jetzt die Küsten-Maske mit.
    * Anzeige: `IsoMapView.RegionOverlay` (farbige Rahmen + Name, Farbe `CoastRegionSet.ColorOf`), Knopf `coastregions` (Designer + `WfQuickIcons`), `Placement.ShowCoastRegions`.
    * Datei `map<N>.kuesten-bereiche.txt` neben den MULs, sonst `WorldForge\kuesten-bereiche-<B>x<H>.txt`. Bringt die Datei Bereiche mit, wird ihr Standard der Stil der Schnellleiste.
    * Test: 12 Stil-Paare × 40 Inseln (linke / rechte Hälfte): zweiter Bau ohne Änderung, Prüfen ohne Befund; Einzelstil über `Build` = `ApplyAll`; Küsten-, Low- und Ring-Tests wie vorher. Wechsel auf vorgebauter Küste: Prüfen sauber, außer nach Caeri-Low → anderer Stil (einzelne alte Low-Stücke, ~2 je Insel an der Grenze).
    * Offen: Dragon-Compiler / WorldForge-Bau kennen die Bereiche nicht (bauen mit einem Stil); Vorschau zeigt bei Caeri-Low auf Sand den bekannten Sand-auf-Sand-Fall.
74. **WorldForge 84** Küsten-Bereiche überall (Kontextmenü) und Test-Insel-Knopf:
    * `WfCoastMenu.Build` – ein Menü „Küste (Küsten-Stil)“ für WorldForge (`WorldForgeForm.ShowMapMenu`), Karten-Editor (`EditorTools`, `DragonMapStudioForm.CoastRegions.cs`) und CGI-Ansicht (`Workspace` → `WfQuickBar.CoastMenu`). `WfCoastStyleViewer` = Stile + Knopf „Test-Insel … zeichnen“.
    * Compiler: `BuildOptions.CoastRegions` / `CoastRegionOrigin` (JsonIgnore); Ausschnitte verschieben mit `CoastRegionSet.Shifted`. Mit Bereichen `regions.Build`, sonst `CoastBuilder.ApplyAll`.
    * Karten-Editor: `<karte>.kuesten-bereiche.txt`, `ApplyEditorCoastRegions` in `CurrentBuildOptions`, Ursprung bei Ausschnitten (CgiToColor, EditorTools, Pattern); `StartBuild` lädt die Datei der Quellkarte. Test-Insel über `MapCanvas.WriteBlock` (ein Undo-Schritt), Farben über `rules.NearestIndex` (Wasser-Gruppe der Einstellungen, Gras 00, Sand 05).
    * WorldForge: `WfProject.CoastRegions` (`WfCoastRegion`), `WfPreviewControl.RegionOverlay`, nur bei `WfCoastMode.Osi`; Übernahme schreibt die Datei neben die Karte. Test-Insel = Element Insel (Radius 18/15, ohne Berge/Flüsse/Städte).
    * CGI: `WfQuickBar.PlaceTestIsland` schreibt die rohe Insel, entfernt Statics im Block, baut die Küste – ein Undo-Schritt.
    * Test: Compiler gemischt (OSI-Kacheln nur in der rechten Insel), Ausschnitt mit Ursprung, Prüfen ok; Einzelstil / kb / rg / mix unverändert. UI unter Linux nicht durchgeklickt.
75. **WorldForge 85** Sammelkasten (`WorldForge/WfLibrary.cs`, `WfLibraryForm.cs`, `Controls/IsoMapView.Library.cs`, `DragonMapStudioForm.Library.cs`):
    * Bauteile = Dateien in `DragonData\Sammelkasten\<Kategorie>` (mitgeliefert) und `WorldForge\Sammelkasten\<Kategorie>` (eigene, gewinnen bei gleichem Namen). Laden über `WfMultis.Load`, zentriert (Klick = Mitte).
    * `WfMultis.FromText`: alle Flags 0 → alle Teile (Multi-Exporte neuer Formate); `FromXml` für Static-Export (`ItemID`/`Id`/`Graphic`, X, Y, Z, Hue). `MultiPart.Hue` neu, `PlaceMulti` setzt den Farbton.
    * `IsoMapView.SetPiece(parts, name)` legt das Bauteil auf das Werkzeug Multi (`_multiId = -2`); `PieceLevelGround`: Felder mit Teil Dz ≤ 2 auf die Klickhöhe, ein Undo-Schritt mit den Statics.
    * Speichern: Auswahl oder Statics im Bereich, Boden = `Workshop.GroundLevel`, XML mit Hinweis-Kommentar.
    * Mitgeliefert: Holzbrücke 0x51, Zelt 0x70, Brunnen 0xB4 (Dateien des Besitzers). Der runde Dschungelturm (0x253F–0x254D) war falsch und ist wieder entfernt (WorldForge 87).
    * Test: alle vier Bauteile lesbar (174 / 75 / 24 / 16 Teile), Speichern + Lesen mit Hue. UI unter Linux nicht durchgeklickt.
    * Fahrplan (vorgeschlagen): Burg-Generator in der CGI-Ansicht (Mauerstärke, Länge, Ecktürme aus Sammelkasten-Bauteilen), Andockpunkte an Bauteilen (Brücke an Fluss, Tor an Weg), Wegenetz zwischen Städten mit Weg-Stil und Bearbeiten per Klick, Bergpfad mit Serpentinen / Hängebrücke über Schlucht, Wasserfall an Fluss-Stufen, Zeltlager-Generator.
76. **WorldForge 86** Bauteil-Editor, Burg / Haus, Wegenetz, Gelände-Bauten:
    * `WfLibrary`: `WfAnchor` (Kind Ufer/Tor/Weg/Mauer, X, Y, Z, Dir) als `<Anchor …/>` im XML; `SaveParts` (min X/Y → 0), `LoadFull` (zentriert, Anker mitverschoben), `Protocol` (Legende, Plan je Z, Teile, Anker).
    * `WfPieceEditorForm`: Iso-Bild mit Gitter, Auswahl, Tasten, Tabelle, Anker-Reiter, Speichern, Protokoll.
    * `WfBuildingForm`: MultiEditor-Quellen verlinkt (`DragonMapStudio\Linked\…`: CastleBuilder, HouseGenerator, MultiFormats, HouseTemplate, EditorSettings, StructureBuilder; `MultiTileStub.cs`); Alias `ME` wegen `L.T`. Eckturm aus dem Sammelkasten: CornerTowers aus, Bauteil an die 4 Ecken, Mauer dort entfernt.
    * `IsoMapView`: `IIsoEditLayer` (`EditLayer`, Maus + Paint), `CellPoly`, `CellMiddle`, `PlacePieceAt`.
    * `WfRoadNet` / `WfRoadNetForm`: Netz als JSON, A*-Pfad (`FindPath`), Land über `CgiBrushes.Road` (Wasser geschützt), Wasser = Brücke (Bauteil mit 2 „Ufer“-Ankern oder `BridgeKit`), `BuiltAtUndo` für „Alles neu bauen“.
    * `WfLandmarks` / `WfLandmarkForm`: `MountainPath` (Serpentinen über `Switchbacks`), `RailsInArea`, `RopeBridge` (negativer Bogen = Durchhang), `Waterfalls` (Fluss-Stufen, IDs per tiledata-Name), `Camp` (Teile + Anker). Bau über `ChangeCgiMap` = ein Undo-Schritt.
    * WorldForge-Kontextmenü „Sammelkasten-Bauteil hier“ → `WfFeature` Multi mit `MultiSource` = Bauteil-Datei.
    * Tests (Prüfprogramm): Bauteile 174/75/24/16 Teile, Anker hin und zurück; Burg 2568 / 2715 Teile; Wegenetz 2 Wege + 1 Brücke, Fluss bleibt; Bergpfad 3 Kehren (60 Z auf 32 Tiles), Wasserfall 4 Spalten, Hängebrücke Durchhang 4, Zeltlager 501 Teile; Undo nimmt alles zurück. UI unter Linux nicht durchgeklickt.
77. **WorldForge 87** Sammelkasten verwalten:
    * `WfLibrary`: `Pieces(withHidden)`, `Hidden()` / `ausgeblendet.txt` (mitgelieferte nur ausblenden, Datei wird beim Einlesen übersprungen), `Remove` (eigene löschen, leeren Ordner weg; gleichnamiges mitgeliefertes wird mit ausgeblendet), `UnhideAll`, `ExportPiece` (.xml / .txt / .csv), `ExportZip`, `ImportZip` (Ordner = Kategorie, Pfade gegen `..` geprüft), `WriteXml` aus `SaveParts` herausgezogen.
    * `WfLibraryForm`: Import (Dateien + ZIP), Export, Einfärben (HuePickerForm, als eigenes Bauteil), Löschen / Ausblenden auch für ganze Kategorien, Entf.
    * `WfPieceEditorForm`: „🎨 Einfärben“ (Auswahl), „Stockwerk +“ (Höhe und Anzahl, Z-Grenzen geprüft).
    * Test: Export txt/csv/zip, Löschen, Import + zweiter Import (übersprungen), Ausblenden 5 → 4 → 5.

## Offen / als Nächstes

* WorldForge 69: Besitzer baut eine Insel von Hand und schickt Beispiele (Ordner Beispiele/…) → Höhenprofile / Besetzungen daraus prüfen, Automatik verfeinern (Texturen je Reihe, Flachwasser-Reihen).
* WorldForge 67 testen lassen: Symbole und Tooltips gut lesbar? Durchsichtig im Client (art + tiledata gespeichert, freier Platz richtig)? Besetzung an echtem Wald, „Bei WorldForge“ nach dem Bau.
* WorldForge 66 testen lassen: Schnellleiste verschieben und neu starten (Lage gemerkt?), Korrektur-Muster an einer echten Küste lernen und um eine Insel anwenden. Werden zu viele oder zu wenige Kacheln angepasst?

* WorldForge 63: Besitzer soll 'Selbsttest' drücken und das ZIP schicken (Bilder der CGI-Ansicht mit seinen Grafiken + bericht.txt + stellen_raster.txt + Galerie-Bilder).
* WorldForge 62 testen lassen: Welt neu übernehmen, CGI bauen, Küste ohne Braun / Zacken? Fehler per Rechtsklick markieren und die Datei <karte>.worldforge-fehler.txt schicken lassen.
* WorldForge 61 testen lassen: Karte NEU aus WorldForge übernehmen (sonst fehlen die Dateien .worldforge.txt / -kueste.txt), CGI bauen, Bericht <karte>.worldforge-pruefung.txt schicken lassen.
* WorldForge 60 testen lassen: keine Wasser-Flecken am Strand, Schnee-Inseln ohne Gras-Ring, Berge ohne schwarze Streifen, Küsten-Art 'Galerie', kein UNUSED (Platzhalter-Erkennung).
* WorldForge 59 testen lassen: CentrED-Küste im Client (Kanten passend, Sand scheint durch, nichts unter dem Land), Korrektur-Lauf (Berge, Übergänge), 'Korrekturen zeigen'.
* WorldForge 58 testen lassen: Küsten im Client (Ufer-Kanten 17xx richtig gedreht? keine 'UNUSED' mehr?), Strand-/Seetang-Deko (Namen-Suche in der echten TileData), Felucca laden + Stil lernen (Laufzeit, Muster sinnvoll?), Vorlage aus Felucca in einen Archipel setzen, Bereiche (Strg + Ziehen).
* WorldForge 56 testen lassen: Fenster, Ziehen der Elemente, Auto-Vorschau, Bauen (F6), Übernehmen + MUL bauen; Häuser aus der echten multi.mul (passen die Größen?), Planken / Laternen aus der TileData, Wasser-Statics des Schelfs im Client; Dichte des Bewuchses nachstellen.

* Werkstatt 42 testen lassen: Höhle mit Mausrad beim Malen, Eingang per Klick (Standard + gespeichert, Vorschau, Höhe), Anker gespeicherter Eingänge passt?

* Werkstatt 41 testen lassen: Keller-Ebene – trifft die Maus genau die Ebene (auch beim Zoomen)? Wand / Treppe / Multi auf der Ebene; Objekt-Liste: Ladezeit aller Items, Filter Höhle / NoDraw mit dem Client des Besitzers.

* Werkstatt 40 testen lassen: Abgleich beim Tab-Wechsel mit echter Karte (Dauer, Farben beim CGI → Farbkarte), Oberfläche aus + Höhen-Skala beim Keller, gemerkte Fensterlage nach Neustart.

* Werkstatt 39 testen lassen: Bereichs-Fenster mit einer echten Stadt (Arbeitsfläche zieht korrekt um? Palette / Seitenleiste abdocken im Fenster, Fertig / Abbrechen, Strg+Z danach), Gebäude-Erkennung mit echten Häusern (Wände / Dächer aus der TileData), Keller unter einem Haus mit der Ebenen-Ansicht.

* Werkstatt 38 testen lassen: eine Stadt aus einer alten map#.mul als Vorlage und als Farb-Stempel übernehmen und in eine neue Karte setzen (Höhen, Statics, Übergänge am Rand).

* Werkstatt 37 testen lassen: Burgmauer mit Türmen / Ecken im Client, Bäume im Radius, Boden begradigen unter einem echten Haus, Richtungs-Tabelle für die Treppen des Besitzers (03ef–03f2) anlegen und ins Projekt (DragonData\Richtungen) übernehmen.

* Werkstatt 35 testen lassen: Muster-Baukasten mit echten Zinnen / Fenster-Mauern – dreht „automatisch“ die Teile richtig? Wiederholt das Ziehen lückenlos? Karten-Editor → Statics-Ebene → CGI-Vorschau.

* Werkstatt 26 testen lassen: Findet die TileData-Suche die richtigen Brücken-Teile? Stimmt die Richtungserkennung (W-O / N-S) der Geländer? Treppen-Gruppe von `BridgeKit.AutoStairs` (Reihenfolge geraten) prüfen.
* Werkstatt 25/26 in der Oberfläche testen lassen (fremde Karte laden – ganze Karte im Speicher, Vorlagen, Katalog).
* Dungeon 24: Ebenen z 0 / 22 mit Treppen (07a3–07a7) und Einrichtung je Raum lernen.
* Dungeon 23: Besitzer soll Deceit / Doom o. ä. lernen und den Log schicken → Regeln verfeinern (z. B. Stockwerke, Türen, Treppen zwischen Ebenen, Raumformen aus dem Original).
* Bauen 22 testen: Keller im Client begehbar? Treppen-Richtung passend? NoDraw-Verhalten auf dem Shard prüfen.
* Pinsel 21 in der Oberfläche testen lassen, vor allem Weg (Doppelklick), Lasso-Maske, Statics ziehen, Rahmen-Auswahl und Streu-Sets.
* Ausbau-Ideen: Wand-Sets mit Vorlagen ausliefern, Ecken automatisch (L-Formen), Streu-Pinsel mit mehreren Sets und Rand-Ausdünnung, Drehen mit Austausch der gerichteten IDs, Lesezeichen in der Kartenübersicht anzeigen.
* Werkzeuge 20 in der Oberfläche testen lassen: Palette, Abdocken, Optionsleiste, Kontextmenü, F1, Höhe behalten, Küste glätten (sieht die Küste wirklich ohne Zacken aus?).
* Danach evtl. `CoastSoft` ab Werk einschalten.
