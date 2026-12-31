<p align="center">
  <img src="assets/branding/banner.png" alt="VanePilot" width="640">
</p>

<p align="center">
  <strong>Temperatures and fan control for Windows, in one window</strong>
  <br />
  <a href="#quick-start">Quick start</a>
  ·
  <a href="#find-what-you-need">Guides</a>
  ·
  <a href="docs/faq.md">Common questions</a>
  ·
  <a href="#build-from-source">Build from source</a>
</p>

<p align="center">
  <img src="docs/images/main-window.png" alt="VanePilot's main window with temperature cards on top and fan rows below" width="820">
  <br />
  <sub>Demo mode, with made-up numbers</sub>
</p>

## What it does

- **Shows temperatures** for your CPU, RAM, graphics card and drives, with a short history on each card.
- **Controls your fans** at a fixed speed, or with a curve that follows the temperature.
- **Leaves everything alone until you choose.** No fan is touched before you pick a mode for it.
- **Steps in when it gets hot.** The fans it controls go to 100% if the CPU or GPU overheats.

## Quick start

1. Download the ZIP from the [latest release](https://github.com/PolarTowers/vanepilot/releases/latest).
2. Right-click it, choose **Extract All** and pick a folder you will keep. VanePilot runs from there, with no installer.
3. Open `VanePilot.exe`. [Windows warns about it](docs/faq.md#why-does-windows-warn-me) because the app isn't code-signed.
4. Your graphics card, drives and supported Lian Li hub show up straight away.
5. For CPU and RAM temperatures and motherboard fans, [turn on the extra sensors](docs/sensors.md).
6. Pick a mode for a fan. [Fan control](docs/fan-control.md) explains each one.

To get a newer version later, see [Update VanePilot](docs/settings.md#update-vanepilot).

## Find what you need

| I want to... | Go to |
|---|---|
| Choose a fan mode, edit a curve or set up an AIO | [Fan control](docs/fan-control.md) |
| See CPU and RAM temperatures, or play games with anti-cheat | [Sensors and anti-cheat](docs/sensors.md) |
| Save, import or recover my settings, or start over | [Settings and recovery](docs/settings.md) |
| Fix something, or understand a message | [Common questions](docs/faq.md) |
| See the cooler and fan presets and their sources | [Cooling presets](PRESETS.md) |

In the app, **Options > Help** opens these guides. `README.txt` is a short version that works offline.

## What it works with

VanePilot was made for one PC and has only been tried there. Other hardware may work, but expect gaps.

| Part | Tried on a real PC | Should work, not tried |
|---|---|---|
| Windows | Windows 11, 64-bit | |
| Graphics card | NVIDIA GeForce RTX 3090 Ti | Other NVIDIA, AMD and Intel cards |
| Motherboard fans | ASRock X670E Steel Legend | Boards that LibreHardwareMonitor can control |
| Fan hub | Lian Li UNI hub, SL-Infinity | |
| RAM | DDR5 | DDR4 |

Fans that run from their own hub, such as Corsair iCUE LINK, can't be controlled.

## Build from source

You need Windows and nothing else. In PowerShell, from this folder:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This makes `VanePilot.exe`. Keep `VanePilot.exe.config` and the `lib` folder beside it.

- **Run the tests:** add `-Test` to the command above.
- **Make the download ZIP:** add `-Zip`. It ends up in the `build` folder.
- **Look around safely:** `.\VanePilot.exe --demo` shows made-up numbers and touches no hardware.

## Credits and license

VanePilot is available under the [MIT License](LICENSE). It comes with no warranty, so keep an eye on your temperatures when you change fan settings.

Sensor readings come from [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor). The [libraries it uses](lib/README.md) keep their own licenses. The Lian Li hub messages were documented by the liquidctl and uni-sync projects.
