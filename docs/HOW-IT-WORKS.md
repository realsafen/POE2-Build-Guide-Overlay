# Build Guide for PoE2: how it works

One exe, C# 5, .NET Framework 4 (already in Windows). No other files. Your data: `%AppData%\PoE2BuildGuide`.
Build it yourself: double-click `build.bat`. It uses the compiler Windows already has.

## What it reads, and when
| Source | When | What for |
|---|---|---|
| `Client.txt`, the game's log | all the time, new lines within 0.1 s | level, area, passive points, quest points. With the game's option "Output Dialogue To Chat" on (Options, tab UI, near the bottom), also what people say: many quests and trials end with a sentence |
| One picture of the game for one key you press | the key that opens your inventory (I), skills (G), character (C) or passive tree (P); the key that closes it (the same one, Esc, or the game's key for "close all windows", usually Space); Ctrl, Alt or Shift while it is open, at most once a second | what you wear, put on and took off, quest items and uncut gems in the bag, gold; skills with level, weapon set, supports and empty sockets; resistances, attributes, life, mana, spirit; points to spend, the points taken on the passive tree and the attribute picked for each (tree zoomed out). It is read at once and thrown away, unless you switch on "Keep these pictures" |
| `Documents\My Games\Path of Exile 2\poe2_production_Config.ini`, the game's settings | at the start and when it has changed | five keys (inventory, skills, character, passive tree, close all windows) and whether "Output Dialogue To Chat" is on. The part with the login is skipped, nothing is ever written there. A key with Shift or Alt isn't taken over: how the game writes that isn't known for certain |
| Your Downloads folder and the game's folder `BuildPlanner` | only after you have loaded a link to Maxroll, once a second, for 30 minutes at most | names and times of files ending in `.build` that are newer than that click. They are read when you click "Load". The program itself asks Maxroll for nothing: its rules (https://maxroll.gg/robots.txt) don't allow that to programs |
| Clipboard | once, right after you press Ctrl+C in the game | the item or gem under your mouse |
| `poe_api_response.json` in Path of Building's program folder | when it changes: Path of Building writes the game's whole answer into it each time you press Import | everything at once: gear, runes, gems with supports, points, quest rewards. Resistances, attributes, life and spirit are added up from that. There is no login in this file |
| `Path of Building (PoE2)\Builds\*.xml` | when a file is new or changed | the same for a saved import. A build you only planned is left alone |
| What you type | when you click "Type in" | resistances, attributes, gold |
| github.com | once a day, and when you click "Check now" (Settings, Updates) | is there a newer version of this program? Nothing about you is sent |

It writes its own folder, and one file for the game: `Documents\My Games\Path of Exile 2\BuildPlanner\Build Guide <character>.build`.
A picture is never taken by a timer, because of a mouse click or because of a log line: GGG allows one for each key the player presses (https://www.pathofexile.com/developer/docs). So a change you make with the mouse is seen when you close the window.
All points of the tree can't be on one picture. So they are collected: each picture adds what it shows for certain, and a point nobody has seen is never called missing. Only when every point next to a taken one was seen too is the tree known as a whole, and only then does the program say in which order to swap points. From then on the log is enough, until something doesn't fit.
It never reads the game's memory, never presses a key, and never opens Path of Building's `Settings.xml` (that file holds a login). It goes online only to look on its GitHub page for a new version, build fixes, prices and parts to switch off.

## The parts (folder `src`)
| File | Job |
|---|---|
| Model.cs, Json.cs | the shared format: build, step, character, pop-up |
| Game.cs | game data inside the exe: passive tree, areas, gems, items |
| GameLog.cs | finds and follows the log, skips chat |
| Talk.cs | which sentence of an NPC or boss proves what. Everything else that is said is dropped |
| Roster.cs | your characters: who is played, level, points; tells you from party members |
| RosterLook.cs | after a login: does the picture of the bag or the skills fit the character it is taken for? If not, it waits until that is clear |
| Plan.cs | makes one list of steps from a build |
| Guide.cs | what to do now, what comes next, warnings, pop-ups, late start |
| Swap.cs | points that aren't in the build and a safe order to swap them, what waits for Spirit, and what "That's right" must not tick because it was seen to be otherwise |
| CanUse.cs | "Can I use it yet?" for each item and skill: level, attributes, Spirit. Says "asks for" when nobody has seen the number. For a skill the lowest gem counts that it can be made from |
| ItemText.cs, ItemCheck.cs | reads an item text, compares it with the build |
| Fists.cs | the Monk's gloves: which line they have while he wears them, and which one on the market |
| Look.cs, LookBag.cs, LookSkills.cs, LookTree.cs, LookNodes.cs | read the picture of the game: what is worn, the bag, the skills window, the passive tree. They compare it with the game's own pictures and letters, and only take what is certain |
| TreeCheck.cs, Swap.cs | collect the points seen on the tree; say which ones to give back and take, in an order that never cuts the tree in two |
| GearCheck.cs, GemCheck.cs | compare what you wear and your skills with what the build wants now: right, wrong, empty, missing |
| Quests.cs | what to do with a quest item, and what not to miss in an area (`data/quests.json`, sources in `docs/quests-sources.md`) |
| Journal.cs | a readable journal for each character: what changed, when, and how the program knows it |
| Pob.cs, BuildFile.cs | Path of Building codes and files, the game's `.build` files |
| PobLive.cs, Watcher.cs | the import file, and the table which quest reward proves which quest. Watcher looks every 2 seconds whether a file is new |
| Overlay.cs, Draw*.cs, PopWindow.cs | everything you see |
| Prices.cs | live prices from the branch `prices`, filled by `tools/prices.py`, and the easier search for the trade site |
| Pics.cs | the game's pictures (`data/art.bin`, made by `tools/make-art.py`), the program's own signs, one sentence for each skill (`data/says.gz`), and the eight colour themes |
| Shelf.cs, Fetch.cs | the loaded builds; finds the files you download from a page that programs may not read |
| GameOptions.cs | the five keys and the dialogue option from the game's settings file |
| Speed.cs | how long things took, for the page "Speed" and the diary |
| App.cs, Keys.cs, Settings.cs, Native.cs ... | puts it together: keys, tray, files, clipboard |
| Live.cs | build fixes without a new version, and the emergency switch: the branch `live` of this page, asked every 15 minutes. `tools/live.py` fills it |
| Updater.cs, Version.cs, SelfTest.cs | looks for a newer version, checks it, puts it in place, and takes it back if it doesn't start. `tools/release.py` makes the releases on GitHub |

The Monk's gloves: with the ascendancy point Way of the Stonefist the game shows other lines on them while he wears them, so the program turns those back into the ones on the market before it compares them with the build.

The way of one level up: line in the log, `GameLog`, `Roster` (new level), `Guide` (which steps are possible now), `PopWindow`.

## How it makes sure that nothing is missed
1. Every 5 minutes, and at each logout, the last part of the log is read a second time and compared with what is known about you. What is missing is put right and noted in the journal.
2. When the game writes into another log file (second installation, reinstalled), the program changes over by itself.
3. Of the 26 quests with a permanent reward, 12 show in the log at once by their points, 7 more by a sentence if the game writes speech into the chat, and one Import proves all 14 whose reward isn't points: the game sends each of those rewards as a hidden point of the tree.
4. What nothing has proved yet steps aside by itself once you are clearly past it, and stays in the list as "not checked". He can tick it himself: after a late start a list asks for all of them at once.
5. Killing a boss isn't enough when its reward lies in the bag: a quest item seen there is named until it is gone, only then the step is done.
6. Settings, "What I see" shows each source with its age, and what to do when one is silent. Files: `characters\<name>-journal.txt`, `log.txt` (diary of the program), `new-lines.txt` (kinds of log lines it doesn't know yet, without chat and names).

## How it knows who you are
The log names nobody after a login, and party members' level lines look like your own. So:
1. Names that "joined" or "left the area" are never you. A name is yours when its levels go up one by one, or when it starts in The Riverbank.
2. After a login the first area tells who is played: the same area with the same number (seed) as last time means the same character.
3. If it isn't sure, the overlay says "Playing: ..." and one click changes it.
4. Until it is sure, a picture of the bag or the skills that doesn't fit this character changes nothing. It waits and goes to the right one as soon as that is clear.

## A build file (folder `builds`, plain JSON)
- `points`: passive points in the order they are taken. `node` is Path of Building's number, `id` the game's name, `out` means give it back, `trial` marks ascendancy points.
- `gear`: slot, level, name, needed stats with `min`, runes, price limit, link to the trade search.
- `gems`: skill, level from and until, supports with the most important first.
- `steps`: quests with a permanent bonus, trials, changes, things to buy early.
- `targets`: what the character sheet should show from a level on.
- `after`, on a point, an item, a gem or a step: the id of the step that has to be done first.
- `respec`: the big change, and what must be ready before it.
- `filters`: loot filters that fit, with the level from which on.

Stats use the game's own words with # for the number: `+#% to Fire Resistance`. Sums: `sum:elemental resistance`, `sum:life`. Properties: `prop:Armour`, `prop:DPS`. Number of lines: `count:added damage lines`.
To change a build: edit the JSON in `builds`, then double-click `build.bat`, it packs the file into the program. A file in this format can also be loaded in the overlay (Settings, "Load a file", ending `.build`): it counts like the one inside, only for the player who loads it.

## New patch
`tools/make-data.py` makes the game data again from Path of Building's tree file and the repoe-fork export of the game's tables. Prices and trade links stand in the build files, with their date.

## Where things come from
- Passive tree and the lines of the Monk's gloves: Path of Building for PoE2 (MIT). Game tables: repoe-fork export.
- Levelling, up to the big change at 65 (Monk: 67): Lazy Exile's levelling guides, sorted and explained in the build guide.
- Whirling Thunder: the overlay's own version of an idea by Ronarray.
- Pictures of items and gems: Grinding Gear Games, from the repoe-fork export.
- Loot filters: links to NeverSink's filters on the official site.
- Rules for tools: https://www.pathofexile.com/developer/docs

This product isn't affiliated with or endorsed by Grinding Gear Games in any way.
