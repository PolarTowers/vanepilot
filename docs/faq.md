# Common questions

[Back to the main page](../README.md)

**Starting**
- [Why does Windows warn me?](#why-does-windows-warn-me)
- [Why does it say the "lib" folder is missing?](#why-does-it-say-the-lib-folder-is-missing)
- [Where did the window go?](#where-did-the-window-go)

**Readings**
- [Why do the CPU and RAM cards say "Paused"?](#why-do-the-cpu-and-ram-cards-say-paused)
- [Why does the RAM card say "No temp sensor"?](#why-does-the-ram-card-say-no-temp-sensor)
- [What does "DDR5-4800 (5600 max)" mean?](#what-does-ddr5-4800-5600-max-mean)
- [Is the AIO's speed correct?](#is-the-aios-speed-correct)

**Fans**
- [Why is a fan missing?](#why-is-a-fan-missing)
- [Why can't I choose a mode for my AIO?](#why-cant-i-choose-a-mode-for-my-aio)
- [Why are my fans at 100%?](#why-are-my-fans-at-100)
- [Why did a fan speed up when I closed VanePilot?](#why-did-a-fan-speed-up-when-i-closed-vanepilot)

**Something else**
- [How do I report a problem?](#how-do-i-report-a-problem)

## Starting

### Why does Windows warn me?

VanePilot isn't code-signed, so Windows can't tell who made it. You may see two messages:

- **"Windows protected your PC":** click **More info**, then **Run anyway**. Only do this if you downloaded VanePilot from its [own release page](https://github.com/PolarTowers/vanepilot/releases/latest).
- **"Unknown publisher":** this asks for administrator permission, which VanePilot needs to read drive temperatures.

### Why does it say the "lib" folder is missing?

It was probably opened from inside the ZIP. Right-click the ZIP, choose **Extract All**, and open `VanePilot.exe` in the new folder.

### Where did the window go?

If **Minimize to the hidden icons tray** is on, look for the VanePilot icon by the clock, sometimes behind the small ^ arrow, and double-click it. Opening VanePilot again also brings the window back.

## Readings

### Why do the CPU and RAM cards say "Paused"?

Their sensors are off. See [Turn on CPU, RAM and AIO sensors](sensors.md#turn-on-cpu-ram-and-aio-sensors).

### Why does the RAM card say "No temp sensor"?

Many DDR4 sticks don't have one. Everything else on the card still works.

### What does "DDR5-4800 (5600 max)" mean?

Your RAM runs at 4800 but is sold as 5600. Usually XMP or EXPO is off in the BIOS.

### Is the AIO's speed correct?

VanePilot shows the number the motherboard reports. ARCTIC says the pump speed shown for the Liquid Freezer III is 50% higher than the real speed. The Pro may do the same.

## Fans

### Why is a fan missing?

- **It's on the motherboard:** [turn on the sensors](sensors.md#turn-on-cpu-ram-and-aio-sensors).
- **It isn't spinning:** turn on **Options > Show empty fan ports**.
- **It has its own hub:** VanePilot only controls supported Lian Li UNI hubs, not hubs such as Corsair iCUE LINK.

### Why can't I choose a mode for my AIO?

It is set up as a cooler that needs 100%, so the BIOS controls it. If its manual gives a lower safe speed, click **Set up**, choose "Another AIO" and enter that number.

### Why are my fans at 100%?

Either the CPU or GPU is overheating, or a fan stopped reporting its speed. A message at the top of the window or on the fan's own row says which. If a fan stopped, check that it spins and that its cable is in.

### Why did a fan speed up when I closed VanePilot?

Hub fans are left at 50% or more, because nothing adjusts them once VanePilot is closed. Motherboard fans go back to the BIOS.

## Something else

### How do I report a problem?

Click **Save report** at the top of the window. It saves `report.txt` in VanePilot's folder with your hardware, readings and recent events. Read it before you share it, because it describes your PC.
