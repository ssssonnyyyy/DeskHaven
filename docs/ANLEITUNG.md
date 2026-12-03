# DeskHaven – Kurzanleitung

[English](GUIDE.en.md)

![Übersicht: Havens, Media-Player und Kalender](bilder/uebersicht.png)

*Alle Bilder zeigen erfundene Beispieldaten.*

## Installieren

1. `DeskHaven-Setup-<Version>.exe` aus den [Releases](https://github.com/ssssonnyyyy/DeskHaven/releases) laden und starten. Administratorrechte sind nicht nötig.
2. Im Installer wählen, ob DeskHaven mit Windows starten soll.
3. Der Installer ist nicht signiert. Zeigt Windows SmartScreen eine Warnung, geht es über „Weitere Informationen“ → „Trotzdem ausführen“ weiter. Nur bei einer Datei aus diesem Repository tun.

DeskHaven sitzt danach mit einem Symbol neben der Uhr. Rechtsklick darauf öffnet das Menü, Doppelklick die Einstellungen.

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

## Einstellungen

Hier gilt der Standard für alle Havens. Was du an einem Haven einzeln einstellst, hat Vorrang.

<img src="bilder/einstellungen.png" width="420" alt="Einstellungsfenster">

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

## Deinstallieren

Über die Windows-Einstellungen unter „Apps“. Einstellungen und deine Dateien im Ordner `DeskHaven` bleiben erhalten.
