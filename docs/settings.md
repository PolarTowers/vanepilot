# Settings and recovery

[Back to the main page](../README.md)

- [Save a copy you can go back to](#save-a-copy-you-can-go-back-to)
- [Import a copy](#import-a-copy)
- [If the settings get damaged](#if-the-settings-get-damaged)
- [Start over](#start-over)
- [Window size and place](#window-size-and-place)
- [Update VanePilot](#update-vanepilot)
- [Moving from PC Monitor](#moving-from-pc-monitor)
- [Uninstall](#uninstall)

VanePilot saves every change by itself. You only need this page to keep a copy, go back to one, or fix a problem.

## Save a copy you can go back to

Do this once your fans are set the way you like, and before you try something new.

<img src="images/settings-file.png" alt="Options, Settings file, with Export settings and Import settings" width="400">

1. Open **Options > Settings file > Export settings**.
2. Choose where to keep the file. The date is already in its name.

The copy holds your fan modes, curves, names and cooler setup, plus most options. It leaves out the window's size and place and whether the sensors are on. **Start with Windows** isn't in it either, because Windows keeps that itself.

## Import a copy

1. If the copy has motherboard fans, [turn on the sensors](sensors.md#turn-on-cpu-ram-and-aio-sensors) first, so VanePilot can find them.
2. Open **Options > Settings file > Import settings** and choose the file.
3. Read what will change, then confirm. Until you do, nothing changes.

Fans this PC doesn't have are left out. Fans that aren't in the file are no longer controlled.

> [!WARNING]
> Don't import a file from a PC with a different cooler. Its lowest safe speed can be different.

## If the settings get damaged

You don't have to do anything. VanePilot keeps a second copy of your settings and uses it if the first is damaged or missing. If both are unusable, it starts fresh and controls no fans. Either way, it tells you.

**This backup isn't an undo.** It is updated with every change, so it can't bring back last week's curve. Only a copy you exported can do that.

These files are in VanePilot's folder:

| File | What it is |
|---|---|
| `settings.json` | Your current settings |
| `settings.backup.json` | The automatic second copy |
| `settings.broken.json` | A damaged file, kept in case you need something from it |

## Start over

1. Export a copy if you may want your settings back.
2. Close VanePilot. If it's hidden by the clock, right-click its icon and choose **Exit**.
3. Delete both `settings.json` and `settings.backup.json`. With only one gone, the other brings your settings back.

VanePilot then opens fresh and leaves every fan alone.

## Window size and place

VanePilot opens where you left it. These choices are in **Options > Window**:

- **Shrink to fit the screen** draws everything a bit smaller on a monitor with large scaling, so nothing is cut off.
- **Remember size per monitor** gives each monitor its own size once you resize the window there. It works for up to 3 monitors at 100% scaling.
- **Minimize to the hidden icons tray** hides the window by the clock instead of in the taskbar.
- **Reset window size** goes back to the standard size.

## Update VanePilot

1. Close VanePilot. If it's hidden by the clock, right-click its icon and choose **Exit**.
2. Download the new ZIP from the [latest release](https://github.com/PolarTowers/vanepilot/releases/latest).
3. Open the ZIP and copy everything inside its `VanePilot` folder into the folder you use now. Replace the old files.

Your settings stay, because the ZIP doesn't contain any.

## Moving from PC Monitor

VanePilot used to be called PC Monitor. Your settings and exported copies still work.

1. In PC Monitor, turn off **Options > Start with Windows** if it is on. VanePilot can't turn off the old one for you.
2. Close PC Monitor. If it's hidden by the clock, right-click its icon and choose **Exit**.
3. Open VanePilot from the same folder, so it finds your settings.
4. Turn on **Start with Windows** in VanePilot if you want it.

## Uninstall

1. Turn off **Options > Start with Windows**.
2. If you use the sensors, turn them off so PawnIO is unloaded.
3. Close VanePilot and delete its folder.

PawnIO is a separate program. If nothing else needs it, uninstall it in Windows Settings.
