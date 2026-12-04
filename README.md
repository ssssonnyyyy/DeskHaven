<img src="Assets/logo.png" width="96" alt="DeskHaven Logo">

# DeskHaven

Desktop-Organizer für Windows 10/11: Havens bündeln Dateien und Verknüpfungen direkt auf dem Desktop.

- Havens mit eigenem Ordner, Tabs, Unter-Havens, Andocken, Einklappen, Sperren
- Bearbeitungsmodus mit einstellbarem Raster: Havens und Widgets springen von Zelle zu Zelle
- Fünf Designs (Kantig, Abgerundet, Kristall, Bonbon, Studio), Farben, Deckkraft, Titel und Scrollleisten nach Wunsch
- Kombi-Havens: mehrere Widgets und Ordner in einem Fenster
- Assistent zum automatischen Sortieren des Desktops
- Widgets: Media-Player als Baukasten, Kalender (iCal-Adresse, nur lesen), Uhr mit Zeitzonen und Umrechner, Countdown, Lautstärkemixer, Audioausgabe, Bildschirmhelligkeit
- System-Widget mit Prozessor, Grafikkarte, Temperaturen, FPS, Netzwerk und Laufwerken
- Schnellsuche per Strg+Alt+Leertaste, Eingang für neue Downloads, Notiz
- Spiele mit Covern (Steam, Epic, selbst gemalt) und „Zuletzt gespielt“, auf Wunsch Farbe passend zum Hintergrundbild
- Deutsch und Englisch

Die [Kurzanleitung mit Screenshots](docs/ANLEITUNG.md) erklärt die Bedienung.

English: [Quick guide with screenshots](docs/GUIDE.en.md)

Änderungen pro Version: [Changelog](CHANGELOG.md)

![DeskHaven](docs/bilder/uebersicht.png)

## Installieren

`DeskHaven-Setup-<Version>.exe` aus den Releases laden und ausführen. Keine Administratorrechte nötig, Autostart ist im Installer wählbar.
Beim Deinstallieren bleiben Einstellungen und Dateien erhalten.

## Selbst bauen

Voraussetzungen: .NET 8 SDK, für den Installer zusätzlich Inno Setup 6.

```powershell
dotnet build
```

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

Ein Tag wie `v0.1.0` baut den Installer auf GitHub und legt ein Release an.
