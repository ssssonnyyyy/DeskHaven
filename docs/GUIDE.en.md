# DeskHaven – Quick guide

[Deutsch](ANLEITUNG.md)

![Overview: havens, media player and calendar](images-en/overview.png)

*All pictures show made-up sample data.*

## Install

1. Download `DeskHaven-Setup-<version>.exe` from the [releases](https://github.com/ssssonnyyyy/DeskHaven/releases) and run it. No administrator rights needed.
2. Choose in the installer whether DeskHaven should start with Windows.
3. The installer is not signed. If Windows SmartScreen shows a warning, continue with “More info” → “Run anyway”. Only do that for a file from this repository.

DeskHaven then sits as an icon next to the clock. Right-click it for the menu, double-click it for the settings.

## Setup on first start

On first start you pick style, color, opacity and icon size with a preview and switch the main features on or off. Later: menu next to the clock → “Welcome / setup…”.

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

**Try it out:** right-click a haven → “Adjust look…”. Every click on style, color or opacity shows on the haven at once.

## Settings

These are the defaults for all havens. Whatever you set on a single haven takes priority. The language can be switched here.

<img src="images-en/settings.png" width="420" alt="Settings window">

## Quick search

**Ctrl + Alt + Space** (or menu next to the clock → “Quick search”): type a few letters, pick with the arrow keys, Enter starts it. It searches all havens and can be turned off in the settings. If another program owns the shortcut, use the menu.

## Games haven

Right-click a haven:

- **Sort by → Last played**: what you started last is on top. For Steam shortcuts Steam's own record counts as well.
- **Show game covers**: large covers instead of icons. The pictures come from Steam's cache on your PC; without a cover the icon stays. Right-click a game → “Choose your own cover…” to set a picture yourself, for example for games that are not from Steam.

## Color matching the wallpaper

A checkbox in the settings. Havens without a color of their own then take a dark tone from the wallpaper, or from Wallpaper Engine's preview picture while it runs. A change is picked up within about a minute.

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

### Inbox, clock, note, system

Menu → “More widgets”.

![Inbox, clock, system values, note and a games haven with covers](images-en/new.png)

- **Inbox**: lists what arrived in Downloads and on the desktop in the last 7 days and suggests a haven. Nothing moves without a click, and the last move can be undone. “✕” hides an entry.
- **Clock**: time and date. Right-click for seconds, a world clock with more cities and “Convert a time” (e.g. 14:00 in Los Angeles = when for you). Drag the window larger for more rows.
- **Note**: just type, it is saved.
- **System**: processor and memory load, free space on the system drive. Temperatures are not shown.

## New: customizing and nesting

- **Title, alignment, tabs** (right-click): title always, on hover or never; content left, centered or right; add, rename and remove your own tabs.
- **Clock**: time zones such as UTC, CET, PT or ET, converter, clock face, weight, font, accent color, seconds, date, 12-hour mode.
- **Countdown**: enter date, time and zone of a release and DeskHaven counts down.
- **System**: pick each value (processor, memory, graphics card, temperatures, network, uptime, drives). CPU temperature needs HWiNFO with Gadget reporting; GPU temperature comes from the NVIDIA driver.
- **Volume mixer** (horizontal or vertical faders, click a name to mute) and **Audio output** (click to switch the default device).
- **Customize look**: scroll bar designs with their own color, player designs, bar designs.
- **Game covers** outside Steam: Epic's picture (downloaded once from Epic), otherwise one painted from the program icon. Your own picture wins.
- **Combo haven**: several widgets and folders in one window, side by side or stacked, with draggable dividers.
- **FPS** (system widget): right-click → “Set up FPS”. After you agree, DeskHaven downloads Intel's PresentMon and adds your account to the group “Performance Log Users” once (admin rights); then sign out and back in. Nothing is injected into games.
- **Covers for other launchers**: right-click → “Search missing covers online (Steam)”. Off by default; only the game name is sent to Steam.
- **Sections of a combo haven**: right-click a section for its own settings.
- **Player building blocks**: choose cover shape, arrangement, text alignment, buttons, progress bar, artist and source one by one; the presets Classic, Slim, Poster, Record and Segments set them all at once.
- **Studio style**: dark panel with a floating title; each mixer fader and system value gets its own color.
- **Own colors**: right-click a mixer fader or system value → “Color”. Works in every style; in the mixer the color stays with the program.
- **Sub-havens**: folders open in place; Backspace or the button at the bottom left goes back.

## Uninstall

In the Windows settings under “Apps”. Settings and your files in the `DeskHaven` folder are kept.
