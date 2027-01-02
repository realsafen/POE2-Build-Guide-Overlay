# The emergency switch

`switch.json` turns one part of the program off for everybody, for example when a patch of the game breaks the reading of a window. Nobody has to update. It reaches the players within about 20 minutes.

**The easy way:** tab "Actions", "Build fixes and emergency switch" on the left, "Run workflow". Choose the part, "off" or "on", write one short sentence why, click the green button.

| Part | What stops |
|---|---|
| look | all pictures of the game windows |
| bag, skills, sheet, tree | only the pictures for that window |
| items | the answer to Ctrl+C on an item |
| file | writing the points for the game's own tree |
| fetch | looking for build files in Downloads |
| options | reading the keys from the game's settings |
| art | the game's own pictures of skills and items; the program's own signs take their place |
| prices | live prices; our own limits stay |
| builds | build fixes without an update |
| report | the button "Report a problem" |

- It can only turn a part off that a player has on. It can't turn anything on that a player switched off.
- It counts up to the version that is the newest one at that moment. The next version, with the repair in it, has the part on again by itself.
- `builds_from` is the oldest version that understands the files in `builds/`. Raise it when a build needs a new version.
