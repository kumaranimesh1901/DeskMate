# Install DeskMate on a Mac

**You need** a Mac with Apple Silicon (M1 or newer) and macOS 14 or later. Intel Macs don't work.

1. Download DeskMate from [the website](https://deskmate-c9r.pages.dev/download/).
2. Double-click the `.dmg` file and drag DeskMate onto *Applications*.
3. Open DeskMate. Your Mac says it can't verify the app. Click **Done**, not *Move to Trash*.
4. Open **System Settings › Privacy & Security**, scroll down to *Security* and click **Open Anyway**. Confirm with your password or Touch ID.

Steps 3 and 4 are needed once for each version, because DeskMate is not notarized by Apple. Before you allow it, you can compare the checksum on the download page with your file:

```sh
shasum -a 256 ~/Downloads/DeskMate-<version>.dmg
```

**Start with your Mac:** in DeskMate, *Settings › Launch at startup*. If macOS asks, allow it in *System Settings › General › Login Items*.

**Update:** once a day DeskMate asks GitHub for the newest version number and shows a new version in its menu and under *Settings › Updates*. You can switch that off there. Download the new version and drag it onto *Applications*. Characters and settings are kept.

**Remove:** choose *Settings › Delete All My Data* if you want to remove your characters, settings and keys too. Then quit DeskMate and move it to the Trash.
