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

AMD Ryzen PBO Studio supports per-core Curve Optimizer (CO) tuning, real-time monitoring and stability testing with y-cruncher. Test reports identify affected cores and record CO adjustments. On compatible motherboards, the application also displays DDR5 module information and provides memory timing and voltage controls.

[Download and setup](#start) · [AI tuning](#mcp) · [PBO tuning](#pbo) · [Voltage alignment](#alignment) · [Stability testing](#stability) · [DDR5 memory](#ddr5)

Open **Analyze** or **Coverage** from **Analysis tools** below **Run Log** on the sidebar. Both [read-only tools](docs/curve-shaper-analyzer.zh-CN.md) (Simplified Chinese) run inside Studio and share its monitor. Equivalent CO is an estimate. A checked coverage cell indicates observed load at that frequency and temperature. The standalone companion is available in `CurveShaperAnalyzer`.

> [!IMPORTANT]
> We recently found a modified release based on this project that omitted the original author’s name. We welcome forks and encourage you to take credit for your changes. **Please keep the original author credit and copyright notices when you redistribute the software.** [Redistribution guidelines and sample credit](#attribution)

<a id="start"></a>

## 📦 Download and first launch

The **Assets** section of [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) provides two packages for initial installation. Both include AMD Ryzen PBO Studio, y-cruncher and the PawnIO installer.

- **`-net8contained.zip`** includes .NET 8 and is suitable for systems with no runtime installed or an unknown runtime version.
- **`-lite.zip`** is a smaller package for systems with the [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) already installed.

The `-update.zip` and `-net8patch-*.zip` packages contain application files only and are reserved for automatic updates.

Extract the complete archive and run `AMD Ryzen PBO Studio.exe` as administrator. If the [PawnIO](https://pawnio.eu) driver is missing, the application prompts for permission to install the bundled driver. Record the current CO, Curve Shaper (CS) and Fmax settings before tuning.

> [!WARNING]
> Changes to PBO or memory settings may cause calculation errors, system crashes, unexpected restarts or data loss. Failed memory training may prevent startup. Save all work before testing. Verify the target values and review the motherboard recovery procedure before writing to the BIOS.

<a id="mcp"></a>

## 🤖 AI-assisted tuning (MCP)

AMD Ryzen PBO Studio 4.1.0 and later support AI-assisted tuning through [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP). With access enabled, clients such as Claude Code, Codex and Cursor can read sensor data, run stability tests, adjust CO, CS and PBO parameters, and populate memory target values.

1. **Installation** — AI clients with permission to execute local commands can install the MCP server using the instruction below. For manual installation, download the package from [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) and follow the [installation guide](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Install RyzenPboStudio-MCP on this computer according to the installation guide at https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **Authorization** — Enable **Settings → MCP control** in AMD Ryzen PBO Studio, then restart the AI client.
3. **Task execution** — Specify the required operation, such as “Read the CPU sensor data”, “Run an all-core stability test” or “Populate memory targets from the EXPO profile”.

MCP control is disabled by default and accepts local connections only. Each direct AI write can lower CO or CS by up to `5` steps. PBO parameters have individual upper limits. Voltage alignment can exceed a cumulative reduction of `5` steps over multiple rounds. **Writing memory settings to the BIOS requires manual confirmation in AMD Ryzen PBO Studio.** After a system interruption, an AI-initiated test remains paused until the user resumes it or returns control to the AI client.

> [!IMPORTANT]
> **AI-generated settings and conclusions require independent verification.** Validate stability under stress tests and normal workloads. Restore the last stable configuration if errors, crashes or unexpected restarts occur. Review each memory target before writing to the BIOS.

<a id="pbo"></a>

## ✨ PBO tuning and real-time monitoring

The **PBO Tuning** page displays CPU power, current and temperature. The CCD panels list the clock speed, effective clock (**EFF**), CO and Core VID of each core. Use the same workload to compare frequency and power consumption before and after tuning.

The CO card provides per-core offsets. The PBO card controls PPT, TDC, EDC and Fmax where supported. On Ryzen 9000 processors, Curve Shaper (CS) supports offsets across five frequency bands and three temperature ranges. Each card can open in a separate window. Select **Apply** on the corresponding card to apply changes.

On single- and dual-CCD Ryzen 5000 Vermeer processors, **≈** marks an EDC estimate based on [core activity](https://github.com/intelfx/ryzen_monitor/blob/master/src/metrics.c). The monitor averages C0 across enabled physical cores. If C0 is unavailable, it divides [AVG_CORE_COUNT](https://github.com/brauliobo/zensmu/blob/main/crates/zensmu-core/src/ops/pm_table/mod.rs) by the enabled physical core count. It multiplies raw EDC by this fraction and uses TDC as a lower bound. Hover over EDC to see the raw reading. If neither activity source is usable, the monitor shows the raw reading without ≈. The estimate cannot establish peak current. MCP flags estimates and returns the raw reading alongside them. Test statistics track the estimated and raw maxima separately. PBO limits are unchanged.

*Screenshots contain simulated readings and example settings. Select an image for the full-resolution view.*

[![PBO tuning and live monitoring](docs/images/en/pbo-tuning.png)](docs/images/en/pbo-tuning.png)

<details>
<summary>HTFmax test and frequency limit curve</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/) (High-Temperature Fmax) is the maximum boost frequency permitted at elevated temperatures on certain Ryzen processors. This limit can decrease as CPU temperature rises. The test estimates the onset temperature from the point at which **Freq Limit** remains below **Fmax**, approximately 64 °C in the simulated example.

Select **Freq Limit** to open **HTFmax Test**. **Start test** increases CPU load progressively and records the frequency limit as a function of temperature. **Watch only** records the existing workload without adding load. Both modes support CSV export.

[![HTFmax test curve](docs/images/en/htfmax-test.png)](docs/images/en/htfmax-test.png)

</details>

<details>
<summary>Per-core frequency limits and CCD calibration</summary>

**Per-Core Limit**, next to the CCD name, provides target frequency calibration for the selected CCD and individual CPPC MaxPerf adjustments. **Apply limit at startup** restores saved limits at Windows sign-in.

[![Per-core frequency limits](docs/images/en/per-core-limit.png)](docs/images/en/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ Single-core measurement and voltage alignment

The **Voltage Align** tab on the right side of **Stability Test** provides two operations.

- **Single Core Boost** measures clock speed, effective clock and Core VID on each core without changing the current CO settings.
- **Voltage Align** adjusts CO to reduce voltage differences at equal frequency within each CCD. The application writes CO to the CPU throughout the procedure, starting at the specified value. The editor displays the final values without saving them automatically. **Verify stability before saving the profile.**

[![Single Core Boost and Voltage Align buttons on the Voltage Align tab of Stability Test](docs/images/en/alignment-entry.png)](docs/images/en/alignment-entry.png)

### Automatic CO adjustment procedure

1. **Initialization** — All cores receive the specified starting CO. CS settings remain unchanged. If the starting CO is negative, a default voltage measurement at CO 0 runs first and provides the data for comparison.
2. **Reference core selection** — The application measures each core’s frequency and voltage. Each CCD uses a reference core selected for its high CPPC rank and low voltage at a common frequency.
3. **Voltage alignment** — For each core more than `5 mV` above the reference at equal frequency, the application progressively reduces CO and retests the CCD after each round, up to 8 rounds.
4. **Frequency alignment** — CO decreases by 4 steps per round on each CCD until frequency stops increasing. If the CCD reaches Fmax first, the search continues for 3 additional rounds. The application then raises CO by 2 steps from the lowest error-free setting and retests all cores. Cores more than `15 MHz` below the fastest core on the CCD receive individual adjustments. Adjustments that provide no frequency gain are reverted.
5. **Voltage realignment** — The application repeats step 3 at the revised CO settings for up to 4 rounds per CCD.

A calculation error restores the affected core’s last error-free CO and prevents further reductions on that core. Cancelling the procedure retains the CO settings in effect at cancellation.

<details>
<summary>Voltage alignment chart and per-core results</summary>

After alignment, **Chart** displays the results by CCD. The left plot compares default (CO 0) and final single-core frequencies. The green band on the right represents the `±5 mV` target range relative to the reference core. In this example, C00 is the reference and six of the other seven cores meet the target. A calculation error stopped further CO reductions on C05.

[![Voltage alignment by CCD with a ±5 mV target band and per-core CO values, using sample data](docs/images/en/voltage-alignment.png)](docs/images/en/voltage-alignment.png)

**Result table** lists the default and final frequency, voltage and voltage deviation at equal frequency, together with the final CO for each core. Single-core measurements and cancelled alignment runs preserve the most recent completed chart from the current session.

[![Per-core measurements before and after voltage alignment, with final CO and status](docs/images/en/alignment-table.png)](docs/images/en/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 Stability testing and per-core statistics

The **Stability Test** page provides two CO adjustment modes.

- **Manual** validates the current settings. An error stops the test and leaves CO unchanged.
- **Auto** increases CO on the affected cores by the configured backoff step and repeats the test.

For initial validation, select **Sequential** and **All cores**, then select **Start**. Other test scopes include a custom set of physical cores, a single CCD or each CCD in sequence.

**Core stats** distinguishes errors attributed to a core from group backoffs. Selecting a row displays the test, round, time and CO values for each adjustment. In this example, C05 recorded **four core errors** and **one group backoff**. Five adjustments of `+2` increased CO from `−26` to `−16`. Group backoffs do not count as core errors. The cumulative total excludes unconfirmed changes marked `?`.

[![Core stats and the CO history of C05 during a stability test](docs/images/en/stability-test.png)](docs/images/en/stability-test.png)

<details>
<summary>Run log and CO backoff history</summary>

Timestamps in **Core stats** identify the corresponding entries in **Run Log**. In the VT3 example below, y-cruncher reported an error on logical thread 10. This thread maps to physical core 05 on the processor shown. The application increased its CO from `−26` to `−24`.

[![Run log and test history](docs/images/en/logging.png)](docs/images/en/logging.png)

</details>

<details>
<summary>Test plans and estimated durations</summary>

| Test mode | Execution and configuration | Default plan and duration |
| --- | --- | --- |
| **Single** | One test with a configurable round count and duration | `VT3` for 10 rounds of 2 minutes each, approximately 20 minutes |
| **Sequential** | All rounds of each test run before the next test starts. The test order, round counts and durations are configurable. | `VT3` × 20 → `BKT` × 10 → `SVT` × 10 at 2 minutes per round, approximately 80 minutes |
| **Combined** | Each round includes all selected tests. The round count and duration per test are configurable. | `VT3 → BKT → SVT` at 2 minutes each, 6 minutes per round, approximately 60 minutes for 10 rounds |

Supported y-cruncher stress tests include `BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63` and `VT3`. Single mode also supports `YC018`, a memory-intensive Pi 5b / 10b benchmark that uses all cores. Its duration depends on the hardware configuration.

Duration estimates cover one test scope. Retesting after errors increases the total duration. Testing each CCD in sequence repeats the complete plan for each CCD.

</details>

<details>
<summary>Automatic CO backoff rules and scope</summary>

The application maps logical threads reported by y-cruncher to physical cores. Multiple thread errors on the same core trigger a single backoff per round. The default step is `+2`, configurable from `+1` to `+5`. Testing stops if a failing core has reached `+30` or if no core in the current scope can accept a further increase.

| Failure case | Manual mode | Automatic mode |
| --- | --- | --- |
| Failing core identified | Report the error and stop without changing settings | Increase CO only on the affected physical cores |
| y-cruncher crashes without identifying a core | Report the error and stop without changing settings | Increase CO only on cores in the current test scope |

</details>

### Test results and recovery

After all rounds pass, the application records the test scope and final CO values in `profiles\final_offsets.txt`. Results apply only to the selected workloads. Validate stability in normal use before saving a profile and enabling **Apply PBO at startup**. Full logs are stored in `logs\`. Configuration files and test progress are stored in `profiles\`.

Following a system freeze or power loss, testing can resume at the interrupted stage after Windows sign-in. Recovery normally increases CO by one step on **all enabled cores**. A manual CO override applied while the test was stopped takes precedence. AI-initiated tests require user confirmation before resuming.

<a id="ddr5"></a>

## 💾 DDR5 memory overclocking

**Memory OC** displays the **Current** and **Target** values for memory frequency, timings, voltages and signal settings. A dash in the target column indicates a read-only parameter. In this example, tREFI has a current value of `65535`.

[![DDR5 memory overclocking current and target values](docs/images/en/memory-oc.png)](docs/images/en/memory-oc.png)

<details>
<summary>SPD details and memory profiles</summary>

**SPD Details** lists memory ICs, PMIC readings, JEDEC timings and EXPO / XMP profiles by slot. Viewing SPD data and editing target values do not require Expert mode.

[![DDR5 SPD details per slot](docs/images/en/spd-details.png)](docs/images/en/spd-details.png)

</details>

Memory targets can be loaded from EXPO / XMP or imported from an AMD Ryzen PBO Studio or Cat-girl memoryOC profile. Profiles can be exported after review. EXPO / XMP profiles omit CPU VDDIO. On desktop systems, loading an EXPO / XMP profile sets the CPU VDDIO target to `1.40 V`. The `1.10 V` default on some motherboards may prevent startup.

<details>
<summary>ACPI DRAM voltage limits and high-voltage requirements</summary>

Select **ACPI DRAM High Voltage** above **DRAM VDD** to review the voltage ceiling and the status of each condition. Any one of the following conditions enables high-voltage requests over ACPI.

1. The EXPO high-voltage flag is set (`SPD[0x347] bit 0 = 1`).
2. The memory PMIC is on the AGESA APCB allowlist.
3. In the BIOS menu `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`, **both** `VDD Stepping Control` and `VDDQ Stepping Control` are set to `10 mV`.

[![ACPI DRAM high-voltage requirements](docs/images/en/acpi-hv.png)](docs/images/en/acpi-hv.png)

> [!IMPORTANT]
> **Unlocked indicates that high-voltage requests are permitted.** Under condition 3, a PMIC outside the motherboard vendor’s allowlist may still reject the request. After restarting, verify the motherboard’s `DRAM VDD` and `DRAM VDDQ` readings against the requested values.
>
> The software limits writes to `1.65 V` on desktops and `1.50 V` on laptops. These limits do not constitute voltage recommendations. For write failures, refer to the [ACPI high-voltage guide](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

</details>

**Write to BIOS** requires motherboard support for `AMD_ACPI` and **Expert mode** enabled in **Settings**. Verify all target values before confirming the write. Restart the system and allow memory training to complete before checking the applied values.

## ✅ Compatibility

AMD Ryzen PBO Studio requires **Windows 10 / 11 x64** and administrator privileges. Feature availability depends on the detected CPU, motherboard and BIOS.

The application supports PM Tables for most Ryzen 5000, 7000 and 9000 series processors. Some mobile platforms, newer processors or recent AGESA revisions may report missing or inaccurate power, voltage or frequency readings. Reports submitted through [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) or the QQ group should include the CPU model, motherboard model, BIOS version, relevant files from `logs\` and, if available, the CSV generated by **Run Log → Export PM Table**.

| Feature | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| Per-core CO, PPT / TDC / EDC | Yes | Yes | Yes |
| Change Fmax | — | Yes | Yes |
| Curve Shaper | — | — | Yes |
| CPPC core ranking | Enable CPPC in BIOS | Yes | Yes |

<a id="qq-group"></a>

## 💬 Community and feedback

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

[GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) accepts bug reports and feature requests. The [QQ group](https://qm.qq.com/q/H6Pdg4hcS6) provides a forum for technical discussions and stability test results. The group is also searchable in QQ by number **1132124359**.

### Bug reports and diagnostic information

Use the [bug report form](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml) to provide available information relevant to the failure. Mark any unverified values as “Unknown”.

- **System environment** — Application and Windows versions, CPU model and stepping, motherboard model, BIOS and AGESA versions.
- **Current settings** — CO, CS, Fmax, PPT, TDC, EDC, Scalar, BCLK and relevant memory parameters at the time of the failure.
- **Issue description** — Steps to reproduce, expected and actual results, date and time of occurrence, and frequency of recurrence.
- **Diagnostic files** — Relevant screenshots, the complete log for the affected run or test, original error messages and exception stack traces.
- **Monitoring and compatibility issues** — Include the CSV generated by **Run Log → Export PM Table** if available.
- **Stability test issues** — Include the test plan, selected cores or CCDs, per-core statistics and CO backoff history.

**AI-assisted reports** — AI assistants should collect the available diagnostics relevant to the failure, preserve original error messages and their context, and document each troubleshooting step and its outcome. Clearly distinguish observations from suspected causes.

Review the report and attachments before upload. Remove personal information, device serial numbers, account names and other sensitive data. **AI assistants must present the draft and proposed attachments to the user and obtain approval before uploading files or submitting an issue.**

## 🔧 Source build

<details>
<summary>.NET 8 SDK build command</summary>

Run the following command in PowerShell from the repository root.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

The build output in `publish\` requires the .NET 8 Desktop Runtime. The build script copies `y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe` and `dram-presets\` from the repository root when available. Missing items are skipped. The release packages include the complete set of tools.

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

The chart tracks the cumulative number of GitHub stars for [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio).

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Star history" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 License

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Released under [GPL-3.0](LICENSE) without warranty. Third-party components retain their own licenses. See [third-party notices](THIRD-PARTY-NOTICES.txt).

Keep the existing license and warranty notices and include a copy of GPL-3.0. Distribute modified versions under GPL-3.0 and prominently state that you changed the software and when. If you offer binaries for download, include a link on the same page so users can obtain the complete corresponding source for that release at no extra charge.

Here’s one way to credit the project in the About dialog or release notes.

> This software is based on [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio) by [@lengmo23](https://github.com/lengmo23) (冷漠OC).
