<div align="center">

# AMD Ryzen PBO Studio

**Windows tuning and stability testing for AMD Ryzen 5000, 7000 and 9000 series processors**

[![Release](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Release&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Downloads&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![License](https://img.shields.io/badge/License-GPL--3.0-A42E2B)](LICENSE)

**English** · [简体中文](readme/README_zh_cn.md) · [繁體中文](readme/README_zh_tw.md) · [日本語](readme/README_ja.md) · [한국어](readme/README_ko.md) · [Deutsch](readme/README_de.md) · [Español](readme/README_es.md) · [Français](readme/README_fr.md) · [Português (Brasil)](readme/README_pt_br.md) · [Русский](readme/README_ru.md)

[Download latest release](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [User guide](https://lengmo23.github.io/RyzenPboStudio/en/)

</div>

AMD Ryzen PBO Studio lets you adjust Curve Optimizer (CO) per core, monitor clock speeds, temperature and power in real time, and test stability with y-cruncher. When a test reports a failing thread, the app identifies the physical core and can automatically adjust its CO and retry.

You can also inspect DDR5 SPD data and EXPO / XMP profiles, and tune memory frequency, timings and voltages on compatible motherboards.

![PBO tuning and live monitoring](docs/images/pbo-tuning.png)

## 📦 Download and first run

Open [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) and choose a file under **Assets** by its suffix. Both packages include y-cruncher and the PawnIO installer.

| Your system | Package |
| --- | --- |
| Unsure whether .NET 8 is installed, or prefer a standalone package | **`-net8contained.zip`** includes the runtime |
| [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) installed | **`-lite.zip`** smaller download |

The app uses `update` and `net8patch` for automatic updates.

> [!WARNING]
> Changing PBO or memory settings can cause calculation errors, blue screens, restarts or data loss. Failed memory training can prevent booting. Save your work before testing. Before writing to BIOS, check the target values and review your motherboard’s recovery procedure.

1. **Extract the entire archive** to a writable folder, keeping `tools` and `lang`. Run `AMD Ryzen PBO Studio.exe` as administrator.
2. If prompted, approve installation of the bundled [PawnIO](https://pawnio.eu) driver. In **PBO Tuning**, check per-core frequencies, CO and power readings.
3. Keep your current settings for the first run. In **Stability Test**, choose **Manual** and **All cores**, select the tests and click **Start test**.
4. Check each round in **Run Log**. Once all tests pass, find the final CO values in `profiles\final_offsets.txt`. A pass covers only the selected workloads. Try everyday applications before enabling automatic PBO application at startup.

## ✨ Features

### Per-core tuning and monitoring

- **PBO tuning** — Edit CO per core and adjust PPT, TDC, EDC and FMax where supported. Ryzen 9000 also offers Curve Shaper (CS) offsets across five frequency bands and three temperature ranges.
- **Single-core measurement** — Read frequency, effective frequency, VID and Core VID on each core in turn without changing settings.
- **Voltage alignment** — Compare voltages at equal frequencies against a reference core in each CCD. The editor fills in suggested CO values. Stress-test them before saving manually.
- **HTFmax test and per-core limits** — Track the frequency ceiling as temperature rises and cap individual cores.

<details>
<summary>HTFmax test and per-core limits</summary>

![HTFmax](docs/images/htfmax-test.png)
![HTFmax test and per-core limits](docs/images/per-core-limit.png)

</details>

### Stress testing by core or CCD

Test all cores, a custom selection, one CCD or each CCD in turn. For your first run, use the default **Sequential** settings.

| Mode | How it runs | Default duration |
| --- | --- | --- |
| **Single test** | Select one or more tests and set the round count and duration. | 2 minutes per test per round |
| **Sequential (recommended for beginners)** | Finish 20 rounds of VT3, then 10 of BKT and 10 of SVT. | 2 minutes per round, about 80 minutes total |
| **Combined** | Run VT3 → BKT → SVT in each of 10 rounds. | 2 minutes per test, about 6 minutes per round and 60 minutes total |

Estimates cover one test scope and exclude switching time and retries. Testing CCDs in turn repeats the full sequence for each CCD.

#### Which cores change after a stress test fails?

Suppose you set Curve Optimizer (CO) to `-20` on every core. In round 8, y-cruncher reports an error. The app maps the failing logical thread to its physical core. If only core 3 failed, automatic mode moves it to `-18` with the default step, leaves the others at `-20` and reruns the entire round.

| Result | Manual mode | Automatic mode |
| --- | --- | --- |
| Failing cores identified | Report the error and stop without changing settings | Back off CO once per affected physical core |
| y-cruncher crashes without identifying a core | Report the error and stop without changing settings | Back off CO only on cores in the current test scope |

**Choose manual mode to verify your current settings.** Automatic mode adjusts CO and retries. The step ranges from `+1` to `+5` (default `+2`). Testing stops when no further adjustment is possible within the `+30` limit.

![Which cores change after a stress test fails?](docs/images/stability-test.png)

### Logs and recovery

The run log shows failing threads, their physical cores and each CO adjustment. Full logs go to `logs\` and settings and progress to `profiles\`.

**After a system freeze or power loss**, sign back into Windows to resume the interrupted stage. Recovery backs off all enabled CO slots by one step unless you took manual control while idle, in which case it keeps your values.

<details>
<summary>Logs and recovery</summary>

![Logs and recovery](docs/images/logging.png)

</details>

### DDR5 memory overclocking

Inspect SPD, memory chips, JEDEC timings and EXPO / XMP profiles by slot. Fill targets from EXPO or import a profile from this app or Cat-girl memoryOC. Review frequency, timings and voltages before exporting.

![DDR5 memory overclocking](docs/images/memory-oc.png)

**Write to BIOS** requires motherboard support for `AMD_ACPI` and Expert mode in Settings. Restart, let memory training finish and check the applied values. Viewing SPD and editing targets work without Expert mode.

#### PMIC high-voltage requirements

Click **ACPI DRAM high voltage** above `DRAM VDD` to check the status. **Any one** of these conditions unlocks high-voltage requests over ACPI.

1. The EXPO high-voltage flag is set (`SPD[0x347] bit 0 = 1`).
2. The memory PMIC is on the AGESA APCB allowlist.
3. In BIOS under `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`, set **both** `VDD Stepping Control` and `VDDQ Stepping Control` to `10 mV`.

> [!IMPORTANT]
> **Unlocked does not guarantee that the requested voltage took effect.** With option 3, a PMIC outside the motherboard vendor’s allowlist may still reject the request. After restarting, compare the motherboard’s `DRAM VDD` and `DRAM VDDQ` readings with the targets.
>
> The app limits writes to `1.65 V` on desktops and `1.50 V` on laptops. These are ceilings, not recommended settings. If a write fails, see the [ACPI high-voltage guide](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<details>
<summary>SPD · PMIC high-voltage requirements</summary>

![DDR5 SPD](docs/images/spd-details.png)
![PMIC high-voltage requirements](docs/images/acpi-hv.png)

</details>

## Compatibility

Requires **Windows 10 / 11 x64**, administrator rights and a working PawnIO driver. The app detects available features based on your CPU, motherboard and BIOS.

| Feature | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| Per-core CO, PPT / TDC / EDC | Yes | Yes | Yes |
| Change FMax | — | Yes | Yes |
| Curve Shaper | — | — | Yes |
| CPPC core ranking | Enable CPPC in BIOS | Yes | Yes |

<a id="qq-group"></a>

## 💬 Community and feedback

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

Report bugs and request features on [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues). For questions, tuning tips and stress-test results, join [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) or search for the group number in QQ.

Include the app version, CPU, motherboard, BIOS version and steps to reproduce. Redact personal information from screenshots and logs.

## 🔧 Build from source

<details>
<summary>.NET 8 SDK · PowerShell</summary>

Run this in PowerShell from the repository root.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

The output in `publish\` requires .NET 8 Desktop Runtime. The build copies these items from the repository root when present and skips missing ones — `y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`. Download a release for the complete tool bundle.

</details>

## 🙏 Authors and acknowledgments

Developed by [@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)). Memory overclocking co-developed with [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC).

### Third-party components

| Project | Role |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Ryzen SMU access and parameter reads/writes |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | SMU command and PM Table layout reference |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | Supplies `inpoutx64.dll` |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | Stress-test engine © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | Kernel driver for hardware access |

## ⭐ Star history

If AMD Ryzen PBO Studio saves you tuning time, star it on [GitHub](https://github.com/lengmo23/RyzenPboStudio) to help other Ryzen users find it.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Star history" width="100%">
  </picture>
</a>

## 📄 License

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Released under [GPL-3.0](LICENSE) without warranty. Third-party components retain their own licenses. See [third-party notices](THIRD-PARTY-NOTICES.txt).
