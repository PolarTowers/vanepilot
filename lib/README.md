# Libraries

VanePilot uses these libraries unchanged. Each keeps its own license, separate from [VanePilot's](../LICENSE).

| File | Version | Copyright | License | Source code |
|---|---|---|---|---|
| LibreHardwareMonitorLib.dll | 0.9.6, commit abfc4f5 | LibreHardwareMonitor contributors | [MPL 2.0](licenses/MPL-2.0.txt) | [GitHub](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/abfc4f5705419d62cd6000f45a92563415c165fc) |
| DiskInfoToolkit.dll | 2.1.0 | Florian K. | [MPL 2.0](licenses/MPL-2.0.txt) | [GitHub](https://github.com/Blacktempel/DiskInfoToolkit/tree/4ef515cfcd9a5712004cd8a52b96be406f9e02f2) |
| RAMSPDToolkit-NDD.dll | 1.5.0 | Florian K. | [MPL 2.0](licenses/MPL-2.0.txt) | [GitHub](https://github.com/Blacktempel/RAMSPDToolkit/tree/713038f919d85397214e17644d78534dc15a2fd2) |
| BlackSharp.Core.dll | 1.0.12 | Florian K. | [MPL 2.0](licenses/MPL-2.0.txt) | [GitHub](https://github.com/Blacktempel/BlackSharp/tree/73518721e0db97c51289563808b24884d8e13ffe) |
| HidSharp.dll | 2.6.4 | James F. Bellinger | [Apache 2.0](licenses/HidSharp-Apache-2.0.txt) | [Project page](https://software.seekye.com/hidsharp) |
| System.Memory.dll | 4.6.3 | .NET Foundation and Contributors | [MIT](licenses/dotnet-MIT.txt) | [GitHub](https://github.com/dotnet/maintenance-packages) |
| System.Numerics.Vectors.dll | 4.6.1 | .NET Foundation and Contributors | [MIT](licenses/dotnet-MIT.txt) | [GitHub](https://github.com/dotnet/maintenance-packages) |
| System.Runtime.CompilerServices.Unsafe.dll | 6.1.2 | .NET Foundation and Contributors | [MIT](licenses/dotnet-MIT.txt) | [GitHub](https://github.com/dotnet/maintenance-packages) |

## Inside these files

- **LibreHardwareMonitorLib.dll** contains [PawnIO modules](https://github.com/namazso/PawnIO.Modules), under [LGPL 2.1](licenses/PawnIO.Modules-LGPL-2.1.txt). Its other parts are listed in [its own notices](licenses/LibreHardwareMonitor-notices.txt).
- **DiskInfoToolkit.dll** contains the [PCI ID](https://pci-ids.ucw.cz/) and [USB ID](http://www.linux-usb.org/usb-ids.html) lists.

The PawnIO driver itself is not included.
