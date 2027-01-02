# POE2 Build Guide Overlay

## [⬇ Download the program](../../releases/latest/download/BuildGuide.zip)

Not the green "Code" button: that only gives the source code, without the program.

A small overlay for Path of Exile 2 on Windows. It shows the next step of your build while you level: point, gem, item, rune or quest. It moves on by itself, so you tick almost nothing.

![The tabs Now, Gear and Gems](docs/overlay.png)

## Start

1. Click the download link at the top and unpack the zip.
2. Open "Build Guide.exe". There is nothing to install, and it needs no admin rights. Windows may say "unknown publisher": click More info, then Run anyway.
3. In the game: Windowed Fullscreen, language English. The first page of the overlay shows one more switch that is worth it.
4. Pick the build inside, Whirling Thunder (Monk), or load your own from a Path of Building code or a `.build` file.

All versions stand under [Releases](../../releases).

## Load any build

| Where it is from | What you do |
|---|---|
| Maxroll | copy the link of the guide, click "Load copied link or code". The page opens in your browser: export the build planner files there, the overlay finds them in your Downloads folder and joins the stages |
| any page with a `.build` file (Mobalytics and others) | "Load a file", you can pick all stages at once |
| the text of a `.build` file | copy it and click the same button. Several stages: one after the other |
| a Path of Building code | copy it and click the same button. You don’t need Path of Building for that |

Maxroll doesn’t let programs read its pages. So this program never asks that site for anything, and the download is your own click.

## What it does by itself

- It says what is wrong or missing: an empty support socket, a support that belongs somewhere else, a gem that can go up a level, a slot you left empty.
- For each skill it names the uncut gem that makes it (Skill Gem or Spirit Gem, and its level), and for each support the level of the uncut support gem.
- It reads your whole passive tree from the game: zoom out, press P or Ctrl. Points that aren’t in your build are red, and it says in which order to swap them, ascendancy points and attributes (+5) too.
- It opens its Tree page together with the game's passive tree, as long as you have points to spend.
- It tells you what to do with a quest item (right-click it, or who wants it) and what not to miss in the area you are in.
- “Can I use it yet?”: before each item and skill it says yes, or how much level, Strength, Dexterity, Intelligence or Spirit is missing. What you can’t use yet waits.
- It names a loot filter that fits, with its link.
- It measures itself: Settings, “Speed” shows how fast it is on your PC.

## Keys (all can be changed)

| Key | What it does |
|---|---|
| F5 | open and close |
| Ctrl+F5 | lock: clicks go through to the game |
| hold Ctrl with the mouse on the locked overlay | its buttons work as long as you hold it. Settings: Ctrl, Alt, Shift or off |
| Shift+F5 | the step is done, or: I wear this item now |
| Ctrl+Shift+F5 | small or big view |
| Ctrl+C on an item in the game | wear it, keep the old one, or save it for later |

## How it knows what you have

| What | From where | You do |
|---|---|---|
| level, area, new points, most quests | the game's own log file | nothing |
| all points you already have, and which attribute you picked | one picture when you press P, Ctrl, Alt or Shift with the passive tree zoomed out | move the tree once or twice, it says which part is missing |
| everything at once: gear, runes, gems, points, quests, resistances | Path of Building, only if you use it anyway | nothing. You don’t need it |
| what you wear, take off or put on, quest items in the bag, skills with levels, supports and empty sockets, resistances, points to spend | one picture for each key you press: when you open or close your inventory, skills, character or passive tree | nothing extra |
| your keys for these windows, and whether “Output Dialogue To Chat” is on | the game's settings file, only these lines | nothing |
| one item | the game's copy text | Ctrl+C on it |

## Updates

Once a day the program looks on this page for a newer version and then shows the button "Update now". One click, and it starts again as the new one. Your settings and your progress stay. Fixes for a build come even without that: the program looks for them every 15 minutes and uses them when you are in a town. If a patch of the game breaks a part of the program, that part can be switched off for everybody from here until it is repaired. You can switch the looking off under Settings.

## Good to know

- It never reads the game's memory, never presses a key and never asks for a login.
- It takes one picture of the game for one key you press, never by a timer or a mouse click, as [GGG's rules](https://www.pathofexile.com/developer/docs) ask for. The picture is read at once and never saved. Only the last one stays in memory, small, in case you want to add it to a report.
- It goes online only to look on this page for a new version, build fixes, prices and parts to switch off, and by itself it sends nothing about you.
- **Report a problem**: a click on the small flag, type what is wrong, Submit. Version, build, a picture of the overlay, the end of its diary and your progress go along, and you can read all of it before. Names of characters, your Windows name and folders are taken out. The game's log is never sent. A picture of the game only goes along if you tick it. Reports go to a private list that only the maker of this overlay and his helper Claude read.
- To build it yourself, double-click `build.bat`. It uses the compiler that is part of Windows. How it works: [docs/HOW-IT-WORKS.md](docs/HOW-IT-WORKS.md). How a new version is made: [HOW-TO-PUBLISH.md](HOW-TO-PUBLISH.md).
- The passive tree and the game data come from free projects. Their licences: [docs/LICENCES.txt](docs/LICENCES.txt).

- Live prices come from [poe.ninja](https://poe.ninja). One job on this page fetches them every two hours for everybody ([tools/prices.py](tools/prices.py)), the program itself never calls poe.ninja.

This product isn't affiliated with or endorsed by Grinding Gear Games in any way.
