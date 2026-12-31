# Fan control

[Back to the main page](../README.md)

- [Choose a mode](#choose-a-mode)
- [Edit a curve](#edit-a-curve)
- [Set up a motherboard header](#set-up-a-motherboard-header)
- [Built-in protection](#built-in-protection)

## Choose a mode

Each fan has its own row with a menu. Nothing changes until you pick something other than the first choice.

| Mode | What happens |
|---|---|
| **BIOS controls it** (motherboard) or **Not controlled** (hub) | VanePilot only shows the speed. |
| **Follow motherboard** (hub only) | The hub copies a motherboard fan plug. This needs the hub's cable to that plug. |
| **Fixed speed** | One constant speed, set with the slider. |
| **Follow temperature** | The speed follows a curve you can edit. |

Curves only work while VanePilot runs. To have it start by itself, turn on **Options > Start with Windows**.

Don't run L-Connect or another fan control program at the same time. They would work against each other.

## Edit a curve

Choose **Follow temperature**, then click **Edit curve**.

<img src="images/fan-curve.png" alt="The curve editor, with temperature along the bottom and fan speed up the side" width="560">

- **Drag** a point to move it.
- **Click** an empty spot to add a point, up to 8.
- **Right-click** a point to remove it.

At the top, choose which temperature the fan follows: the CPU, the GPU, or the hotter of the two.

## Set up a motherboard header

A motherboard can't tell a pump from a fan, so VanePilot asks what is plugged in before it controls a header for the first time. Click **Set up** on the row to change it later.

<img src="images/set-up.png" alt="The Set up window with an AIO selected" width="460">

1. Choose what is plugged in: a fan, an AIO or a CPU air cooler.
2. Choose your model. The lists only have models with figures from their own maker, see [Cooling presets](../PRESETS.md).
3. If yours isn't listed, choose "Another..." and enter the lowest speed from its manual.

**For an AIO whose manual gives no lowest speed, keep 100%.** Its pump may need full speed.

A cooler that needs 100% is left to the BIOS. VanePilot shows its speed but offers no modes, so set that header to full speed in the BIOS.

If an AIO has one cable for everything, its pump and radiator fans change speed together.

## Built-in protection

These limits apply to the fans VanePilot controls. A preset or your own number can raise them, but never lower them.

| When | What VanePilot does |
|---|---|
| Always | Keeps motherboard fans at 30% or more, and hub fans at 20% or more |
| CPU at 92 °C or GPU at 88 °C | Runs every fan it controls at 100% until things cool down |
| A curve loses its temperature | Holds the fan at 70% |
| A fan or pump that was turning reads 0 RPM | Sets it to 100% and warns you |
| You close VanePilot | Gives motherboard fans back to the BIOS and leaves hub fans at 50% or more |

If Windows or Task Manager force-closes VanePilot, fans keep their last speed until you open it again or restart the PC.
