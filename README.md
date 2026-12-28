<div align="center">

# AMD Ryzen PBO Studio

**Windows tuning and stability testing for AMD Ryzen 5000, 7000 and 9000 series processors**

[![Release](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Release&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Downloads&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![License](https://img.shields.io/badge/License-GPL--3.0-A42E2B)](LICENSE)

**English** · [简体中文](readme/README_zh_cn.md) · [繁體中文](readme/README_zh_tw.md) · [日本語](readme/README_ja.md) · [한국어](readme/README_ko.md) · [Deutsch](readme/README_de.md) · [Español](readme/README_es.md) · [Français](readme/README_fr.md) · [Português (Brasil)](readme/README_pt_br.md) · [Русский](readme/README_ru.md)

[Download latest release](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [User guide](https://lengmo23.github.io/RyzenPboStudio/en/) · [MCP server](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio lets you adjust Curve Optimizer (CO) per core, monitor clock speeds, temperature and power in real time, and test stability with y-cruncher. When a test reports a failing thread, the app identifies the physical core and can automatically adjust its CO and retry.

You can also inspect DDR5 SPD data and EXPO / XMP profiles, and tune memory frequency, timings and voltages on compatible motherboards.

You can also connect an AI agent such as Claude Code or Codex and let it test and tune for you. See [AI tuning over MCP](#mcp).

![PBO tuning and live monitoring](docs/images/pbo-tuning.png)

## 📦 Download

Open [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), expand **Assets** at the bottom, and choose a file by its suffix:

| Suffix | When to choose | Contents |
| --- | --- | --- |
| **`-net8contained.zip`** (recommended for beginners) | Unsure whether .NET 8 is installed, or prefer extract-and-run | App + .NET 8 runtime + y-cruncher + PawnIO installer |
| **`-lite.zip`** | [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) already installed, smaller download | App + y-cruncher + PawnIO installer (no runtime) |
| **`-update.zip` / `-net8patch-*.zip`** | **For automatic updates** | App update files only (no y-cruncher or tools) |

> [!WARNING]
> Changing PBO or memory settings can cause calculation errors, blue screens, restarts or data loss. Failed memory training can prevent booting. Save your work before testing. Before writing to BIOS, check the target values and review your motherboard’s recovery procedure.

1. **Extract the entire archive** and run `AMD Ryzen PBO Studio.exe` as administrator.
2. If prompted, approve installation of the bundled [PawnIO](https://pawnio.eu) driver. In **PBO Tuning**, check per-core frequencies, CO and power readings.
3. Before your first run, note down your current CO / CS and FMax values. Switch to **Stability Test**, optionally click **Voltage Alignment** to generate initial per-core CO values, then adjust your CO / CS settings, choose **Manual** and **All cores**, select the tests and click **Start test**.
4. Check each round in **Run Log**. Once all tests pass, find the final CO values in `profiles\final_offsets.txt`. A pass covers only the selected workloads. Try everyday applications before enabling automatic PBO application at startup.

<a id="mcp"></a>

## 🤖 AI tuning over MCP

Starting with version 4.1.0, the app supports overclocking controlled by AI over MCP. With [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP), AI agents such as Claude Code, Codex and Cursor can read sensor data, run stability tests, adjust CO / CS / PBO and fill in memory targets for you.

1. **Install**: Send this to an AI agent that can run commands on your PC, and it installs everything itself. To install by hand, download the package from [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) and follow the [installation guide](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Install RyzenPboStudio-MCP for me, following the installation guide in the repository: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **Allow access**: Turn on **Settings → MCP control** in the app, then restart the agent.
3. **Start**: Tell the agent what you want, such as “Show me the current state of my CPU”, “Overclock my CPU” or “Overclock my memory”.

MCP control is off by default and accepts connections from this PC only. Each write lowers CO or CS by at most `5`, and PBO values are capped. Voltage alignment lowers CO step by step and can go further. **Only you can write memory settings to the BIOS.** If a freeze interrupts a test started by AI, it does not resume on its own: you choose whether to continue or let AI handle it.

> [!IMPORTANT]
> **AI is not always right.** Its suggestions and conclusions are for reference only. Go by how stable your PC actually is in stress tests and everyday use. If you see errors, blue screens or restarts, go back to the last stable settings, and check every value yourself before writing memory settings to the BIOS.

## ✨ Features

### Per-core tuning and monitoring

- **PBO tuning** — Edit CO per core and adjust PPT, TDC, EDC and FMax where supported. Ryzen 9000 also offers Curve Shaper (CS) offsets across five frequency bands and three temperature ranges. Each of the CO, CS and PBO cards can be opened in its own window.
- **Single-core measurement** — Read frequency, effective frequency and Core VID on each core in turn.
- **Voltage alignment** — **Core feature.** Compare voltages at equal frequencies against a reference core in each CCD and fill suggested CO values into the editor. Results are not saved automatically; always stress-test after voltage alignment to verify CO stability.
- **HTFmax test and per-core limits** — Track the frequency ceiling as temperature rises and cap individual cores.

<table>
<tr>
<td width="50%" valign="top"><img src="docs/images/htfmax-test.png" width="390" alt="HTFmax test curve"><br><b>HTFmax test</b>: Track the frequency ceiling as temperature rises, with record-only mode and CSV export.</td>
<td width="50%" valign="top"><img src="docs/images/per-core-limit.png" width="390" alt="Per-core frequency limits"><br><b>Per-core limits</b>: Calibrate or fine-tune CPPC MaxPerf per core by CCD, with optional startup apply.</td>
</tr>
</table>

#### How voltage alignment works

Click **Voltage Align** and choose a start CO. The program then runs five steps:

1. **Set the start CO**: Every core is set to the same start CO. CS stays unchanged.
2. **Measure each core**: Single Core Boost records the frequency and voltage of each core. In each CCD, the top CPPC-ranked core that needs the least voltage at the same frequency becomes the reference core.
3. **Voltage alignment**: Voltages are compared at equal frequency. Cores more than 5 mV above the reference core get a lower CO step by step, and the CCD is measured again after each round, up to 8 rounds.
4. **Frequency alignment**: CO is lowered for the whole CCD 4 at a time, until the frequency stops rising. If FMax is reached first, it is lowered for 3 more rounds to reduce the voltage. It is then raised by 2 from the lowest value that measured correctly. All cores are measured again, and cores more than 15 MHz below the fastest one are fine-tuned. Changes that bring no gain are undone.
5. **Voltage re-alignment**: One CO step changes the voltage by a different amount on each core, so step 4 spreads the voltages again. Step 3 is repeated at the lowered CO, up to 4 rounds per CCD.

A core with a computation error returns to its last error-free CO and is not lowered further. If you stop the run, the CO at that moment is kept.

### Stress testing by core or CCD

Test all cores, a custom selection, one CCD or each CCD in turn. **Sequential** mode is recommended.

| Mode | How it runs & customization | Default plan & estimated time |
| --- | --- | --- |
| **Single test** | Pick 1 item from the 8 y-cruncher stress tests (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) or `YC018` (memory-heavy Pi 5b / 10b benchmark, always all-core), with custom rounds and duration. | `VT3` × 10 rounds, 2 min/round (~20 min); `YC018` duration depends on hardware |
| **Sequential (recommended for beginners)** | Finishes all rounds of each test in order; test list, rounds and duration per test are customizable. | `VT3` 20 rounds → `BKT` 10 rounds → `SVT` 10 rounds, 2 min/round (~80 min) |
| **Combined** | Runs all selected tests in sequence per round; test selection, total rounds and per-test duration are customizable. | `VT3 → BKT → SVT` (2 min each) × 10 rounds (~6 min/round, ~60 min total) |

Estimates cover a single test scope; actual runtime may increase if errors trigger retries. Testing CCDs in turn repeats the full sequence for each CCD.

#### Error handling and automatic CO back-off

When y-cruncher reports an error, the app maps the failing logical thread to its corresponding physical core. In automatic mode, only the affected physical core's CO is backed off by the configured step while all other cores remain unchanged, and the current round is rerun.

| Failure case | Manual mode | Automatic mode |
| --- | --- | --- |
| Failing core identified | Report the error and stop without changing settings | Back off only the affected physical cores (deduplicated, once per core per round) |
| y-cruncher crashes without identifying a core | Report the error and stop without changing settings | Back off only cores within the current test scope; cores outside remain unchanged |

Manual mode verifies the stability of existing settings; automatic mode converges per-core CO automatically. The back-off step ranges from `+1` to `+5` (default `+2`). CO is capped at `+30`, and testing stops automatically when no core can be backed off further.

### Logs and recovery

The run log shows failing threads, their physical cores and each CO adjustment. Full logs go to `logs\` and settings and progress to `profiles\`.

**If a system freeze or power loss occurs during testing, the app automatically relaunches after you sign back into Windows and resumes the interrupted stage.** By default, recovery backs off all enabled CO slots by one step; if you manually adjusted and took over CO, recovery keeps your manual values.

<table>
<tr>
<td width="50%" valign="top"><img src="docs/images/stability-test.png" width="390" alt="Stability test modes, core scope and CO options"><br><b>Stability test</b>: Choose single, sequential or combined tests, core scope, single-core measurement and voltage alignment.</td>
<td width="50%" valign="top"><img src="docs/images/logging.png" width="390" alt="Run log and test history"><br><b>Run log</b>: Records each round, failing logical threads mapped to physical cores and every automatic CO back-off.</td>
</tr>
</table>

### DDR5 memory overclocking

Inspect SPD, memory chips, JEDEC timings and EXPO / XMP profiles by slot. Fill targets from EXPO or import a profile from this app or Cat-girl memoryOC. Review frequency, timings and voltages before exporting. On desktops, filling from EXPO / XMP also sets CPU VDDIO to 1.40 V: the profile does not define it, and the motherboard default of 1.10 V can prevent booting.

**Write to BIOS** is locked by default and requires enabling Expert mode in Settings (along with motherboard `AMD_ACPI` support). Restart, let memory training finish and check the applied values. Viewing SPD and editing targets work without Expert mode.

#### PMIC high-voltage requirements

Click **ACPI DRAM high voltage** above `DRAM VDD` to check the status. **Any one** of these conditions unlocks high-voltage requests over ACPI.

1. The EXPO high-voltage flag is set (`SPD[0x347] bit 0 = 1`).
2. The memory PMIC is on the AGESA APCB allowlist.
3. In BIOS under `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`, set **both** `VDD Stepping Control` and `VDDQ Stepping Control` to `10 mV`.

> [!IMPORTANT]
> **Unlocked does not guarantee that the requested voltage took effect.** With option 3, a PMIC outside the motherboard vendor’s allowlist may still reject the request. After restarting, compare the motherboard’s `DRAM VDD` and `DRAM VDDQ` readings with the targets.
>
> The app limits writes to `1.65 V` on desktops and `1.50 V` on laptops. These are ceilings, not recommended settings. If a write fails, see the [ACPI high-voltage guide](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<table>
<tr>
<td width="33%" valign="top"><img src="docs/images/memory-oc.png" width="260" alt="DDR5 memory overclocking current and target values"><br><b>Memory OC</b>: Compare current and target frequency, timings, voltages and signaling before writing to BIOS.</td>
<td width="33%" valign="top"><img src="docs/images/spd-details.png" width="260" alt="DDR5 SPD details per slot"><br><b>SPD details</b>: Inspect memory ICs, PMIC sensors, JEDEC timings and EXPO / XMP profiles by slot.</td>
<td width="33%" valign="top"><img src="docs/images/acpi-hv.png" width="260" alt="ACPI DRAM high-voltage requirements"><br><b>ACPI high voltage</b>: Check the active voltage ceiling and which of the three unlock conditions are met.</td>
</tr>
</table>

## Compatibility

Requires **Windows 10 / 11 x64** and administrator rights. Available features depend on your CPU, motherboard and BIOS, as detected at runtime.

PM Tables for most mainstream Ryzen 5000 / 7000 / 9000 processors are supported. If power, voltage or frequency readings are missing or inaccurate on certain mobile platforms, newer models or updated AGESA versions, please share your `logs\` output along with your CPU, motherboard and BIOS version via [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) or the QQ group for adaptation. You can also attach the CSV from **Run Log → Export PM Table**.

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
