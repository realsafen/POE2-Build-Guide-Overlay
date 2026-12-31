# How to publish a new version

You change a file here, GitHub builds the program, and everybody's overlay offers the update.

1. **Change something.** Open a file on this page, for example `src/DrawNow.cs`, and click the pencil. Change it, then click "Commit changes...".
2. **Say what is new.** Write it in the field "Commit message", in plain words. Every player reads that line next to the update button.
3. **Wait about 5 minutes.** The tab "Actions" shows how it goes: yellow means working, green means done. Red means something is wrong with the change: click it, and it says what and where. Then nobody gets anything, the old version stays.
4. **Done.** Every overlay looks once a day. Settings, Updates, "Check now" looks right away. One click on "Update now", and it starts again as the new version.

If you use git or GitHub Desktop: a push to `main` does the same. If Claude is connected to this page, you can also just ask: "Change this in the overlay and publish it."

## Fix a build, without a new version

Change only a file in the folder `builds`, for example `builds/gloomswarm.json`, and commit. GitHub plays the build through first. When it is fine, every overlay gets it within about 20 minutes, by itself, and puts it in use when the player is in a town. The first line of your commit message is what they read. To take it back, undo the change in the file.

## The emergency switch

When a patch of the game breaks a part: tab "Actions", "Build fixes and emergency switch", "Run workflow". Which parts there are stands in [live/README.md](live/README.md).

## Undo a bad version

Tab "Actions", "Build and publish" on the left, "Run workflow". Type the last good version, like `1.1.4`, and click the green button. The files go back to how they were then, and everybody is offered them as a new version with a higher number.

## Keep it safe

Whoever can change this page can change the program on every player's PC. So:

- Turn on two-factor authentication: your picture, Settings, "Password and authentication".
- Give nobody else the right to write here.
- Take a stranger's "pull request" only if you understand every line of it.

The program itself only trusts this page: only github.com, only over a secure connection, only a higher version. Before it replaces anything it checks the size, the SHA-256 and a test run. There is no extra signature: one made on GitHub wouldn't help, because whoever gets into the account gets its key too.

## Your own copy

Make a fork, open its tab "Actions" and switch it on. The programs built there look for updates on your page.
