<div align="center">

# AMD Ryzen PBO Studio

**面向 AMD Ryzen 5000、7000 和 9000 系列的 Windows 调参与稳定性测试工具**

[![最新版本](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![下载量](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%E4%B8%8B%E8%BD%BD%E9%87%8F&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![许可证](https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · **简体中文** · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[下载最新版](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [使用指南](https://lengmo23.github.io/RyzenPboStudio/) · [MCP 服务](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio 支持逐核设置 Curve Optimizer（CO），实时监测 CPU 运行状态，并通过 y-cruncher 验证稳定性。测试报告记录报错核心及其 CO 回退历史。在兼容主板上，软件还支持读取 DDR5 内存信息，调整内存频率、时序和电压。

[下载与启动](#start) · [AI 调参](#mcp) · [PBO 调参](#pbo) · [电压对齐](#alignment) · [稳定性测试](#stability) · [DDR5 内存](#ddr5)

在主窗口左侧「运行日志」下方的 **分析插件** 区域，可以直接打开[曲线分析和压测覆盖](../docs/curve-shaper-analyzer.zh-CN.md)。两者共用 Studio 的监控数据，无需单独运行分析器或开启 MCP。等效 CO 为模型估算值，压测覆盖显示实际采到的温度与频率组合。

> [!IMPORTANT]
> 近期我们发现，有人基于本项目源码发布了修改版，但未注明原作者。我们欢迎二次开发，也欢迎你为自己的改动署名。**发布修改版时，请保留原作者署名和版权声明。** [再发布说明与署名示例](#attribution)

<a id="start"></a>

## 📦 下载与首次启动

首次安装请从 [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) 的 **Assets** 列表中选择发行包。两种发行包均包含主程序、y-cruncher 和 PawnIO 安装程序。

- **`-net8contained.zip`** 内置 .NET 8，适用于未安装运行时或运行时版本不确定的系统。
- **`-lite.zip`** 不含运行时，适用于已安装 [.NET 8 桌面运行时（x64）](https://dotnet.microsoft.com/download/dotnet/8.0) 的系统。

`-update.zip` 和 `-net8patch-*.zip` 仅供程序自动更新使用，不含测试工具。

完整解压发行包后，以管理员身份运行 `AMD Ryzen PBO Studio.exe`。如系统缺少 [PawnIO](https://pawnio.eu) 驱动，可根据提示安装随附版本。首次调参前，建议记录当前 CO、Curve Shaper（CS）和 Fmax 设置。

> [!WARNING]
> 调整 PBO 或内存参数可能导致计算错误、蓝屏、异常重启或数据丢失。内存训练失败可能导致系统无法启动。测试前请保存工作进度。写入 BIOS 前，请核对各项目标值并确认主板的恢复方法。

<a id="mcp"></a>

## 🤖 AI 调参（MCP）

自 4.1.0 版起，AMD Ryzen PBO Studio 可通过 [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP) 接入 Claude Code、Codex、Cursor 等 AI 助手。授权后，AI 助手可读取监控数据、执行稳定性测试、调整 CO、CS 和 PBO 参数，并填写内存目标值。

1. **服务安装**　具备本机命令执行权限的 AI 助手可按以下指令安装 MCP 服务。手动安装请从 [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) 下载安装包，并参阅[中文安装说明](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/zh-CN/installation.md)。

   ```text
   请按照 https://github.com/lengmo23/RyzenPboStudio-MCP 中的安装说明，在本机安装 RyzenPboStudio-MCP。
   ```

2. **访问授权**　在「设置」中开启「MCP 控制」，然后重启 AI 助手。
3. **任务执行**　向 AI 助手提交具体任务，例如「读取 CPU 监控数据」「执行全核稳定性测试」或「根据 EXPO 档位填写内存目标值」。

「MCP 控制」默认关闭，仅接受本机连接。AI 直接写入 CO 或 CS 时，单次下调幅度不超过 `5` 档。PBO 各项参数设有写入上限。电压对齐分多轮调整 CO，累计下调幅度可能超过 `5` 档。**内存参数须由用户在软件中确认并写入 BIOS。** AI 发起的测试因系统异常中断后，须由用户选择续跑或交由 AI 处理。

> [!IMPORTANT]
> **AI 提供的参数与分析结果仅供参考。** 稳定性须通过压力测试和实际应用验证。如出现计算错误、蓝屏或异常重启，请恢复至最近一次验证稳定的配置。写入 BIOS 前，请逐项核对内存目标值。

<a id="pbo"></a>

## ✨ PBO 调参与实时监控

「PBO 调参」页集中显示 CPU 功耗、电流和温度，并按 CCD 列出各核心的频率、有效频率（EFF）、CO 和 Core VID。建议在相同负载下比较调参前后的频率与功耗。

CO 卡片支持逐核设置偏移值。PBO 卡片支持调整 PPT、TDC、EDC 和 Fmax。Ryzen 9000 系列还支持通过 Curve Shaper（CS）分别设置 5 个频率档与 3 个温度档的偏移值。各卡片均可在独立窗口中显示，修改后通过对应的「应用」按钮提交参数。可用选项取决于处理器型号与固件版本。

锐龙 5000 单 CCD 和双 CCD 的 Vermeer 机型上，**≈** 表示按[核心活跃度](https://github.com/intelfx/ryzen_monitor/blob/master/src/metrics.c)估算的 EDC。程序优先计算启用物理核心的平均 C0 占比，无法取得时改用[平均活跃核心数（AVG_CORE_COUNT）](https://github.com/brauliobo/zensmu/blob/main/crates/zensmu-core/src/ops/pm_table/mod.rs)除以启用物理核心数。将原始 EDC 乘以该占比，再与 TDC 取较大值。悬停可查看原始读数。两种活跃度数据都不可用时，直接显示原始读数，不标「≈」。估算仅供观察负载变化，不能用来判断实际峰值电流。MCP 会标明估算值并同时返回原始读数。测试统计分别记录估算值和原始值的最大值。PBO 上限不变。

*界面截图采用模拟数据，所示参数仅供演示。点击图片可查看原图。*

[![PBO 调参与实时监控](../docs/images/pbo-tuning.png)](../docs/images/pbo-tuning.png)

<details>
<summary>HTFmax 测试与频率上限曲线</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/)（High-Temperature Fmax）指部分锐龙处理器在较高温度下允许的最高加速频率。随着 CPU 温度升高，该上限可能逐步下降。下图中，当前频率上限（**Freq Limit**）自约 64 °C 起持续低于设定上限（**Fmax**）。程序据此估算 HTFmax 的介入温度。

点击顶部的 **Freq Limit** 可打开「HTFmax 测试」窗口。「开始测试」按计划逐步增加负载，并记录 CPU 温度与频率上限的变化。「仅记录」采集现有负载下的数据，不额外施加负载。两种模式均支持导出 CSV 文件。

[![温度与频率上限曲线](../docs/images/htfmax-test.png)](../docs/images/htfmax-test.png)

</details>

<details>
<summary>逐核限频与 CCD 频率校准</summary>

点击 CCD 名称旁的「逐核限频」，可按目标频率校准该 CCD，也可单独调整各核心的 CPPC MaxPerf。启用「开机自启限频」后，程序将在登录 Windows 时自动应用已保存的限频设置。

[![逐核限频设置](../docs/images/per-core-limit.png)](../docs/images/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ 单核测量与电压对齐

「稳定性测试」页右侧的「电压对齐」页签提供两种操作。

- **单核测量**　逐核测量频率、有效频率和 Core VID，测量期间保持当前 CO 不变。
- **电压对齐**　从指定的初始 CO 开始逐核调整，缩小同一 CCD 内各核心在相同频率下的电压差。调整期间，程序直接向 CPU 写入 CO。最终结果填入编辑器，不自动保存。**保存配置前须完成稳定性验证。**

[![「稳定性测试」页右侧的「电压对齐」页签，显示「单核测量」和「电压对齐」按钮](../docs/images/alignment-entry.png)](../docs/images/alignment-entry.png)

### CO 自动调整流程

1. **初始值设置**　所有核心统一采用指定的初始 CO，CS 保持不变。初始 CO 为负值时，先在 CO 0 下进行默认电压测量，作为对齐前的对比数据。
2. **基准核选取**　逐核测量频率和电压。在每个 CCD 内，优先选取 CPPC 排名最高且同频电压较低的核心作为基准核。
3. **电压对齐**　计算各核心相对基准核的同频电压偏差。偏差超过 `+5 mV` 时，逐步下调对应核心的 CO。每轮调整后复测该 CCD，最多执行 8 轮。
4. **频率对齐**　以 CCD 为单位，每轮下调 4 档 CO，直至频率不再提升。若提前达到 Fmax，则继续下调 3 轮。随后从测量正常的最低 CO 上调 2 档，复测全部核心。若某核心与该 CCD 最快核心的频率差超过 `15 MHz`，则单独微调该核心。若频率未提升，则撤销微调。
5. **电压复调**　基于频率对齐后的 CO，按第 3 步重新校正同频电压差，每个 CCD 最多执行 4 轮。

发生计算错误时，程序将报错核心的 CO 恢复至最近一次测量正常的值，此后不再下调该核心的 CO。手动中止对齐将保留当前 CO。

<details>
<summary>电压对齐图表与逐核结果表格</summary>

对齐完成后，可通过「图表」按 CCD 查看结果。左图对比默认（CO 0）与最终的单核频率，右图的绿色区域表示相对基准核的 `±5 mV` 目标范围。示例中，C00 为基准核，其余 7 个核心中有 6 个的电压偏差处于目标范围内。C05 因计算错误停止下调 CO。

[![电压对齐独立窗口，按 CCD 展示频率变化、±5 mV 目标范围和最终 CO，使用示例数据](../docs/images/voltage-alignment.png)](../docs/images/voltage-alignment.png)

「结果表格」列出各核心调整前后的频率、电压、同频电压偏差及最终 CO。程序保留本次启动后最近一次完成的对齐图表。执行单核测量或取消新一轮对齐均不会覆盖该图表。

[![结果表格按核心列出对齐前后的频率、电压与偏差，以及最终 CO 和状态](../docs/images/alignment-table.png)](../docs/images/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 稳定性测试与核心统计

「稳定性测试」支持以下两种 CO 调整模式。

- **手动模式**　用于验证现有参数。检测到错误时，程序报告错误并停止测试，保留当前 CO。
- **自动模式**　用于逐核调整 CO。检测到错误时，程序按设定步长回退受影响核心的 CO，并重新执行测试。

首次验证建议选择「顺序测试」和「全部核心」，然后点击「开始测试」。测试范围支持自定义物理核心、指定单个 CCD 或逐 CCD 测试。

「核心统计」分别列出本核报错次数和随组回退次数。选择核心后，可查看每次回退的测试项目、轮次、时间及调整前后的 CO。示例中，C05 本核报错 **4 次**，随组回退 **1 次**，每次回退 `+2`，CO 由 `−26` 调整至 `−16`。随组回退不计入本核报错次数。标记为 `?` 的写入尚未确认，不计入累计回退。

[![稳定性测试中的核心统计和 C05 的 CO 回退轨迹](../docs/images/stability-test.png)](../docs/images/stability-test.png)

<details>
<summary>运行日志与 CO 回退记录</summary>

按「核心统计」中的时间可在「运行日志」中定位对应的报错及回退记录。下图所示的 VT3 测试中，y-cruncher 报告逻辑线程 10 出错。该线程在示例处理器上对应物理核心 05，其 CO 由 `−26` 回退至 `−24`。

[![运行日志及测试记录](../docs/images/logging.png)](../docs/images/logging.png)

</details>

<details>
<summary>测试计划与预计耗时</summary>

| 测试方式 | 执行规则 | 默认计划与预计耗时 |
| --- | --- | --- |
| **单项测试** | 执行单个测试项目，可设置轮数及每轮时长 | `VT3` 共 10 轮，每轮 2 分钟，约 20 分钟 |
| **顺序测试** | 完成当前项目的全部轮次后执行下一项，可设置项目顺序、轮数及每轮时长 | `VT3` 20 轮 → `BKT` 10 轮 → `SVT` 10 轮，每轮 2 分钟，约 80 分钟 |
| **组合测试** | 每轮依次执行所有选定项目，可设置总轮数及单项时长 | `VT3 → BKT → SVT` 每项 2 分钟，每轮 6 分钟，10 轮约 60 分钟 |

支持的 y-cruncher 压力测试项目包括 `BKT`、`BBP`、`SFTv4`、`SNT`、`SVT`、`FFTv4`、`N63` 和 `VT3`。单项测试另支持侧重内存性能的 `YC018` 基准测试（Pi 5b / 10b）。该项目固定使用全部核心，耗时取决于硬件配置。

预计耗时按单个测试范围计算，报错后的复测会增加实际耗时。逐 CCD 测试对每个 CCD 分别执行完整计划。

</details>

<details>
<summary>CO 自动回退规则与适用范围</summary>

程序将 y-cruncher 报告的出错逻辑线程映射至物理核心。同一轮中，若多个报错线程属于同一物理核心，该核心的 CO 仅回退一次。默认回退步长为 `+2`，可设范围为 `+1` 至 `+5`。报错核心的 CO 已达 `+30`，或当前测试范围内所有核心均无回退空间时，程序停止测试。

| 异常情况                      | 手动模式               | 自动模式                                           |
| ----------------------------- | ---------------------- | -------------------------------------------------- |
| 已定位报错核心 | 报告错误并停止测试，保留原参数 | 仅回退报错物理核心的 CO |
| y-cruncher 崩溃且无法定位报错核心 | 报告错误并停止测试，保留原参数 | 仅回退当前测试范围内各核心的 CO |

</details>

### 测试结果与中断续跑

全部轮次通过后，程序将测试范围和最终 CO 写入 `profiles\final_offsets.txt`。测试结果仅适用于本次所选负载。建议结合日常应用进一步验证稳定性，再保存配置并按需启用「开机自动应用PBO」。`logs\` 保存完整日志，`profiles\` 保存配置和测试进度。

测试因系统崩溃或断电中断后，可在重新登录 Windows 时从中断阶段继续执行。恢复时，程序默认将**全部启用核心**的 CO 回退一档。若用户已在测试停止后手动应用并接管 CO，续跑时保留该组手动值。由 AI 发起的测试须经用户确认后方可继续。

<a id="ddr5"></a>

## 💾 DDR5 内存超频

「内存超频」页并列显示内存频率、时序、电压和信号参数的「当前」值与「目标」值。目标栏显示 `—` 表示该参数只读。下图中，tREFI 的当前值为 `65535`。

[![内存超频页面中的当前值与目标值](../docs/images/memory-oc.png)](../docs/images/memory-oc.png)

<details>
<summary>SPD 详情与内存配置档位</summary>

「SPD 详情」按插槽列出内存颗粒、PMIC 供电与温度、JEDEC 基础时序及 EXPO / XMP 档位。查看 SPD 和编辑目标值均无需开启专家模式。

[![按插槽查看 DDR5 SPD 详情](../docs/images/spd-details.png)](../docs/images/spd-details.png)

</details>

内存目标值可从 EXPO / XMP 档位载入，也支持导入本程序或 Cat-girl memoryOC 的配置文件。核对参数后可导出配置。EXPO / XMP 档位不包含 CPU VDDIO。台式机载入档位时，程序将该项的目标值设为 `1.40 V`。部分主板沿用默认的 `1.10 V` 可能导致系统无法启动。

<details>
<summary>ACPI 内存高压上限与解锁条件</summary>

点击 `DRAM VDD` 上方的「ACPI 内存高压」可查看电压上限及各项条件的检测结果。满足以下任一条件即可解锁 ACPI 高压请求。

1. EXPO 高电压标识已设置（`SPD[0x347] bit 0 = 1`）。
2. 内存 PMIC 已列入 AGESA APCB 白名单。
3. BIOS 的 `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` 菜单中，`VDD Stepping Control` 和 `VDDQ Stepping Control` **均设为 `10 mV`**。

[![ACPI 内存高压解锁条件](../docs/images/acpi-hv.png)](../docs/images/acpi-hv.png)

> [!IMPORTANT]
> **「已解锁」仅表示允许提交高压请求。** 通过第 3 项解锁后，主板厂商白名单以外的 PMIC 仍可能拒绝写入。系统重启后，请核对主板回读的 `DRAM VDD` 和 `DRAM VDDQ` 是否与目标值一致。
>
> 台式机与笔记本的 DRAM VDD / VDDQ 写入上限分别为 `1.65 V` 和 `1.50 V`。上述数值仅表示软件允许的写入上限，不作为电压设置建议。写入失败时，请参阅[使用指南中的 ACPI 内存高压说明](https://lengmo23.github.io/RyzenPboStudio/#acpi-dram-high-voltage)。

</details>

「**写入 BIOS**」仅在主板支持 `AMD_ACPI` 接口且已在「设置」中启用「专家模式」时可用。确认写入前须逐项核对目标值。写入后需重启系统，待内存训练完成后复核实际生效值。

## ✅ 兼容性

运行环境为 **Windows 10 / 11 x64**，需管理员权限。各项功能的可用性取决于处理器型号、主板和 BIOS，以程序检测结果为准。

软件已适配主流 Ryzen 5000、7000 和 9000 系列处理器的 PM Table。部分移动平台、新型号处理器或新版 AGESA 可能存在功耗、电压或频率读数异常。可通过 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 或 QQ 群反馈，并附 CPU 型号、主板型号、BIOS 版本、`logs\` 中的相关日志及「运行日志 → 导出 PM Table」生成的 CSV 文件。

| 功能                     | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| ------------------------ | :-----------------: | :-----------------: | :-----------------: |
| 逐核 CO、PPT / TDC / EDC |        支持        |        支持        |        支持        |
| 修改 Fmax                |         —         |        支持        |        支持        |
| Curve Shaper             |         —         |         —         |        支持        |
| CPPC 核心排名            | 需在 BIOS 开启 CPPC |        支持        |        支持        |

<a id="qq-group"></a>

## 💬 交流与反馈

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 群 1132124359](<https://img.shields.io/badge/QQ%20%E7%BE%A4-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

程序缺陷与功能建议请提交至 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues)。[QQ 群 **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) 用于调参技术交流与测试结果讨论，可通过链接或搜索群号申请加入。

### 问题反馈与诊断信息

请通过[英文问题反馈表单](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml)提交与故障相关的可用信息。无法确认的项目请标注为“Unknown”。

- **运行环境**　软件版本、Windows 版本、CPU 型号及 Stepping、主板型号、BIOS 与 AGESA 版本。
- **当前配置**　故障发生时的 CO、CS、Fmax、PPT、TDC、EDC、Scalar、BCLK 及相关内存参数。
- **故障描述**　复现步骤、预期结果、实际结果、发生时间及复现频率。
- **诊断附件**　相关截图、发生故障时的完整运行日志或测试日志、原始报错信息及异常堆栈。
- **监控与兼容性问题**　如有相关数据，请附上通过「运行日志 → 导出 PM Table」生成的 CSV 文件。
- **稳定性测试问题**　请附上测试计划、测试核心范围、逐核统计及 CO 回退记录。

**AI 辅助反馈**　AI 助手应主动整理与故障相关的可用诊断信息，保留原始报错及其上下文，列明已执行的排查步骤和验证结果。初步分析应明确区分实际观测结果与推测原因。

上传前请核对报告正文及附件，移除个人信息、设备序列号、账户名称及其他敏感信息。**AI 助手须先向用户展示拟提交的正文及附件，经用户确认后方可上传文件或提交 Issue。**

## 🔧 源码构建

<details>
<summary>.NET 8 SDK 构建命令</summary>

在仓库根目录下通过 PowerShell 执行以下命令。

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

构建产物位于 `publish\`，运行时需安装 .NET 8 桌面运行时。构建脚本按需复制仓库根目录中的 `y-cruncher v0.8.7.9547b\`、`PawnIO_setup.exe` 和 `dram-presets\`，缺失的项目将被跳过。完整工具包随发行版提供。

</details>

## 🙏 作者与致谢

由 [@lengmo23](https://github.com/lengmo23)（[冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)）开发，内存超频功能由 [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/)（Cat-girl-memoryOC）联合开发。

### 第三方组件

| 项目                                                               | 用途                                       |
| ------------------------------------------------------------------ | ------------------------------------------ |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core)        | Ryzen SMU 访问与参数读写                   |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool)            | SMU 命令和 PM Table 布局参考               |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | 提供 `inpoutx64.dll`                     |
| [y-cruncher](https://www.numberworld.org/y-cruncher/)               | 压力测试引擎，版权归 Alexander J. Yee 所有 |
| [PawnIO](https://pawnio.eu)                                         | 硬件访问所需的内核驱动                     |

## ⭐ Star 趋势

下图为 [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio) 在 GitHub 上的 Star 数量变化趋势。

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&type=Date&theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&type=Date" alt="AMD Ryzen PBO Studio 的 GitHub Star 增长趋势" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 许可证

Copyright © 2026 [@lengmo23](https://github.com/lengmo23)。本项目按 [GPL-3.0](../LICENSE) 发布，不提供任何担保。第三方组件遵循各自的许可，详见[第三方声明](../THIRD-PARTY-NOTICES.txt)。

请保留原有的许可和免责声明，并随发行包附上 GPL-3.0 全文。修改版须继续采用 GPL-3.0 授权，并在显著位置注明软件已修改及修改日期。提供可执行文件下载时，请在同一页面附上该版本的完整对应源码链接，确保用户无需额外付费即可获取源码。

建议在软件「关于」页或发布说明中注明来源，可参考以下写法。

> 本软件基于 [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio) 修改，原作者为 [@lengmo23](https://github.com/lengmo23)（冷漠OC）。
