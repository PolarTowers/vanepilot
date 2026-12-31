# Sensors and anti-cheat

[Back to the main page](../README.md)

- [What works without a driver](#what-works-without-a-driver)
- [Turn on CPU, RAM and AIO sensors](#turn-on-cpu-ram-and-aio-sensors)
- [Before you play a game with anti-cheat](#before-you-play-a-game-with-anti-cheat)

## What works without a driver

Graphics card and drive temperatures, a supported Lian Li hub, and the load and size of your CPU and RAM. Readings your hardware doesn't have are left out.

## Turn on CPU, RAM and AIO sensors

CPU and RAM temperatures and motherboard fans, including most AIOs, need a separate driver called PawnIO.

1. Install PawnIO 2.2.0 or newer from [pawnio.eu](https://pawnio.eu/).
2. Restart VanePilot.
3. Click **CPU, RAM and AIO sensors: off** at the top right to turn it on.

While the sensors are off, the CPU and RAM cards say "Paused" and still show the load. Fans that follow the hotter of CPU and GPU then follow the GPU. A curve that follows only the CPU holds 70%.

## Before you play a game with anti-cheat

Some anti-cheats object to drivers like PawnIO. To be careful, turn the sensors off **before** you start the game:

1. Click **CPU, RAM and AIO sensors: on** to turn it off.
2. Check that the bottom of the window says "unloaded".

This gives motherboard fans back to the BIOS and unloads PawnIO from Windows. It stays unloaded, also after a restart, until you turn the sensors on again. Closing VanePilot doesn't unload it.

**If it says "still loaded",** another program is probably using PawnIO. VanePilot can offer to close some common ones, such as Fan Control and HWiNFO. Otherwise, restart Windows.

**If FACEIT starts while PawnIO is loaded,** VanePilot asks whether to unload it. It never does that by itself.

> [!IMPORTANT]
> VanePilot can't promise that an anti-cheat will accept your PC. PawnIO is still installed after it is unloaded. If a game names `PawnIO.sys`, uninstall PawnIO and restart Windows.

FACEIT has blocked older PawnIO versions. One user reported that 2.2.0 fixed it, but FACEIT hasn't confirmed that.
