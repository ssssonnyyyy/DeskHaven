using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Markup;

namespace DeskHaven;

/// <summary>
/// UI texts. The German text is the key; English comes from the table below.
/// Language "" = follow Windows (German for de-*, English otherwise).
/// </summary>
internal static class L
{
    public static readonly (string Id, string Name)[] Languages =
        { ("", "Automatisch (Windows)"), ("de", "Deutsch"), ("en", "English") };

    static bool _en;

    public static bool English => _en;

    public static void SetLanguage(string? lang)
    {
        lang = (lang ?? "").Trim().ToLowerInvariant();
        _en = lang switch
        {
            "de" => false,
            "en" => true,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "de",
        };
    }

    public static bool IsEnglish => _en;

    public static string T(string de) => _en && En.TryGetValue(de, out var e) ? e : de;

    public static string F(string de, params object?[] args) => string.Format(T(de), args);

    static readonly Dictionary<string, string> En = new()
    {
        // App / tray
        ["DeskHaven läuft bereits (Symbol im Infobereich der Taskleiste)."] = "DeskHaven is already running (icon in the taskbar notification area).",
        ["Neues DeskHaven"] = "New DeskHaven",
        ["Neues DeskHaven für vorhandenen Ordner…"] = "New DeskHaven for existing folder…",
        ["Alle DeskHavens sperren"] = "Lock all DeskHavens",
        ["Entfernte DeskHavens wiederherstellen"] = "Restore removed DeskHavens",
        ["(keine)"] = "(none)",
        ["Einstellungen…"] = "Settings…",
        ["DeskHaven-Ordner öffnen"] = "Open DeskHaven folder",
        ["Beenden"] = "Exit",
        ["Ablage"] = "Inbox",

        // Manager
        ["Ordner für das neue DeskHaven wählen"] = "Choose a folder for the new DeskHaven",
        ["Der Ordner dieses DeskHavens existiert nicht mehr. Liegt er im Papierkorb, stelle ihn dort wieder her: Dann erscheint das DeskHaven automatisch wieder."] =
            "This DeskHaven's folder no longer exists. If it is in the recycle bin, restore it there and the DeskHaven will come back automatically.",

        // Look
        ["Kantig"] = "Sharp",
        ["Abgerundet"] = "Rounded",
        ["Kristall (Glas)"] = "Crystal (glass)",
        ["Bonbon (verspielt)"] = "Candy (playful)",
        ["Graphit"] = "Graphite", ["Schiefer"] = "Slate", ["Nachtblau"] = "Midnight", ["Tanne"] = "Fir",
        ["Aubergine"] = "Aubergine", ["Bordeaux"] = "Bordeaux", ["Kupfer"] = "Copper", ["Lagune"] = "Lagoon",
        ["Sand"] = "Sand", ["Weiß"] = "White",
        ["Klein"] = "Small", ["Mittel"] = "Medium", ["Groß"] = "Large",

        // DeskHaven window
        ["Name"] = "Name",
        ["Typ"] = "Type",
        ["Änderungsdatum (neueste zuerst)"] = "Date modified (newest first)",
        ["Größe (größte zuerst)"] = "Size (largest first)",
        ["Ordner nicht gefunden:\n{0}"] = "Folder not found:\n{0}",
        ["Ordner kann nicht gelesen werden."] = "Folder cannot be read.",
        ["Dateien hierher ziehen"] = "Drop files here",
        ["„{0}“ konnte nicht geöffnet werden.\n\n{1}"] = "\"{0}\" could not be opened.\n\n{1}",
        ["„{0}“"] = "\"{0}\"",
        ["{0} Elemente"] = "{0} items",
        ["{0} in den Papierkorb verschieben?"] = "Move {0} to the recycle bin?",
        ["DeskHaven – Löschschutz"] = "DeskHaven – Delete protection",
        ["Standard ({0})"] = "Default ({0})",
        ["Standard (aus den Einstellungen)"] = "Default (from settings)",
        ["Eigene Farbe…"] = "Custom color…",
        ["Nur Symbole (0 %)"] = "Icons only (0 %)",
        ["Standardgröße (aus den Einstellungen)"] = "Default size (from settings)",
        ["Beschriftung anzeigen"] = "Show labels",
        ["Titelposition"] = "Title position",
        ["Medien"] = "Media",
        ["Wieder verbinden"] = "Connect again",
        ["Verbindung lösen"] = "Disconnect",
        ["Am Bildschirmrand automatisch einklappen"] = "Roll up automatically at the screen edge",
        ["Kalender"] = "Calendar",
        ["Neuer Kalender"] = "New calendar",
        ["Kalender einrichten…"] = "Set up calendar…",
        ["DeskHaven – Kalender einrichten"] = "DeskHaven – Set up calendar",
        ["Google Kalender: im Browser auf calendar.google.com → Einstellungen → links deinen Kalender wählen → „Kalender integrieren“ → „Privatadresse im iCal-Format“ kopieren und hier einfügen. Mehrere Kalender: eine Adresse pro Zeile."] = "Google Calendar: in the browser open calendar.google.com → Settings → pick your calendar on the left → “Integrate calendar” → copy “Secret address in iCal format” and paste it here. Several calendars: one address per line.",
        ["Die Adresse ist wie ein Passwort. Sie wird verschlüsselt nur auf diesem PC gespeichert. DeskHaven liest den Kalender nur und ändert nichts."] = "The address is like a password. It is stored encrypted on this PC only. DeskHaven only reads the calendar and changes nothing.",
        ["Speichern"] = "Save",
        ["Abbrechen"] = "Cancel",
        ["Jede Zeile muss eine Adresse sein, die mit https:// oder webcal:// beginnt."] = "Every line must be an address starting with https:// or webcal://.",
        ["Die Adresse liefert keinen Kalender."] = "The address does not return a calendar.",
        ["Kalender nicht erreichbar."] = "Calendar cannot be reached.",
        ["Noch kein Kalender verbunden."] = "No calendar connected yet.",
        ["Kalender wird geladen…"] = "Loading calendar…",
        ["Keine Termine in den nächsten {0} Tagen."] = "No appointments in the next {0} days.",
        ["Heute"] = "Today",
        ["Morgen"] = "Tomorrow",
        ["ganztägig"] = "all day",
        ["läuft"] = "ongoing",
        ["bis {0}"] = "until {0}",
        ["(ohne Titel)"] = "(no title)",
        ["Neuer Media-Player"] = "New media player",
        ["Widget umbenennen"] = "Rename widget",
        ["Widget entfernen…"] = "Remove widget…",
        ["Widget „{0}“ entfernen?\n\nWiederherstellen kannst du es über das DeskHaven-Symbol in der Taskleiste."] = "Remove widget “{0}”?\n\nYou can restore it from the DeskHaven icon in the taskbar.",
        ["Nichts läuft gerade"] = "Nothing is playing",
        ["Starte Musik oder ein Video"] = "Start some music or a video",
        ["Unbekannter Titel"] = "Unknown title",
        ["Oben"] = "Top",
        ["Unten"] = "Bottom",
        ["oben"] = "top",
        ["unten"] = "bottom",
        ["Titel unten statt oben anzeigen"] = "Show the title at the bottom instead of the top",
        ["Einklappen (Doppelklick auf Titel)"] = "Collapse (double-click title)",
        ["Position und Größe sperren"] = "Lock position and size",
        ["Design"] = "Style",
        ["Farbe"] = "Color",
        ["Deckkraft"] = "Opacity",
        ["Symbole"] = "Icons",
        ["Sortieren nach"] = "Sort by",
        ["Tab umbenennen"] = "Rename tab",
        ["DeskHaven umbenennen"] = "Rename DeskHaven",
        ["Tab als eigenes DeskHaven lösen"] = "Detach tab into its own DeskHaven",
        ["Anderen Ordner anzeigen…"] = "Show another folder…",
        ["Ordner im Explorer öffnen"] = "Open folder in Explorer",
        ["Aktualisieren"] = "Refresh",
        ["DeskHaven entfernen (gesperrt)"] = "Remove DeskHaven (locked)",
        ["DeskHaven entfernen…"] = "Remove DeskHaven…",
        ["Der Ordner wird in DeskHaven\\.entfernt geparkt."] = "The folder is parked in DeskHaven\\.entfernt.",
        ["Der Ordner bleibt, wo er ist."] = "The folder stays where it is.",
        ["DeskHaven „{0}“ entfernen?\n\nEs wird nichts gelöscht. {1}\nWiederherstellen kannst du es über das DeskHaven-Symbol in der Taskleiste → „Entfernte DeskHavens wiederherstellen“."] =
            "Remove DeskHaven \"{0}\"?\n\nNothing is deleted. {1}\nYou can restore it from the DeskHaven taskbar icon → \"Restore removed DeskHavens\".",
        ["Ordner für dieses DeskHaven wählen"] = "Choose a folder for this DeskHaven",
        ["Ein Dateiname darf keines dieser Zeichen enthalten:\n\\ / : * ? \" < > |"] = "A file name cannot contain any of these characters:\n\\ / : * ? \" < > |",

        // Settings window
        ["DeskHaven – Einstellungen"] = "DeskHaven – Settings",
        ["Aussehen"] = "Appearance",
        ["Standard für alle DeskHavens. Was du bei einem DeskHaven per Rechtsklick eigens einstellst, hat Vorrang."] =
            "Default for all DeskHavens. Whatever you set on a single DeskHaven via right-click takes priority.",
        ["Symbolgröße"] = "Icon size",
        ["Beschriftung unter den Symbolen anzeigen"] = "Show labels under the icons",
        ["Eigene Einstellungen aller DeskHavens zurücksetzen"] = "Reset individual settings of all DeskHavens",
        ["Verhalten"] = "Behavior",
        ["Am Bildschirmrand einklappen"] = "Collapse at the screen edge",
        ["Ziehst du ein DeskHaven an den Rand, bleibt nur der Titel sichtbar. Drüberfahren klappt es auf."] =
            "Drag a DeskHaven to the screen edge and only its title stays visible. Hover over it to expand.",
        ["Magnetisch ausrichten und aneinanderhängen"] = "Snap and attach magnetically",
        ["DeskHavens, die sich berühren, bewegen sich zusammen. Mit gedrückter Alt-Taste ziehst du eines allein heraus. Titel auf einen anderen Titel ziehen = stapeln (Tabs)."] =
            "DeskHavens that touch move together. Hold Alt to drag one out on its own. Drop a title onto another title to stack them (tabs).",
        ["Löschschutz"] = "Delete protection",
        ["Fragt vor jedem Löschen nach, löscht nie endgültig (nur in den Papierkorb), und gesperrte DeskHavens lassen sich nicht entfernen."] =
            "Asks before every delete, never deletes permanently (recycle bin only), and locked DeskHavens cannot be removed.",
        ["Auf dem Desktop aufziehen erstellt ein DeskHaven"] = "Drawing on the desktop creates a DeskHaven",
        ["Mit gedrückter linker Maustaste auf einer freien Stelle des Desktops ein Rechteck ziehen. Werden dabei Symbole markiert, passiert nichts."] =
            "Hold the left mouse button on an empty spot of the desktop and drag a rectangle. If that selects any icons, nothing happens.",
        ["Mit Windows starten"] = "Start with Windows",
        ["Sprache"] = "Language",
        ["Ordner"] = "Folders",
        ["Jedes DeskHaven ist ein Ordner im DeskHaven-Ordner. Neuer Ordner dort = neues DeskHaven, umbenennen = neuer Titel, löschen = DeskHaven weg (wiederherstellbar über das Taskleisten-Symbol)."] =
            "Every DeskHaven is a folder in the DeskHaven folder. New folder there = new DeskHaven, rename = new title, delete = DeskHaven gone (restorable from the taskbar icon).",
        ["DeskHaven-Ordner im Explorer öffnen"] = "Open DeskHaven folder in Explorer",
        ["Schließen"] = "Close",
        ["Alle DeskHavens übernehmen wieder Design, Farbe, Deckkraft, Symbolgröße und Beschriftung von hier. Was du einzeln eingestellt hast, geht dabei verloren.\n\nFortfahren?"] =
            "All DeskHavens will use the style, color, opacity, icon size and labels from here again. Anything you set on individual DeskHavens is lost.\n\nContinue?",
        ["Der Autostart konnte nicht geändert werden.\n\n"] = "Autostart could not be changed.\n\n",

        // Sort wizard
        ["DeskHaven – Desktop sortieren"] = "DeskHaven – Sort desktop",
        ["Desktop automatisch sortieren"] = "Sort the desktop automatically",
        ["Desktop automatisch sortieren…"] = "Sort desktop automatically…",
        ["Letzte Sortierung rückgängig machen"] = "Undo last sorting",
        ["Der Assistent schaut sich alles auf deinem Desktop an und macht Vorschläge, Schritt für Schritt: erst Spiele (nach Genre), dann Programme (nach Zweck), dann Dateien (nach Typ). Bei jedem Schritt entscheidest du, ob und wie Havens erstellt werden. Du kannst jeden Eintrag umsortieren oder abwählen."] =
            "The assistant looks at everything on your desktop and makes suggestions, step by step: games first (by genre), then programs (by purpose), then files (by type). At each step you decide whether and how havens are created. You can move or deselect any entry.",
        ["Die Dateien werden in die Ordner der Havens verschoben, nicht gelöscht. Am Ende und im Taskleisten-Menü kannst du alles rückgängig machen."] =
            "Files are moved into the havens' folders, never deleted. You can undo everything at the end and from the taskbar menu.",
        ["Spiele-Genres online erkennen (Steam)"] = "Detect game genres online (Steam)",
        ["Schickt nur die Namen bzw. Steam-Nummern der Spiele an den Steam-Shop und an SteamSpy, um Genres wie Shooter oder Rennspiel zu bestimmen. Ohne das wird nur eine eingebaute Liste bekannter Spiele genutzt."] =
            "Sends only the games' names or Steam IDs to the Steam store and SteamSpy to determine genres such as shooter or racing. Without it, only a built-in list of well-known games is used.",
        ["Auch den gemeinsamen Desktop aller Benutzer einbeziehen"] = "Include the shared desktop of all users",
        ["Viele Installationsprogramme legen ihre Verknüpfungen dort ab. Zum Verschieben fragt Windows einmal nach Administratorrechten."] =
            "Many installers put their shortcuts there. Windows asks for administrator rights once to move them.",
        ["Assistent beenden"] = "Close assistant",
        ["Überspringen"] = "Skip",
        ["Desktop analysieren"] = "Analyze desktop",
        ["Start"] = "Start",
        ["Fertig"] = "Done",
        ["Weiter"] = "Next",
        ["Abschließen"] = "Finish",
        ["Vorschau:"] = "Preview:",
        ["Desktop wird gelesen…"] = "Reading the desktop…",
        ["Der Desktop konnte nicht gelesen werden."] = "The desktop could not be read.",
        ["Spiele werden online erkannt…"] = "Recognizing games online…",
        ["{0} von {1}"] = "{0} of {1}",
        ["Die Online-Erkennung war nicht erreichbar. Genres stammen nur aus der eingebauten Liste."] =
            "Online detection was unreachable. Genres come from the built-in list only.",
        ["Dein Desktop ist schon aufgeräumt"] = "Your desktop is already tidy",
        ["Es gibt nichts zu sortieren."] = "There is nothing to sort.",
        ["{0} Spiele gefunden"] = "{0} games found",
        ["{0} Programme gefunden"] = "{0} programs found",
        ["{0} Dateien und Ordner gefunden"] = "{0} files and folders found",
        ["Nach Genre sortiert. Passt etwas nicht, wähl rechts eine andere Gruppe oder tipp einen eigenen Namen ein."] =
            "Sorted by genre. If something doesn't fit, pick another group on the right or type your own name.",
        ["Nach Zweck sortiert. Passt etwas nicht, wähl rechts eine andere Gruppe oder tipp einen eigenen Namen ein."] =
            "Sorted by purpose. If something doesn't fit, pick another group on the right or type your own name.",
        ["Nach Dateityp sortiert. Passt etwas nicht, wähl rechts eine andere Gruppe oder tipp einen eigenen Namen ein."] =
            "Sorted by file type. If something doesn't fit, pick another group on the right or type your own name.",
        ["Ein Haven pro Genre"] = "One haven per genre",
        ["Ein Haven pro Kategorie"] = "One haven per category",
        ["Ein Haven pro Dateityp"] = "One haven per file type",
        ["Ein Haven „{0}“ mit einem Tab pro Gruppe"] = "One \"{0}\" haven with a tab per group",
        ["Alles in ein Haven „{0}“"] = "Everything in one \"{0}\" haven",
        ["Nicht sortieren"] = "Don't sort",
        ["Gruppen mit nur einem Eintrag unter „{0}“ zusammenfassen"] = "Combine groups with a single entry under \"{0}\"",
        ["Dieser Schritt wird übersprungen."] = "This step will be skipped.",
        ["Nichts ausgewählt."] = "Nothing selected.",
        ["1 Haven"] = "1 haven",
        ["{0} Havens"] = "{0} havens",
        ["{0} erstellen und weiter"] = "Create {0} and continue",
        ["{0} erstellen und abschließen"] = "Create {0} and finish",
        ["{0} werden einsortiert…"] = "Sorting {0}…",
        ["Für Verknüpfungen auf dem gemeinsamen Desktop fragt Windows nach Administratorrechten."] =
            "Windows asks for administrator rights for shortcuts on the shared desktop.",
        ["{0}: übersprungen"] = "{0}: skipped",
        ["{0}: {1} neu, {2} Einträge verschoben"] = "{0}: {1} new, {2} entries moved",
        ["{0} nicht verschiebbar (in Benutzung oder keine Rechte)"] = "{0} could not be moved (in use or no permission)",
        ["{0} vom gemeinsamen Desktop übersprungen (Administratorrechte abgelehnt)"] = "{0} from the shared desktop skipped (administrator rights declined)",
        ["{0}: Fehler – {1}"] = "{0}: error – {1}",
        ["Fertig sortiert"] = "Sorting done",
        ["Rückgängig machen geht auch später noch über das DeskHaven-Symbol in der Taskleiste."] =
            "You can still undo it later from the DeskHaven taskbar icon.",
        ["Alles rückgängig machen"] = "Undo everything",
        ["Alle verschobenen Einträge an ihren alten Platz zurücklegen und die neu erstellten, leeren Havens entfernen?"] =
            "Put all moved entries back where they were and remove the newly created, empty havens?",
        ["Wird rückgängig gemacht…"] = "Undoing…",
        ["Rückgängig gemacht"] = "Undone",
        ["{0} Einträge liegen wieder an ihrem alten Platz."] = "{0} entries are back where they were.",
        ["{0} konnten nicht zurückgelegt werden."] = "{0} could not be put back.",
        ["Bestehende Havens neu sortieren"] = "Re-sort existing havens",
        ["Bestehende Havens neu sortieren…"] = "Re-sort existing havens…",
        ["Die Inhalte der angehakten Havens kommen mit in die Vorschläge und werden neu verteilt. Was du in einem Schritt überspringst, bleibt in seinem Haven."] =
            "The contents of the checked havens are included in the suggestions and redistributed. Whatever you skip in a step stays in its haven.",
        ["Auf dem Desktop liegt nichts mehr. Du kannst aber den Inhalt deiner Havens neu sortieren lassen."] =
            "There is nothing left on the desktop. You can still have the contents of your havens re-sorted.",
        ["aus „{0}“"] = "from \"{0}\"",
        ["bekanntes Spiel"] = "known game",
        ["online erkannt"] = "recognized online",
        ["Spielordner"] = "game folder",

        // Sort groups
        ["Spiele"] = "Games", ["Programme"] = "Programs", ["Dateien"] = "Files",
        ["Shooter"] = "Shooters", ["MOBA"] = "MOBA", ["Rennspiele"] = "Racing", ["Sport"] = "Sports",
        ["Roguelike & Karten"] = "Roguelikes & Cards", ["Party & Koop"] = "Party & Co-op", ["Survival & Horror"] = "Survival & Horror",
        ["Rollenspiele"] = "RPGs", ["Strategie"] = "Strategy", ["Simulation & Aufbau"] = "Simulation & Building",
        ["Casual & Idle"] = "Casual & Idle", ["Action & Abenteuer"] = "Action & Adventure", ["Weitere Spiele"] = "More games",
        ["Launcher"] = "Launchers",
        ["Browser & Internet"] = "Browsers & Internet", ["Kommunikation"] = "Communication", ["Kreativ & Design"] = "Creative & Design",
        ["3D & Maker"] = "3D & Maker", ["Entwicklung"] = "Development", ["Office & Notizen"] = "Office & Notes",
        ["Medien & Musik"] = "Media & Music", ["System & Hardware"] = "System & Hardware", ["Tools"] = "Tools",
        ["Web-Links"] = "Web links", ["Weitere Programme"] = "More programs",
        ["Bilder"] = "Images", ["Dokumente"] = "Documents", ["Videos"] = "Videos", ["Musik & Audio"] = "Music & Audio",
        ["Archive"] = "Archives", ["3D & CAD"] = "3D & CAD", ["Code & Projekte"] = "Code & Projects", ["Installer"] = "Installers",
        ["Ordner"] = "Folders", ["Weitere Dateien"] = "More files",
        ["Ordner…"] = "Folder…",
        ["Media-Player"] = "Media player",
        ["Rechtsklick → Bereich hinzufügen"] = "Right-click → Add section",
        ["Ordner für den Bereich wählen"] = "Choose a folder for the section",
        ["Unter-Haven"] = "Sub-haven",
        ["Bereich hinzufügen"] = "Add section",
        ["Diesen Bereich entfernen"] = "Remove this section",
        ["Bereiche nebeneinander"] = "Sections side by side",
        ["Bereiche untereinander"] = "Sections stacked",
        ["Neues Unter-Haven"] = "New sub-haven",
        ["Ordner im Haven öffnen"] = "Open folders inside the haven",
        ["Kombi-Haven (mehrere Bereiche)"] = "Combo haven (several sections)",
        ["Kombi"] = "Combo",
        ["Gesamt"] = "Master",
        ["Systemklänge"] = "System sounds",
        ["stumm"] = "muted",
        ["Klicken: stumm schalten"] = "Click to mute",
        ["Kein Audiogerät gefunden"] = "No audio device found",
        ["Regler liegend"] = "Horizontal faders",
        ["Regler hochkant"] = "Vertical faders",
        ["Lautstärkemixer"] = "Volume mixer",
        ["Audioausgabe"] = "Audio output",
        ["Lautstärke"] = "Volume",
        ["Fein"] = "Fine",
        ["Eckig"] = "Square",
        ["Rund"] = "Round",
        ["Unsichtbar"] = "Invisible",
        ["Scrollleiste"] = "Scroll bar",
        ["Poster"] = "Poster",
        ["Schallplatte"] = "Record",
        ["Schlank"] = "Slim",
        ["Player-Design"] = "Player design",
        ["Grafikkarte"] = "Graphics card",
        ["GPU-Temperatur"] = "GPU temperature",
        ["CPU-Temperatur (HWiNFO)"] = "CPU temperature (HWiNFO)",
        ["CPU-Temperatur"] = "CPU temperature",
        ["Netzwerk"] = "Network",
        ["Laufzeit"] = "Uptime",
        ["Laufwerk {0}"] = "Drive {0}",
        ["Wie das Design"] = "Like the style",
        ["Breit"] = "Thick",
        ["Segmente"] = "Segments",
        ["Feine Linie"] = "Fine line",
        ["Ringe"] = "Rings",
        ["Werte anzeigen"] = "Values shown",
        ["Balken-Design"] = "Bar style",
        ["HWiNFO laden (für CPU-Temperatur)…"] = "Get HWiNFO (for CPU temperature)…",
        ["nicht verbunden"] = "not connected",
        ["Dafür wird HWiNFO benötigt: im Sensorfenster die CPU-Temperatur für „Gadget“ freigeben. Rechtsklick → HWiNFO laden."] = "This needs HWiNFO: share the CPU temperature for “Gadget” in its sensor window. Right-click → Get HWiNFO.",
        ["Countdown"] = "Countdown",
        ["Ziffernblatt"] = "Face",
        ["Schriftstärke"] = "Weight",
        ["Schriftart"] = "Font",
        ["Akzentfarbe"] = "Accent color",
        ["Datum anzeigen"] = "Show date",
        ["12-Stunden-Anzeige"] = "12-hour clock",
        ["Zeitzonen"] = "Time zones",
        ["Release ändern…"] = "Change release…",
        ["Klassisch"] = "Classic",
        ["Gestapelt"] = "Stacked",
        ["Analog"] = "Analog",
        ["Dünn"] = "Light",
        ["Stunden fett"] = "Bold hours",
        ["Minuten fett"] = "Bold minutes",
        ["Alles fett"] = "All bold",
        ["Wie der Text"] = "Like the text",
        ["Blau"] = "Blue",
        ["Grün"] = "Green",
        ["Rot"] = "Red",
        ["Orange"] = "Orange",
        ["Violett"] = "Violet",
        ["Was erscheint?"] = "What is coming out?",
        ["Jetzt da!"] = "Out now!",
        ["{0} T "] = "{0}d ",
        ["Bitte Datum und Uhrzeit (z. B. 18:00) angeben."] = "Please enter a date and a time (e.g. 18:00).",
        ["EET / EEST (Athen)"] = "EET / EEST (Athens)",
        ["MSK (Moskau)"] = "MSK (Moscow)",
        ["IST (Indien)"] = "IST (India)",
        ["JST (Tokio)"] = "JST (Tokyo)",
        ["Titel"] = "Title",
        ["Ausrichtung"] = "Alignment",
        ["Immer anzeigen"] = "Always show",
        ["Nur beim Drüberfahren"] = "Only on hover",
        ["Kein Titel"] = "No title",
        ["Linksbündig"] = "Left",
        ["Zentriert"] = "Centered",
        ["Rechtsbündig"] = "Right",
        ["Neuer Tab"] = "New tab",
        ["Tab entfernen…"] = "Remove tab…",
        ["Tab „{0}“ entfernen?\n\nEs wird nichts gelöscht. Wiederherstellen kannst du ihn über das DeskHaven-Symbol in der Taskleiste → „Entfernte DeskHavens wiederherstellen“."] = "Remove tab “{0}”?\n\nNothing is deleted. You can bring it back from the DeskHaven icon in the taskbar → “Restore removed DeskHavens”.",
        ["Willkommen bei DeskHaven"] = "Welcome to DeskHaven",
        ["Willkommen / Einrichtung…"] = "Welcome / setup…",
        ["So sollen deine DeskHavens aussehen. Jeder Klick ist sofort in der Vorschau zu sehen; ändern kannst du alles auch später."] = "How your DeskHavens should look. Every click shows in the preview at once; you can change everything later.",
        ["Beispiel"] = "Sample",
        ["Eigenes Cover wählen…"] = "Choose your own cover…",
        ["Eigenes Cover entfernen"] = "Remove own cover",
        ["Aussehen anpassen…"] = "Adjust look…",
        ["Aussehen anpassen"] = "Adjust look",
        ["Sekunden anzeigen"] = "Show seconds",
        ["Weltuhr"] = "World clock",
        ["Zeit umrechnen"] = "Convert a time",
        ["= {0} bei dir"] = "= {0} your time",
        ["Peking"] = "Beijing",
        ["Tokio"] = "Tokyo",
        ["Rückgängig"] = "Undo",
        ["Standard"] = "Default",
        ["Eingang"] = "Inbox",
        ["Uhr"] = "Clock",
        ["Notiz"] = "Note",
        ["System"] = "System",
        ["Weitere Widgets"] = "More widgets",
        ["Schnellsuche"] = "Quick search",
        ["Strg+Alt+Leertaste"] = "Ctrl+Alt+Space",
        ["Schnellsuche mit Strg+Alt+Leertaste"] = "Quick search with Ctrl+Alt+Space",
        ["Findet alles in deinen DeskHavens: Buchstaben tippen, Enter startet."] = "Finds everything in your DeskHavens: type a few letters, Enter starts it.",
        ["Farbe passend zum Hintergrundbild"] = "Color matching the wallpaper",
        ["Spiele-Cover anzeigen"] = "Show game covers",
        ["Zuletzt gespielt"] = "Last played",
        ["Prozessor"] = "Processor",
        ["Arbeitsspeicher"] = "Memory",
        ["Systemlaufwerk"] = "System drive",
        ["{0} GB frei"] = "{0} GB free",
        ["„{0}“ zurückholen"] = "Put “{0}” back",
        ["Wohin?"] = "Where?",
        ["Nichts Neues in Downloads und auf dem Desktop (letzte {0} Tage)."] = "Nothing new in Downloads or on the desktop (last {0} days).",
    };
}

/// <summary>XAML: Text="{local:Tr 'German text'}"</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() { }
    public TrExtension(string text) => Text = text;
    public string Text { get; set; } = "";
    public override object ProvideValue(IServiceProvider serviceProvider) => L.T(Text);
}
