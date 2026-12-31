VanePilot
Temperatures and fan control for Windows

This is the short version. The full guides are in the "docs" folder and open in
any text editor. In the app, Options, Help shows them online, with pictures.

  docs\fan-control.md   fan modes, curves, AIO setup and protection
  docs\sensors.md       CPU, RAM and AIO sensors, and games with anti-cheat
  docs\settings.md      saving, importing and recovering your settings
  docs\faq.md           common questions

START
Extract the whole ZIP to a folder you will keep. To update later, close VanePilot
and copy the new files over the old ones. Your settings stay.
Open VanePilot.exe and accept the Windows prompt. It says "Unknown publisher"
because the app isn't code-signed. It needs administrator permission to read
drive temperatures.

SENSORS
Graphics card, drives and supported Lian Li hubs work straight away. CPU and RAM
temperatures and motherboard fans, including most AIOs, need the PawnIO driver:
1. Install PawnIO 2.2.0 or newer from https://pawnio.eu/
2. Restart VanePilot, then click "CPU, RAM and AIO sensors: off" to turn it on.

FANS
Nothing changes until you pick a mode for a fan. VanePilot asks what is plugged
into a motherboard header before it controls it. For an AIO whose manual gives
no lowest speed, keep 100%.
Curves only work while VanePilot runs. Don't run L-Connect or another fan
control program at the same time.

SAFETY
- Motherboard fans never go below 30%, hub fans never below 20%.
- CPU at 92 C or GPU at 88 C: every fan VanePilot controls goes to 100%.
- Closing VanePilot gives motherboard fans back to the BIOS and leaves hub fans
  at 50% or more. If it is force-closed, fans keep their last speed until you
  open it again or restart the PC.

GAMES WITH ANTI-CHEAT
Turn the sensors off BEFORE you start the game, and check that the bottom of the
window says "unloaded". Closing VanePilot doesn't unload PawnIO. This can't
promise that an anti-cheat will accept your PC. If a game names PawnIO.sys,
uninstall PawnIO and restart Windows.

SETTINGS
Changes are saved by themselves. To keep a copy you can go back to, use Options,
Settings file, Export settings. The automatic backup only helps if the settings
file is damaged or missing. It isn't an undo.
To start over, close VanePilot and delete settings.json and settings.backup.json.

COMING FROM PC MONITOR
Turn off "Start with Windows" in PC Monitor and close it. Then open VanePilot
from the same folder. It uses the same settings. Turn "Start with Windows" on
again in VanePilot if you want it.

UNINSTALL
Turn off "Start with Windows" in Options, turn the sensors off, close VanePilot
and delete its folder. PawnIO is a separate program with its own uninstaller.

CREDITS AND LICENSE
VanePilot is under the MIT License, without any warranty. See the LICENSE file.
The libraries in "lib" keep their own licenses, see lib\README.md.
Sensors: LibreHardwareMonitor (MPL 2.0),
https://github.com/LibreHardwareMonitor/LibreHardwareMonitor
Lian Li hub messages: documented by the liquidctl and uni-sync projects.
