# Änderungen

[English below](#changes-english)

## 0.2.3 – 6. Dezember 2026

### Behoben

- **Media-Player-Lautstärke**: Der Regler fehlte bei Spotify und anderen Chromium-Programmen, weil sie sich mit einer Hash-ID statt ihrem Namen melden. Sie werden jetzt erkannt.

## 0.2.2 – 6. Dezember 2026

### Neu

- **Media-Player mit Lautstärke**: ein kleiner Regler unter den Tasten ändert die Lautstärke genau des Programms, das gerade spielt (Spotify, Browser, VLC …). Klick auf das Lautsprechersymbol schaltet es stumm. Abschaltbar unter „Haven einrichten…“.

## 0.2.1 – 4. Dezember 2026

### Behoben

- **Haven einrichten**: Das Fenster konnte unten über den Bildschirm hinausragen und ließ sich dann nicht scrollen.
- **Kombi-Haven**: Ein neuer Bereich wurde hineingequetscht oder war nicht zu sehen. Jetzt wächst das Haven mit.

## 0.2.0 – 4. Dezember 2026

### Neu

- **Bildschirmhelligkeit**: eigenes Widget mit einem Regler pro Monitor und einem für alle, auf Wunsch auch im Lautstärkemixer und als Bereich im Kombi-Haven. Externe Monitore über DDC/CI, Laptop-Displays über Windows.
- **Haven einrichten**: ein Fenster im Studio-Look mit den Seiten Aussehen, Inhalt und Widget für alles, was man einmal einstellt.

### Geändert

- **Rechtsklick-Menü aufgeräumt**: Es enthält nur noch das Häufige. Design, Farbe, Sortieren, Uhr-, System- und Player-Optionen liegen jetzt unter „Haven einrichten…“. Neue Havens und Widgets stehen unter „Neu hinzufügen“.

## 0.1.9 – 4. Dezember 2026

### Neu

- **Anordnen mit Raster**: ein Bearbeitungsmodus, der den Desktop leicht abdunkelt und ein Raster zeigt. Havens und Widgets springen beim Verschieben von Zelle zu Zelle und wachsen oder schrumpfen am Rand um ganze Zellen. Zellengröße und Abstand sind einstellbar, „Alle ans Raster ausrichten“ ordnet alles auf einmal (mit Rückgängig). Auf Wunsch rastet alles auch danach weiter ein.
- **System-Widget anordnen**: Rechtsklick → „Werte anordnen…“, dann die Werte an die gewünschte Stelle ziehen. Geht in allen Designs und Balken-Designs.
- **Kombi-Haven am Raster**: Trennlinien springen im Raster von Zelle zu Zelle und werden beim Ausrichten mit ausgerichtet.
- **Kette am Rand**: Bei Havens und Widgets ohne sichtbaren Titel erscheint das Kettensymbol beim Darüberfahren am Rand, an dem der Nachbar hängt.
- **Schieberegler im Studio-Look**: in den Fenstern Einstellungen, Aussehen anpassen, Willkommen und Anordnen mit Raster.

### Behoben

- Havens rasten am äußeren Bildschirmrand ein und lassen sich nicht mehr hinausschieben oder hinausziehen, auch wenn das Einklappen am Rand aus ist.
- **Kombi-Haven**: Ziehen an der Außenkante verschob alle Trennlinien. Jetzt ändert sich nur der Bereich an dieser Kante.
- **Uhr mit Sekunden**: Sie wurde jede Sekunde ein wenig größer oder kleiner. Ziffern haben jetzt eine feste Breite, auch im Countdown.
- **Verbindung lösen**: Widgets ohne sichtbaren Titel ließen sich nicht von ihren Nachbarn lösen; jetzt geht das auch per Rechtsklick. Ein gelöstes Haven verband sich nach dem kleinsten Verschieben wieder.

## 0.1.8 – 4. Dezember 2026

Version 0.1.7 wurde nicht veröffentlicht; alles daraus steckt in 0.1.8.

### Neu

- **Design „Studio“**: dunkles Panel mit schwebendem Titel. Mixer-Regler und Systemwerte bekommen je eine eigene Farbe, ein Programm behält seine Farbe.
- **Eigene Farben**: Rechtsklick auf einen Mixer-Regler oder Systemwert → „Farbe“. Gilt in allen Designs.
- **Lautstärkemixer**: ein Regler pro Programm und einer für alles, liegend oder hochkant. Klick auf den Namen schaltet stumm. Programme auf anderen Ausgabegeräten erscheinen auch.
- **Audioausgabe**: Klick wechselt das Standard-Wiedergabegerät.
- **Uhr**: Zeitzonen (UTC, CET, UK, ET, PT, JST …), Zeit umrechnen, Ziffernblatt Klassisch, Gestapelt oder Analog, Schriftstärke, Schriftart, Akzentfarbe, Datum ein/aus, 12-Stunden-Anzeige mit AM/PM.
- **Countdown**: zählt zu einem Release herunter, mit Datum, Uhrzeit und Zeitzone der Ankündigung.
- **System-Widget als Baukasten**: Prozessor, Arbeitsspeicher, Grafikkarte, GPU- und CPU-Temperatur, FPS, Netzwerk, Laufzeit und jedes Laufwerk einzeln wählbar. Balken breit, als Segmente, als feine Linie oder als Ringe.
- **FPS** über PresentMon von Intel, nach einmaliger Einrichtung mit deiner Zustimmung. Nichts wird in Spiele eingeschleust.
- **Kombi-Haven**: mehrere Widgets und Ordner in einem Fenster, nebeneinander oder untereinander, mit verschiebbaren Trennlinien. Jeder Bereich hat eigene Einstellungen.
- **Unter-Havens**: Ordner öffnen sich im Haven selbst und werden als Kachel mit Vorschau gezeigt. DeskHaven merkt sich auch nach einem Neustart, welcher Ordner offen war.
- **Player-Baukasten**: Cover-Form, Anordnung, Textausrichtung, Tasten, Fortschrittsbalken, Interpret und Quelle einzeln wählbar. Die Vorlagen Klassisch, Schlank, Poster, Schallplatte und Segmente setzen alles auf einmal.
- **Titel und Ausrichtung**: Titel immer, nur beim Drüberfahren oder gar nicht. Inhalt links, zentriert oder rechts. Tabs lassen sich direkt anlegen und entfernen.
- **Scrollleisten**: fein, breit, eckig, rund oder unsichtbar, mit eigener Farbe.
- **Cover ohne Steam**: das Bild aus dem Epic Games Launcher, sonst ein aus dem Programmsymbol gemaltes Cover. Auf Wunsch sucht DeskHaven fehlende Cover bei Steam; dabei geht nur der Spielname an Steam.

### Verbessert

- **Anordnung bleibt erhalten**:
  - Ist ein Bildschirm aus oder noch nicht wach, wird ein Haven nur vorübergehend woanders gezeigt und kehrt danach an seinen Platz zurück.
  - Ist die Layout-Datei beschädigt, lädt DeskHaven die Sicherung vom Speichern davor.
- **Saubere Symbole**: Symbole und Play-Taste sind exakt mittig. Kleine Programmsymbole erscheinen nicht mehr mit Rahmen.
- **Eingabefelder**: Uhr und Countdown zeigen Eingabefelder und Auswahllisten im Look des Havens statt weißer Windows-Kästen.
- **Kombi-Haven**: Eine Einstellung baut nur noch den betroffenen Bereich neu auf. Der Player bleibt verbunden, die Notiz behält den Cursor.
- **Schwebender Titel**: Er nutzt den Hintergrund des jeweiligen Designs.
- **Sensoren**:
  - Die GPU-Last zeigt beim Start kurz „–“ statt falscher 0 %.
  - Ohne NVIDIA erklärt ein Hinweis, wie die GPU-Temperatur über HWiNFO kommt.
  - Ist HWiNFO auf Fahrenheit gestellt, rechnet DeskHaven die Werte um.
- **Epic-Cover**: Der Katalog wird nur noch gelesen, wenn er sich geändert hat. Fehlerhafte Downloads werden nicht als Cover gespeichert.

### Behoben

- Ein Ordner aus dem DeskHaven-Ordner, der in einem Kombi-Haven steckt, bekam zusätzlich ein eigenes Haven und konnte beim Entfernen weggeräumt werden.
- „Ordner ändern“ in einem geöffneten Unter-Haven blieb im alten Ordner hängen.
- **FPS**:
  - Die Windows-Messsitzung lief nach dem Beenden weiter.
  - Die Einrichtung meldete „Fertig“, auch wenn Windows die Freigabe verweigert hatte.
  - Ohne Freigabe wurde PresentMon alle 30 Sekunden vergeblich gestartet.
- **Mixer**: Ein neues Programm konnte den Namen eines beendeten Programms tragen.
- **Unsichtbare Scrollleiste**: Sie fing trotzdem Klicks ab.
- **Laufwerke ohne Größe** (leerer Kartenleser) schrieben ständig Fehler ins Protokoll.
- **Audioausgabe**: Ein abgelehnter Gerätewechsel blieb ohne Meldung.

## 0.1.6 – 4. Dezember 2026

- Willkommensfenster mit Live-Vorschau beim ersten Start und über das Menü neben der Uhr.

## 0.1.5 – 4. Dezember 2026

- Eigene Cover für Spiele, Weltuhr, Fenster „Aussehen anpassen“ mit Live-Vorschau.
- Behoben: Ziehen erzeugte versehentlich Havens, hängende Auswahl, gezackte Symbole, Play-Taste.

## 0.1.4 – 3. Dezember 2026

- Schnellsuche, Eingang für neue Downloads, Widgets Uhr, Notiz und System.
- Spiele-Cover und Sortierung „Zuletzt gespielt“, Farbe passend zum Hintergrundbild.

## 0.1.3 – 3. Dezember 2026

- DeskHaven aktualisiert sich selbst. Neue Havens stapeln sich nicht mehr übereinander.

## 0.1.2 – 2. Dezember 2026

- Kurzanleitung auf Deutsch und Englisch mit Screenshots.

## 0.1.1 – 2. Dezember 2026

- App-Logo, Knopf zum Trennen verbundener Havens, Einrasten der Größe, getöntes Design Kristall.

## 0.1.0 – 2. Dezember 2026

- Erste Version.

---

# Changes (English)

## 0.2.3 – 6 December 2026

### Fixed

- **Media player volume**: the slider was missing for Spotify and other Chromium programs, because they report a hashed id instead of their name. They are now recognised.

## 0.2.2 – 6 December 2026

### New

- **Media player with volume**: a small slider below the buttons changes the volume of exactly the program that is playing (Spotify, browser, VLC …). A click on the speaker icon mutes it. Can be turned off under "Set up haven…".

## 0.2.1 – December 4, 2026

### Fixed

- **Set up haven**: the window could reach below the screen and then could not be scrolled.
- **Combo haven**: a new section was squeezed in or not visible. The haven now grows with it.

## 0.2.0 – December 4, 2026

### New

- **Screen brightness**: a widget of its own with one fader per monitor and one for all, optionally also inside the volume mixer and as a combo haven section. External monitors over DDC/CI, laptop displays through Windows.
- **Set up haven**: a window in the Studio look with the pages Appearance, Content and Widget for everything you set once.

### Changed

- **Tidier right-click menu**: it only holds what you need often. Style, color, sorting, clock, system and player options now live under "Set up haven…". New havens and widgets are under "Add new".

## 0.1.9 – December 4, 2026

### New

- **Arrange on grid**: an edit mode that dims the desktop a little and shows a grid. Havens and widgets hop from cell to cell when moved and grow or shrink by whole cells at their edges. Cell size and gap can be set, "Align everything to the grid" arranges it all at once (with undo). Optionally, everything keeps snapping afterwards.
- **Arrange the system widget**: right-click → "Arrange values…", then drag the values to where you want them. Works in every style and bar style.
- **Combo haven on the grid**: dividers hop from cell to cell on the grid and are aligned along with everything else.
- **Chain on the edge**: on havens and widgets without a visible title, the chain icon shows on hover at the edge where the neighbour is attached.
- **Studio-style sliders**: in the Settings, Adjust look, Welcome and Arrange on grid windows.

### Fixed

- Havens snap to the outer screen edges and can no longer be pushed or resized past them, also with folding at the edge turned off.
- **Combo haven**: pulling an outer edge moved every divider. Now only the section at that edge changes.
- **Clock with seconds**: it grew and shrank a little every second. Digits now keep a fixed width, in the countdown too.
- **Detaching**: widgets without a visible title could not be detached from their neighbours; this now also works by right-click. A detached haven connected again after the smallest move.

## 0.1.8 – December 4, 2026

Version 0.1.7 was never published; everything from it is part of 0.1.8.

### New

- **"Studio" style**: dark panel with a floating title. Each mixer fader and system value gets its own color, and a program keeps its color.
- **Own colors**: right-click a mixer fader or system value → "Color". Works in every style.
- **Volume mixer**: one fader per program plus one for everything, lying or upright. Click a name to mute. Programs playing on other output devices show up too.
- **Audio output**: a click switches the default playback device.
- **Clock**: time zones (UTC, CET, UK, ET, PT, JST …), time converter, classic, stacked or analog face, font weight, font, accent color, date on/off, 12-hour display with AM/PM.
- **Countdown**: counts down to a release, with the date, time and time zone of the announcement.
- **System widget as a building kit**: processor, memory, graphics card, GPU and CPU temperature, FPS, network, uptime and every drive can be picked one by one. Bars can be wide, segmented, a fine line or rings.
- **FPS** through Intel's PresentMon, after a one-time setup that you agree to. Nothing is injected into games.
- **Combo haven**: several widgets and folders in one window, side by side or stacked, with dividers you can drag. Each section has its own settings.
- **Sub-havens**: folders open inside the haven and show as a tile with a preview. DeskHaven remembers the open folder across restarts.
- **Player building kit**: cover shape, arrangement, text alignment, buttons, progress bar, artist and source can each be chosen. The presets Classic, Slim, Poster, Record and Segments set everything at once.
- **Title and alignment**: title always, only on hover, or never. Content left, centered or right. Tabs can be added and removed directly.
- **Scroll bars**: fine, wide, square, round or invisible, in a color of your choice.
- **Covers without Steam**: the Epic Games Launcher's own picture, otherwise a cover painted from the program icon. Optionally, DeskHaven looks up missing covers on Steam; only the game name is sent.

### Improved

- **Your arrangement stays**:
  - If a screen is off or not awake yet, a haven is shown elsewhere only for the moment and returns to its place afterwards.
  - If the layout file is damaged, DeskHaven loads the backup from the save before.
- **Clean icons**: icons and the play button are exactly centered. Small program icons no longer appear framed.
- **Input fields**: clock and countdown show their fields and drop-down lists in the haven's look instead of white Windows boxes.
- **Combo haven**: a setting rebuilds only the section it belongs to. The player stays connected, the note keeps its cursor.
- **Floating title**: it uses the background of each style.
- **Sensors**:
  - GPU load shows "–" for a moment at start instead of a wrong 0 %.
  - Without NVIDIA, a hint explains how to get the GPU temperature through HWiNFO.
  - If HWiNFO is set to Fahrenheit, DeskHaven converts the values.
- **Epic covers**: the catalog is read only when it has changed. Broken downloads are not stored as covers.

### Fixed

- A folder from the DeskHaven folder used in a combo haven also got a haven of its own, and removing that one could move the folder away.
- "Change folder" inside an open sub-haven stayed in the old folder.
- **FPS**:
  - The Windows trace session kept running after stopping.
  - The setup said "Done" even when Windows refused the permission.
  - Without the permission, PresentMon was started in vain every 30 seconds.
- **Mixer**: a new program could carry the name of one that had ended.
- **Invisible scroll bar**: it still caught clicks.
- **Drives without a size** (empty card reader) kept writing errors to the log.
- **Audio output**: a refused device switch gave no message.

## 0.1.6 – December 4, 2026

- Welcome window with live preview on first start and from the tray menu.

## 0.1.5 – December 4, 2026

- Own game covers, world clock, "Adjust look" window with live preview.
- Fixed: dragging created havens by accident, stuck selection, jagged icons, play button.

## 0.1.4 – December 3, 2026

- Quick search, inbox for new downloads, clock, note and system widgets.
- Game covers and "Last played" sorting, color matching the wallpaper.

## 0.1.3 – December 3, 2026

- DeskHaven updates itself. New havens no longer pile up on top of each other.

## 0.1.2 – December 2, 2026

- Quick guide in German and English with screenshots.

## 0.1.1 – December 2, 2026

- App logo, button to disconnect linked havens, size snapping, tinted Crystal style.

## 0.1.0 – December 2, 2026

- First version.
