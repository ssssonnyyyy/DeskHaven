<img src="Assets/logo.png" width="96" alt="DeskHaven Logo">

# DeskHaven

Desktop-Organizer für Windows 10/11: Havens bündeln Dateien und Verknüpfungen direkt auf dem Desktop.

- Havens mit eigenem Ordner, Tabs, Andocken, Einklappen, Sperren
- Vier Designs (Kantig, Abgerundet, Kristall, Bonbon), Farben und Deckkraft
- Assistent zum automatischen Sortieren des Desktops
- Widgets: Media-Player (Spotify, Browser, VLC …) und Kalender (iCal-Adresse, nur lesen)
- Schnellsuche per Strg+Alt+Leertaste
- Eingang für neue Downloads, Uhr, Notiz und Systemwerte
- Spiele mit Covern und „Zuletzt gespielt“, auf Wunsch Farbe passend zum Hintergrundbild
- Deutsch und Englisch

Die [Kurzanleitung mit Screenshots](docs/ANLEITUNG.md) erklärt die Bedienung.

English: [Quick guide with screenshots](docs/GUIDE.en.md)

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
