# DeskHaven – Quick guide

[Deutsch](ANLEITUNG.md)

![Overview: havens, media player and calendar](images-en/overview.png)

*All pictures show made-up sample data.*

## Install

1. Download `DeskHaven-Setup-<version>.exe` from the [releases](https://github.com/ssssonnyyyy/DeskHaven/releases) and run it. No administrator rights needed.
2. Choose in the installer whether DeskHaven should start with Windows.
3. The installer is not signed. If Windows SmartScreen shows a warning, continue with “More info” → “Run anyway”. Only do that for a file from this repository.

DeskHaven then sits as an icon next to the clock. Right-click it for the menu, double-click it for the settings.

## Updates

Shortly after start DeskHaven checks once for a new version, downloads it from [DeskHaven-Releases](https://github.com/ssssonnyyyy/DeskHaven-Releases/releases), installs it in the background and restarts.

## Havens

A haven is a window on the desktop that shows a folder inside `DeskHaven` in your user folder.

| Action | How |
|---|---|
| New haven | Menu next to the clock → “New DeskHaven” |
| Add files | Drag them onto the haven |
| Move | Drag the title |
| Collapse | Double-click the title |
| Make tabs | Drag a title onto another haven's title |
| Look, sort order, lock, rename | Right-click the haven |
| Bring back a removed haven | Menu next to the clock → “Restore removed DeskHavens” |

**Attaching:** Havens snap to each other, take on a similar height or width, and then move together. To separate them, click the chain icon in the title bar (appears on hover) or drag one out while holding Alt.

**Screen edge:** A haven pushed to the edge of the screen can collapse. You can turn this off per haven by right-clicking it, or for all of them in the settings.

## Styles

Sharp, Rounded, Crystal and Candy, each with its own color and opacity. The title can sit at the top or the bottom.

![The four styles](images-en/designs.png)

## Settings

These are the defaults for all havens. Whatever you set on a single haven takes priority. The language can be switched here.

<img src="images-en/settings.png" width="420" alt="Settings window">

## Sort the desktop automatically

Menu next to the clock → “Sort desktop automatically…”. The assistant suggests havens for games, programs and files; you decide at each step. Files are moved, not deleted, and the last sort can be undone.

If genre detection is checked, game names or Steam IDs are sent to Steam and SteamSpy.

![Start page of the sorting assistant](images-en/sorting.png)

## Widgets

![Media player and calendar](images-en/widgets.png)

### Media player

Menu → “New media player”. Shows and controls whatever runs through the Windows media controls, for example Spotify, YouTube in the browser or VLC. No sign-in needed.

### Calendar

Menu → “New calendar”. Shows the appointments of the next 14 days, read-only.

Connect Google Calendar:

1. On calendar.google.com → Settings → pick the calendar on the left → “Integrate calendar”.
2. Copy the **secret address in iCal format**.
3. In the widget click “Set up calendar…” and paste it (one address per line).

> This address is like a password: do not share it or show it in screenshots. DeskHaven stores it encrypted on this PC only.

## Uninstall

In the Windows settings under “Apps”. Settings and your files in the `DeskHaven` folder are kept.
