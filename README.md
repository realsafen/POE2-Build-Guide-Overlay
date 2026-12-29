# POE2 Build Guide Overlay

## [⬇ Download the program](../../releases/latest/download/BuildGuide.zip)

Not the green "Code" button: that only gives the source code, without the program.

A small overlay for Path of Exile 2 on Windows. It shows the next step of your build while you level: point, gem, item, rune or quest. It moves on by itself, so you tick almost nothing.

![The tabs Now and Tree](docs/overlay.png)

## Start

1. Click the download link at the top and unpack the zip.
2. Open "Build Guide.exe". There is nothing to install, and it needs no admin rights. Windows may say "unknown publisher": click More info, then Run anyway.
3. In the game: Windowed Fullscreen, language English. The first page of the overlay shows one more switch that is worth it.
4. Pick a build: Gloomswarm (Huntress), Shadow, Whirling Thunder (Monk), or load your own from a Path of Building code or a `.build` file.

All versions stand under [Releases](../../releases).

## Keys (all can be changed)

| Key | What it does |
|---|---|
| F5 | open and close |
| Ctrl+F5 | lock: clicks go through to the game |
| Shift+F5 | the step is done, or: I wear this item now |
| Ctrl+Shift+F5 | small or big view |
| Ctrl+C on an item in the game | wear it, keep the old one, or save it for later |

## How it knows what you have

| What | From where | You do |
|---|---|---|
| level, area, points, most quests | the game's own log file | nothing |
| everything at once: gear, runes, gems, points, quests, resistances | Path of Building, when you press Import there | one click, now and then |
| uniques you wear, gems, resistances | one picture when you open your inventory, skills or character window | nothing extra |
| one item | the game's copy text | Ctrl+C on it |

## Updates

Once a day the program looks on this page for a newer version and then shows the button "Update now". One click, and it starts again as the new one. Your settings and your progress stay. You can switch the looking off under Settings.

## Good to know

- It never reads the game's memory, never presses a key and never asks for a login.
- It goes online only to look for a new version of itself, and sends nothing about you.
- To build it yourself, double-click `build.bat`. It uses the compiler that is part of Windows. How it works: [docs/HOW-IT-WORKS.md](docs/HOW-IT-WORKS.md). How a new version is made: [HOW-TO-PUBLISH.md](HOW-TO-PUBLISH.md).
- The passive tree and the game data come from free projects. Their licences: [docs/LICENCES.txt](docs/LICENCES.txt).

This product isn't affiliated with or endorsed by Grinding Gear Games in any way.
