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

DeskHaven prüft einmal kurz nach dem Start, ob es eine neue Version gibt, lädt sie von [DeskHaven-Releases](https://github.com/ssssonnyyyy/DeskHaven-Releases/releases), installiert sie im Hintergrund und startet neu.

## Havens

Ein Haven ist ein Fenster auf dem Desktop, das einen Ordner unter `DeskHaven` in deinem Benutzerordner zeigt.

| Aktion | So geht's |
|---|---|
| Neues Haven | Menü neben der Uhr → „Neues DeskHaven“ |
| Dateien hinzufügen | Auf das Haven ziehen |
| Verschieben | Am Titel ziehen |
| Einklappen | Doppelklick auf den Titel |
| Tabs bilden | Titel auf den Titel eines anderen Havens ziehen |
| Aussehen, Sortierung, Sperren, Umbenennen | Rechtsklick auf das Haven |
| Entferntes Haven zurückholen | Menü neben der Uhr → „Entfernte DeskHavens wiederherstellen“ |

**Verbinden:** Havens rasten aneinander ein, übernehmen dabei eine ähnliche Höhe oder Breite und bewegen sich dann gemeinsam. Zum Trennen auf das Kettensymbol in der Titelleiste klicken (erscheint beim Darüberfahren) oder ein Haven mit gedrückter Alt-Taste herausziehen.

**Am Bildschirmrand:** Ein an den Rand geschobenes Haven klappt auf Wunsch ein. Das lässt sich pro Haven per Rechtsklick oder für alle in den Einstellungen abschalten.

## Designs

Kantig, Abgerundet, Kristall und Bonbon, jeweils mit eigener Farbe und Deckkraft. Der Titel kann oben oder unten stehen.

![Die vier Designs: oben Kantig und Abgerundet, unten Kristall und Bonbon](bilder/designs.png)

**Ausprobieren:** Rechtsklick auf ein Haven → „Aussehen anpassen…“. Jeder Klick auf Design, Farbe oder Deckkraft ist sofort am Haven zu sehen.

## Einstellungen

Hier gilt der Standard für alle Havens. Was du an einem Haven einzeln einstellst, hat Vorrang.

<img src="bilder/einstellungen.png" width="420" alt="Einstellungsfenster">

## Schnellsuche

**Strg + Alt + Leertaste** (oder Menü neben der Uhr → „Schnellsuche“): ein paar Buchstaben tippen, mit den Pfeiltasten wählen, Enter startet. Gesucht wird in allen Havens. In den Einstellungen abschaltbar. Belegt ein anderes Programm die Tastenkombination, geht die Suche nur über das Menü.

## Spiele-Haven

Rechtsklick auf ein Haven:

- **Sortieren nach → Zuletzt gespielt**: zuletzt Gestartetes steht oben. Bei Steam-Verknüpfungen zählt auch, was Steam selbst gespeichert hat.
- **Spiele-Cover anzeigen**: große Cover statt Symbole. Die Bilder kommen aus dem Zwischenspeicher von Steam auf deinem PC; ohne Cover bleibt das Symbol. Über Rechtsklick auf ein Spiel → „Eigenes Cover wählen…“ setzt du selbst ein Bild, zum Beispiel für Spiele, die nicht aus Steam kommen.

## Farbe passend zum Hintergrundbild

In den Einstellungen anhakbar. Havens ohne eigene Farbe übernehmen dann einen dunklen Ton aus dem Hintergrundbild, bei laufender Wallpaper Engine aus deren Vorschaubild. Ein Wechsel wird innerhalb etwa einer Minute übernommen.

## Desktop automatisch sortieren

Menü neben der Uhr → „Desktop automatisch sortieren…“. Der Assistent schlägt Havens für Spiele, Programme und Dateien vor; du entscheidest bei jedem Schritt. Dateien werden verschoben, nicht gelöscht, und die letzte Sortierung lässt sich rückgängig machen.

Ist die Genre-Erkennung angehakt, werden Spielnamen bzw. Steam-Nummern an Steam und SteamSpy geschickt.

![Startseite des Sortier-Assistenten](bilder/sortieren.png)

## Widgets

![Media-Player in Kristall und Bonbon, Kalender in Kantig und Bonbon](bilder/widgets.png)

### Media-Player

Menü → „Neuer Media-Player“. Zeigt und steuert, was gerade über die Windows-Mediensteuerung läuft, zum Beispiel Spotify, YouTube im Browser oder VLC. Eine Anmeldung ist nicht nötig.

### Kalender

Menü → „Neuer Kalender“. Zeigt die Termine der nächsten 14 Tage, nur lesend.

Google Kalender verbinden:

1. Auf calendar.google.com → Einstellungen → links den Kalender wählen → „Kalender integrieren“.
2. Die **Privatadresse im iCal-Format** kopieren.
3. Im Widget auf „Kalender einrichten…“ klicken und einfügen (eine Adresse pro Zeile).

> Diese Adresse ist wie ein Passwort: nicht weitergeben und nicht in Screenshots zeigen. DeskHaven speichert sie verschlüsselt nur auf diesem PC.

### Eingang, Uhr, Notiz, System

Menü → „Weitere Widgets“.

![Eingang, Uhr, Systemwerte, Notiz und ein Spiele-Haven mit Covern](bilder/neu.png)

- **Eingang**: zeigt, was in den letzten 7 Tagen in Downloads und auf dem Desktop dazugekommen ist, und schlägt ein passendes Haven vor. Verschoben wird nur auf Klick, die letzte Verschiebung lässt sich zurückholen. „✕“ blendet einen Eintrag aus.
- **Uhr**: Uhrzeit und Datum. Per Rechtsklick: Sekunden, Weltuhr mit weiteren Städten und „Zeit umrechnen“ (z. B. 14:00 in Los Angeles = wann bei dir). Für mehr Zeilen das Fenster größer ziehen.
- **Notiz**: einfach hineinschreiben, wird gespeichert.
- **System**: Auslastung von Prozessor und Arbeitsspeicher, freier Platz auf dem Systemlaufwerk. Temperaturen werden nicht angezeigt.

## Neu: Anpassen und Verschachteln

- **Titel, Ausrichtung, Tabs** (Rechtsklick): Titel immer, nur beim Drüberfahren oder gar nicht; Inhalt links, zentriert oder rechts; eigene Tabs anlegen, umbenennen, entfernen.
- **Uhr**: Zeitzonen wie UTC, CET, PT oder ET, Umrechner, Ziffernblatt, Schriftstärke, Schriftart, Akzentfarbe, Sekunden, Datum, 12-Stunden-Anzeige.
- **Countdown**: Datum, Uhrzeit und Zeitzone eines Releases eintragen, DeskHaven zählt herunter.
- **System**: Werte einzeln wählbar (Prozessor, Arbeitsspeicher, Grafikkarte, Temperaturen, Netzwerk, Laufzeit, Laufwerke). Die CPU-Temperatur braucht HWiNFO mit aktivierter Gadget-Ausgabe; die GPU-Temperatur kommt direkt von NVIDIA-Treibern.
- **Lautstärkemixer** (liegend oder hochkant, Klick auf den Namen schaltet stumm) und **Audioausgabe** (Klick wechselt das Standardgerät).
- **Aussehen anpassen**: Scrollleisten-Design mit eigener Farbe, Player-Designs, Balken-Designs.
- **Spiele-Cover** ohne Steam: Epic-Bild (wird einmalig von Epic geladen), sonst ein aus dem Programmsymbol erzeugtes Cover. Ein eigenes Bild hat Vorrang.
- **Kombi-Haven**: mehrere Widgets und Ordner in einem Fenster, nebeneinander oder untereinander, Trennlinien verschiebbar.
- **FPS** (System-Widget): Rechtsklick → „FPS einrichten“. DeskHaven lädt nach deiner Zustimmung PresentMon von Intel und trägt dein Konto einmalig (mit Adminrechten) in die Gruppe „Leistungsprotokollbenutzer“ ein; danach ab- und wieder anmelden. Nichts wird in Spiele eingeschleust.
- **Cover anderer Launcher**: Rechtsklick → „Fehlende Cover online suchen (Steam)“. Standardmäßig aus; dabei wird nur der Spielname an Steam geschickt.
- **Bereiche im Kombi-Haven**: Rechtsklick auf einen Bereich zeigt dessen eigene Einstellungen.
- **Player-Baukasten**: Cover-Form, Anordnung, Textausrichtung, Tasten, Fortschrittsbalken, Interpret und Quelle einzeln wählbar; die Vorlagen Klassisch, Schlank, Poster, Schallplatte und Segmente setzen alles auf einmal.
- **Design „Studio“**: dunkles Panel mit schwebendem Titel; Mixer-Regler und Systemwerte bekommen je eine eigene Farbe.
- **Eigene Farben**: Rechtsklick auf einen Mixer-Regler oder Systemwert → „Farbe“. Gilt in allen Designs; beim Mixer bleibt die Farbe beim Programm.
- **Unter-Havens**: Ordner im Haven öffnen sich an Ort und Stelle; die Rücktaste oder der Knopf unten links führt zurück.

## Deinstallieren

Über die Windows-Einstellungen unter „Apps“. Einstellungen und deine Dateien im Ordner `DeskHaven` bleiben erhalten.
