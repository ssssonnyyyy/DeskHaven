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

Shortly after start DeskHaven checks once for a new version, downloads it from [DeskHaven-Releases](https://github.com/ssssonnyyyy/DeskHaven-Releases/releases), installs it in the background and restarts. Your arrangement, settings and files stay as they are. If a screen is still off at start, its havens return to their place as soon as it is there.

What changed in each version is in the [changelog](../CHANGELOG.md#changes-english).

## Havens

A haven is a window on the desktop that shows a folder inside `DeskHaven` in your user folder.

| Action | How |
|---|---|
| New haven | Menu next to the clock → “New DeskHaven” |
| Add files | Drag them onto the haven |
| Move | Drag the title |
| Collapse | Double-click the title |
| Make tabs | Drag a title onto another haven's title |
| Look, sort order, widget options | Right-click the haven → “Set up haven…” |
| Lock, collapse, rename, add new things | Right-click the haven |
| Bring back a removed haven | Menu next to the clock → “Restore removed DeskHavens” |

**Attaching:** Havens snap to each other, take on a similar height or width, and then move together. To separate them, click the chain icon in the title bar (appears on hover), right-click → "Detach from neighbours"; on widgets without a title the chain shows on the connected edge when you hover, or drag one out while holding Alt. A detached haven stays detached while it touches others.

**Grid:** The tray menu next to the clock, or a right-click on a haven → "Arrange on grid…" starts the edit mode. The desktop dims a little and shows the grid cells. A haven you move hops from cell to cell; pull an edge and it grows or shrinks by whole cells, depending on how far you pull.

- Set the **cell size** and the **gap between havens** in the small window; the grid follows at once.
- **Align everything to the grid** puts every haven and widget onto the nearest cells. After that, they all follow live when you change the cell size. **Restore the previous arrangement** undoes it.
- Locked havens and havens folded at the screen edge stay where they are.
- **Keep snapping to the grid after editing** (or "Always snap to the grid" in the settings) keeps the grid working while it is hidden.
- "Done" or Esc ends the edit mode.

![Edit mode: havens and widgets in different styles sit exactly on the grid cells](images-en/grid.png)

**Screen edge:** A haven pushed to the edge of the screen can collapse. You can turn this off per haven under “Set up haven…” → Content, or for all of them in the settings.

## Styles

Sharp, Rounded, Crystal, Candy and Studio, each with its own color and opacity. The title can sit at the top or the bottom. **Studio** is a dark panel with a floating title, where each mixer fader and system value gets its own color (picture under [volume mixer](#volume-mixer-and-audio-output)).

![Four of the styles](images-en/designs.png)

**Try it out:** right-click a haven → “Set up haven…”. The window has the pages Appearance, Content and Widget. Every click on style, color or opacity shows on the haven at once. More options are under [look in detail](#look-in-detail).

## Settings

These are the defaults for all havens. Whatever you set on a single haven takes priority. The language can be switched here.

<img src="images-en/settings.png" width="420" alt="Settings window">

## Quick search

**Ctrl + Alt + Space** (or menu next to the clock → “Quick search”): type a few letters, pick with the arrow keys, Enter starts it. It searches all havens and can be turned off in the settings. If another program owns the shortcut, use the menu.

## Games haven

“Set up haven…” → Content:

- **Sort by → Last played**: what you started last is on top. For Steam shortcuts Steam's own record counts as well.
- **Show game covers**: large covers instead of icons. The pictures come
  - for Steam games from Steam's cache on your PC,
  - for Epic games from the Epic Games Launcher (the picture is downloaded once from Epic),
  - otherwise as a cover that DeskHaven paints from the program icon.
- **Search missing covers online (Steam)**: for games of other launchers. Off by default; only the game name is sent to Steam, and only an exact title match counts.
- **Choose your own cover…** (right-click a game): your own picture always wins.

## Color matching the wallpaper

A checkbox in the settings. Havens without a color of their own then take a dark tone from the wallpaper, or from Wallpaper Engine's preview picture while it runs. A change is picked up within about a minute.

## Sort the desktop automatically

Menu next to the clock → “Sort desktop automatically…”. The assistant suggests havens for games, programs and files; you decide at each step. Files are moved, not deleted, and the last sort can be undone.

If genre detection is checked, game names or Steam IDs are sent to Steam and SteamSpy.

![Start page of the sorting assistant](images-en/sorting.png)

## Widgets

![Media player and calendar](images-en/widgets.png)

### Media player

Menu → “New media player”. Shows and controls whatever runs through the Windows media controls, for example Spotify, YouTube in the browser or VLC. No sign-in needed. Below the buttons a small volume slider controls just the program that is playing; a click on the speaker icon mutes it. Build its look from single parts under “Set up haven…”, or take a preset (see [look in detail](#look-in-detail)).

### Calendar

Menu → “New calendar”. Shows the appointments of the next 14 days, read-only.

Connect Google Calendar:

1. On calendar.google.com → Settings → pick the calendar on the left → “Integrate calendar”.
2. Copy the **secret address in iCal format**.
3. In the widget click “Set up calendar…” and paste it (one address per line).

> This address is like a password: do not share it or show it in screenshots. DeskHaven stores it encrypted on this PC only.

### Inbox and note

Menu → “More widgets”.

![Inbox, clock, system values, note and a games haven with covers](images-en/new.png)

- **Inbox**: lists what arrived in Downloads and on the desktop in the last 7 days and suggests a haven. Nothing moves without a click, and the last move can be undone. “✕” hides an entry.
- **Note**: just type, it is saved.

### Clock and countdown

![Clocks in four styles and two countdowns](images-en/clock.png)

**Clock**, under “Set up haven…” → Widget:

- **Clock face**: classic, stacked or analog. Plus font weight, font, accent color, seconds, date and a 12-hour display with AM/PM.
- **Time zones**: named the way game announcements name them, such as UTC, CET, PT, ET or JST. DeskHaven accounts for daylight saving time itself.
- **Convert a time**: enter a time and zone, for example 14:00 PT, and below it shows when that is for you.

Drag the window larger for more rows.

**Countdown**: menu → “More widgets” → “Countdown”. Enter the name, date, time and the time zone of the announcement, and DeskHaven counts down. To edit, right-click → “Change release…”.

### System

“Set up haven…” → Widget → “Values shown”: processor, memory, graphics card, GPU temperature, CPU temperature, FPS, network, uptime and each drive on its own. “Bar style” picks wide bars, segments, a fine line or rings.

**Arranging**: “Set up haven…” → Widget → “Arrange values…”. The values get a frame and can be dragged to where you want them, in every style and bar style. “Done” ends arranging.

![Arranging values in the Square, Rounded with rings, Crystal, Candy and Studio styles](images-en/system-arrange.png)

- **GPU temperature**: comes straight from the driver on NVIDIA. On other graphics cards, use HWiNFO as for the CPU.
- **CPU temperature**: needs HWiNFO. In its sensor window, right-click the value and share it for “Gadget”. “Set up haven…” → Widget → “Get HWiNFO (for CPU temperature)…” opens the download page.
- **FPS**: “Set up haven…” → Widget → “Set up FPS…”.
  - After you agree, DeskHaven downloads Intel's PresentMon and adds your account to the group “Performance Log Users” once, with admin rights. Then sign out of Windows and back in once.
  - It counts the frames of the program in front. Nothing is injected into games.
  - PresentMon only runs while the FPS are on screen.

### Screen brightness

Menu → “More widgets” → “Screen brightness”: one fader per monitor and, with several, one for all, lying or upright (“Set up haven…”). The volume mixer can show them too: “Set up haven…” → Widget → “Also show screen brightness”. Also available as a section in a combo haven.

- External monitors are controlled over DDC/CI. If a monitor is missing, turn DDC/CI on in its own menu. Some TVs, adapters and docks do not pass it through.
- Laptop displays are controlled through Windows.

![Brightness faders in every style and inside the volume mixer](images-en/brightness.png)

### Volume mixer and audio output

![Studio style: mixer lying and upright, system values, player, programs and audio output](images-en/studio.png)

- **Volume mixer**:
  - One fader for everything and one per program that is playing sound, on other output devices too.
  - Click a name to mute it. Under “Set up haven…” the faders lie or stand upright.
- **Audio output**: lists the playback devices. A click makes one the default.

**Own colors**: right-click a fader or system value → “Color”. Works in every style; in the mixer the color stays with the program.

## Combo haven

Menu → “More widgets” → “Combo haven (several sections)”. Several widgets and folders share one window.

![Combo havens side by side and stacked, sub-havens below](images-en/combo.png)

- **“Set up haven…” → Widget → “Add section”**: folder, player, clock, countdown, system, mixer, audio output, calendar, note or inbox.
- **Arranging sections**: side by side or stacked. Drag the dividers with the mouse. Pulling an outer edge changes only the section at that edge; the others stay as they are. With the grid, dividers hop from cell to cell and land on a grid line, and "Align everything to the grid" aligns them too.
- **Right-click inside a section**: → “Set up haven…” shows that section's own settings, for example the time zones of its clock or its bars.

## Sub-havens

“Set up haven…” → Content → “Open folders inside the haven”: subfolders show as a tile with a preview and open inside the haven. The button at the bottom left or Backspace goes back. “New sub-haven” creates a subfolder right away.

## Look in detail

Under “Set up haven…” → Appearance; tabs by right-click:

- **Title**: always shown, only on hover, or no title. Without a title, move the haven by dragging a free spot.
- **Alignment**: content left, centered or right.
- **New tab / Remove tab…**: add tabs directly and remove them again. Removed tabs can be restored like havens.

Also on the Appearance page:

- **Scroll bar**: fine, wide, square, round or invisible, in a color of your choice.
- **Player**: cover shape, arrangement, text alignment, buttons, progress bar, artist, source and volume slider one by one. The presets Classic, Slim, Poster, Record and Segments set them all at once.
- **Bar style**: for system values and the mixer.

## Uninstall

In the Windows settings under “Apps”. Settings and your files in the `DeskHaven` folder are kept.
