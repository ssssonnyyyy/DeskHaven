# DeskHaven – Kurzanleitung

[English](GUIDE.en.md)

![Übersicht: Havens, Media-Player und Kalender](bilder/uebersicht.png)

*Alle Bilder zeigen erfundene Beispieldaten.*

## Installieren

1. `DeskHaven-Setup-<Version>.exe` aus den [Releases](https://github.com/ssssonnyyyy/DeskHaven/releases) laden und starten. Administratorrechte sind nicht nötig.
2. Im Installer wählen, ob DeskHaven mit Windows starten soll.
3. Der Installer ist nicht signiert. Zeigt Windows SmartScreen eine Warnung, geht es über „Weitere Informationen“ → „Trotzdem ausführen“ weiter. Nur bei einer Datei aus diesem Repository tun.

DeskHaven sitzt danach mit einem Symbol neben der Uhr. Rechtsklick darauf öffnet das Menü, Doppelklick die Einstellungen.

## Einrichtung beim ersten Start

Beim ersten Start wählst du Design, Farbe, Deckkraft und Symbolgröße mit Vorschau und schaltest die wichtigsten Funktionen an oder aus. Später erreichbar über das Menü neben der Uhr → „Willkommen / Einrichtung…“.

## Updates

DeskHaven prüft einmal kurz nach dem Start, ob es eine neue Version gibt, lädt sie von [DeskHaven-Releases](https://github.com/ssssonnyyyy/DeskHaven-Releases/releases), installiert sie im Hintergrund und startet neu. Deine Anordnung, Einstellungen und Dateien bleiben dabei erhalten. Ist ein Bildschirm beim Start noch aus, kehren seine Havens an ihren Platz zurück, sobald er da ist.

Was sich in jeder Version geändert hat, steht im [Changelog](../CHANGELOG.md).

## Havens

Ein Haven ist ein Fenster auf dem Desktop, das einen Ordner unter `DeskHaven` in deinem Benutzerordner zeigt.

| Aktion | So geht's |
|---|---|
| Neues Haven | Menü neben der Uhr → „Neues DeskHaven“ |
| Dateien hinzufügen | Auf das Haven ziehen |
| Verschieben | Am Titel ziehen |
| Einklappen | Doppelklick auf den Titel |
| Tabs bilden | Titel auf den Titel eines anderen Havens ziehen |
| Aussehen, Sortierung, Widget-Optionen | Rechtsklick auf das Haven → „Haven einrichten…“ |
| Sperren, Einklappen, Umbenennen, Neues hinzufügen | Rechtsklick auf das Haven |
| Entferntes Haven zurückholen | Menü neben der Uhr → „Entfernte DeskHavens wiederherstellen“ |

**Verbinden:** Havens rasten aneinander ein, übernehmen dabei eine ähnliche Höhe oder Breite und bewegen sich dann gemeinsam. Zum Trennen auf das Kettensymbol in der Titelleiste klicken (erscheint beim Darüberfahren), Rechtsklick → „Von Nachbarn lösen“ wählen; bei Widgets ohne Titel erscheint die Kette beim Darüberfahren am verbundenen Rand oder ein Haven mit gedrückter Alt-Taste herausziehen. Ein gelöstes Haven bleibt gelöst, solange es andere berührt.

**Raster:** Menü neben der Uhr oder Rechtsklick auf ein Haven → „Anordnen mit Raster…“ startet den Bearbeitungsmodus. Der Desktop wird ganz leicht abgedunkelt und zeigt die Rasterzellen. Beim Verschieben springt ein Haven von Zelle zu Zelle; ziehst du am Rand, wächst oder schrumpft es um ganze Zellen, je nachdem, wie weit du ziehst.

- **Zellengröße** und **Abstand zwischen Havens** stellst du im kleinen Fenster ein; das Raster ändert sich sofort mit.
- **Alle ans Raster ausrichten** setzt jedes Haven und Widget auf die nächsten Zellen. Danach folgen alle live, wenn du die Zellengröße änderst. **Anordnung von vorher wiederherstellen** macht das rückgängig.
- Gesperrte Havens und am Bildschirmrand eingeklappte Havens bleiben, wo sie sind.
- **Auch nach dem Bearbeiten am Raster einrasten** (oder in den Einstellungen „Immer am Raster einrasten“) lässt das Raster unsichtbar weiterwirken.
- „Fertig“ oder Esc beendet den Bearbeitungsmodus.

![Bearbeitungsmodus: Havens und Widgets in verschiedenen Designs sitzen genau auf den Rasterzellen](bilder/raster.png)

**Am Bildschirmrand:** Ein an den Rand geschobenes Haven klappt auf Wunsch ein. Das lässt sich pro Haven unter „Haven einrichten…“ → Inhalt oder für alle in den Einstellungen abschalten.

## Designs

Kantig, Abgerundet, Kristall, Bonbon und Studio, jeweils mit eigener Farbe und Deckkraft. Der Titel kann oben oder unten stehen. **Studio** ist ein dunkles Panel mit schwebendem Titel, in dem jeder Mixer-Regler und jeder Systemwert eine eigene Farbe bekommt (Bild unter [Lautstärkemixer](#lautstärkemixer-und-audioausgabe)).

![Vier der Designs: oben Kantig und Abgerundet, unten Kristall und Bonbon](bilder/designs.png)

**Ausprobieren:** Rechtsklick auf ein Haven → „Haven einrichten…“. Das Fenster hat die Seiten Aussehen, Inhalt und Widget. Jeder Klick auf Design, Farbe oder Deckkraft ist sofort am Haven zu sehen. Mehr Möglichkeiten stehen unter [Aussehen im Detail](#aussehen-im-detail).

## Einstellungen

Hier gilt der Standard für alle Havens. Was du an einem Haven einzeln einstellst, hat Vorrang.

<img src="bilder/einstellungen.png" width="420" alt="Einstellungsfenster">

## Schnellsuche

**Strg + Alt + Leertaste** (oder Menü neben der Uhr → „Schnellsuche“): ein paar Buchstaben tippen, mit den Pfeiltasten wählen, Enter startet. Gesucht wird in allen Havens. In den Einstellungen abschaltbar. Belegt ein anderes Programm die Tastenkombination, geht die Suche nur über das Menü.

## Spiele-Haven

„Haven einrichten…“ → Inhalt:

- **Sortieren nach → Zuletzt gespielt**: zuletzt Gestartetes steht oben. Bei Steam-Verknüpfungen zählt auch, was Steam selbst gespeichert hat.
- **Spiele-Cover anzeigen**: große Cover statt Symbole. Die Bilder kommen
  - bei Steam-Spielen aus dem Zwischenspeicher von Steam auf deinem PC,
  - bei Epic-Spielen aus dem Epic Games Launcher (das Bild wird einmalig von Epic geladen),
  - sonst als Cover, das DeskHaven aus dem Programmsymbol malt.
- **Fehlende Cover online suchen (Steam)**: für Spiele anderer Launcher. Standardmäßig aus; dabei geht nur der Spielname an Steam, und nur ein exakt passender Titel zählt.
- **Eigenes Cover wählen…** (Rechtsklick auf ein Spiel): ein eigenes Bild hat immer Vorrang.

## Farbe passend zum Hintergrundbild

In den Einstellungen anhakbar. Havens ohne eigene Farbe übernehmen dann einen dunklen Ton aus dem Hintergrundbild, bei laufender Wallpaper Engine aus deren Vorschaubild. Ein Wechsel wird innerhalb etwa einer Minute übernommen.

## Desktop automatisch sortieren

Menü neben der Uhr → „Desktop automatisch sortieren…“. Der Assistent schlägt Havens für Spiele, Programme und Dateien vor; du entscheidest bei jedem Schritt. Dateien werden verschoben, nicht gelöscht, und die letzte Sortierung lässt sich rückgängig machen.

Ist die Genre-Erkennung angehakt, werden Spielnamen bzw. Steam-Nummern an Steam und SteamSpy geschickt.

![Startseite des Sortier-Assistenten](bilder/sortieren.png)

## Widgets

![Media-Player in Kristall und Bonbon, Kalender in Kantig und Bonbon](bilder/widgets.png)

### Media-Player

Menü → „Neuer Media-Player“. Zeigt und steuert, was gerade über die Windows-Mediensteuerung läuft, zum Beispiel Spotify, YouTube im Browser oder VLC. Eine Anmeldung ist nicht nötig. Unter den Tasten steht ein kleiner Lautstärkeregler für genau das Programm, das gerade spielt; Klick auf das Lautsprechersymbol schaltet es stumm. Das Aussehen stellst du unter „Haven einrichten…“ aus einzelnen Teilen zusammen oder nimmst eine Vorlage (siehe [Aussehen im Detail](#aussehen-im-detail)).

### Kalender

Menü → „Neuer Kalender“. Zeigt die Termine der nächsten 14 Tage, nur lesend.

Google Kalender verbinden:

1. Auf calendar.google.com → Einstellungen → links den Kalender wählen → „Kalender integrieren“.
2. Die **Privatadresse im iCal-Format** kopieren.
3. Im Widget auf „Kalender einrichten…“ klicken und einfügen (eine Adresse pro Zeile).

> Diese Adresse ist wie ein Passwort: nicht weitergeben und nicht in Screenshots zeigen. DeskHaven speichert sie verschlüsselt nur auf diesem PC.

### Eingang und Notiz

Menü → „Weitere Widgets“.

![Eingang, Uhr, Systemwerte, Notiz und ein Spiele-Haven mit Covern](bilder/neu.png)

- **Eingang**: zeigt, was in den letzten 7 Tagen in Downloads und auf dem Desktop dazugekommen ist, und schlägt ein passendes Haven vor. Verschoben wird nur auf Klick, die letzte Verschiebung lässt sich zurückholen. „✕“ blendet einen Eintrag aus.
- **Notiz**: einfach hineinschreiben, wird gespeichert.

### Uhr und Countdown

![Uhren in vier Designs und zwei Countdowns](bilder/uhr.png)

**Uhr**, unter „Haven einrichten…“ → Widget:

- **Ziffernblatt**: Klassisch, Gestapelt oder Analog. Dazu Schriftstärke, Schriftart, Akzentfarbe, Sekunden, Datum und 12-Stunden-Anzeige mit AM/PM.
- **Zeitzonen**: so, wie Spiele-Ankündigungen sie nennen, etwa UTC, CET, PT, ET oder JST. Sommerzeit rechnet DeskHaven selbst ein.
- **Zeit umrechnen**: Uhrzeit und Zone eintragen, zum Beispiel 14:00 PT, und darunter steht, wann das bei dir ist.

Für mehr Zeilen das Fenster größer ziehen.

**Countdown**: Menü → „Weitere Widgets“ → „Countdown“. Name, Datum, Uhrzeit und die Zeitzone der Ankündigung eintragen, DeskHaven zählt herunter. Ändern per Rechtsklick → „Release ändern…“.

### System

„Haven einrichten…“ → Widget → „Werte anzeigen“: Prozessor, Arbeitsspeicher, Grafikkarte, GPU-Temperatur, CPU-Temperatur, FPS, Netzwerk, Laufzeit und jedes Laufwerk einzeln. „Balken-Design“ wählt breite Balken, Segmente, eine feine Linie oder Ringe.

**Anordnen**: „Haven einrichten…“ → Widget → „Werte anordnen…“. Die Werte bekommen einen Rahmen und lassen sich an die gewünschte Stelle ziehen, in jedem Design und Balken-Design. „Fertig“ beendet das Anordnen.

![Werte anordnen in den Designs Kantig, Abgerundet mit Ringen, Kristall, Bonbon und Studio](bilder/system-anordnen.png)

- **GPU-Temperatur**: kommt bei NVIDIA direkt vom Treiber. Bei anderen Grafikkarten über HWiNFO wie bei der CPU.
- **CPU-Temperatur**: braucht HWiNFO. Dort im Sensorfenster den Wert per Rechtsklick für „Gadget“ freigeben. „Haven einrichten…“ → Widget → „HWiNFO laden (für CPU-Temperatur)…“ öffnet die Download-Seite.
- **FPS**: „Haven einrichten…“ → Widget → „FPS einrichten…“.
  - Nach deiner Zustimmung lädt DeskHaven PresentMon von Intel und trägt dein Konto einmalig mit Adminrechten in die Gruppe „Leistungsprotokollbenutzer“ ein. Danach einmal bei Windows ab- und wieder anmelden.
  - Gezählt werden die Bilder des Programms im Vordergrund. Nichts wird in Spiele eingeschleust.
  - PresentMon läuft nur, solange die FPS zu sehen sind.

### Bildschirmhelligkeit

Menü → „Weitere Widgets“ → „Bildschirmhelligkeit“: ein Regler pro Monitor und bei mehreren einer für alle, liegend oder hochkant („Haven einrichten…“). Im Lautstärkemixer lassen sich die Regler dazuholen: „Haven einrichten…“ → Widget → „Bildschirmhelligkeit mit anzeigen“. Auch als Bereich im Kombi-Haven.

- Externe Monitore werden über DDC/CI gesteuert. Erscheint ein Monitor nicht, DDC/CI in seinem eigenen Menü einschalten. Manche Fernseher, Adapter und Docks leiten es nicht weiter.
- Laptop-Displays steuert DeskHaven über Windows.

![Helligkeitsregler in allen Designs und im Lautstärkemixer](bilder/helligkeit.png)

### Lautstärkemixer und Audioausgabe

![Studio-Design: Mixer liegend und hochkant, Systemwerte, Player, Programme und Audioausgabe](bilder/studio.png)

- **Lautstärkemixer**:
  - Ein Regler für alles und einer pro Programm, das gerade Ton abspielt, auch auf anderen Ausgabegeräten.
  - Klick auf den Namen schaltet stumm. Unter „Haven einrichten…“ liegen die Regler oder stehen hochkant.
- **Audioausgabe**: listet die Wiedergabegeräte. Ein Klick macht eines zum Standard.

**Eigene Farben**: Rechtsklick auf einen Regler oder Systemwert → „Farbe“. Gilt in allen Designs; beim Mixer bleibt die Farbe beim Programm.

## Kombi-Haven

Menü → „Weitere Widgets“ → „Kombi-Haven (mehrere Bereiche)“. Mehrere Widgets und Ordner teilen sich ein Fenster.

![Kombi-Havens nebeneinander und untereinander, darunter Unter-Havens](bilder/kombi.png)

- **„Haven einrichten…“ → Widget → „Bereich hinzufügen“**: Ordner, Player, Uhr, Countdown, System, Mixer, Audioausgabe, Kalender, Notiz oder Eingang.
- **Bereiche anordnen**: nebeneinander oder untereinander. Die Trennlinien lassen sich mit der Maus verschieben. Ziehst du an einer Außenkante, ändert sich nur der Bereich an dieser Kante; die anderen bleiben, wie sie sind. Mit Raster springen die Trennlinien von Zelle zu Zelle und landen auf einer Rasterlinie, „Alle ans Raster ausrichten“ richtet sie mit aus.
- **Rechtsklick in einen Bereich**: → „Haven einrichten…“ zeigt dessen eigene Einstellungen, zum Beispiel die Zeitzonen der Uhr darin oder seine Balken.

## Unter-Havens

„Haven einrichten…“ → Inhalt → „Ordner im Haven öffnen“: Unterordner erscheinen als Kachel mit Vorschau und öffnen sich im Haven selbst. Zurück geht es mit dem Knopf unten links oder der Rücktaste. „Neues Unter-Haven“ legt gleich einen Unterordner an.

## Aussehen im Detail

Unter „Haven einrichten…“ → Aussehen, Tabs per Rechtsklick:

- **Titel**: immer anzeigen, nur beim Drüberfahren oder kein Titel. Ohne Titel verschiebst du das Haven an einer freien Stelle.
- **Ausrichtung**: Inhalt links, zentriert oder rechts.
- **Neuer Tab / Tab entfernen…**: Tabs direkt anlegen und wieder entfernen. Entfernte Tabs lassen sich wie Havens wiederherstellen.

Auf der Seite Aussehen außerdem:

- **Scrollleiste**: fein, breit, eckig, rund oder unsichtbar, mit eigener Farbe.
- **Player**: Cover-Form, Anordnung, Textausrichtung, Tasten, Fortschrittsbalken, Interpret, Quelle und Lautstärkeregler einzeln. Die Vorlagen Klassisch, Schlank, Poster, Schallplatte und Segmente setzen alles auf einmal.
- **Balken-Design**: für Systemwerte und Mixer.

## Deinstallieren

Über die Windows-Einstellungen unter „Apps“. Einstellungen und deine Dateien im Ordner `DeskHaven` bleiben erhalten.
