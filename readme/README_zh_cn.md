<div align="center">

# AMD Ryzen PBO Studio

**面向 AMD Ryzen 5000、7000 和 9000 系列的 Windows 调参与稳定性测试工具**

[![最新版本](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![下载量](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%E4%B8%8B%E8%BD%BD%E9%87%8F&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![许可证](https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · **简体中文** · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[下载最新版](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [使用指南](https://lengmo23.github.io/RyzenPboStudio/)

</div>

AMD Ryzen PBO Studio 将 PBO 调参、实时监控和稳定性测试集中在一个窗口。你可以逐核调整 Curve Optimizer（CO），观察频率、温度和功耗的变化，再用 y-cruncher 验证稳定性。检测到报错线程时，程序可以自动调整对应物理核心的 CO 并重新测试。

你还可以查看 DDR5 内存的 SPD 和 EXPO / XMP 配置，在兼容的主板上调整内存频率、时序和电压。

![PBO 调参与实时监控](../docs/images/pbo-tuning.png)

## 📦 下载与首次运行

打开 [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest)，在 **Assets** 中按文件名后缀选择。首次安装的两个压缩包都包含 y-cruncher 和 PawnIO 安装程序。

| 你的电脑                                                                           | 选择这个包                                   |
| ---------------------------------------------------------------------------------- | -------------------------------------------- |
| 不确定是否安装过 .NET 8，或希望解压后直接运行                                      | **`-net8contained.zip`**，内置运行时 |
| 已安装 [.NET 8 桌面运行时（x64）](https://dotnet.microsoft.com/download/dotnet/8.0) | **`-lite.zip`**，体积更小            |

`update` 和 `net8patch` 供程序自动更新使用。

> [!WARNING]
> 调整 PBO 或内存参数可能导致运算错误、蓝屏、重启或数据丢失。内存训练失败还可能导致无法开机。测试前请保存工作，写入 BIOS 前请核对目标值，并确认自己了解主板的恢复方法。

1. **完整解压**，以管理员身份运行 `AMD Ryzen PBO Studio.exe`。
2. 如果程序提示缺少 [PawnIO](https://pawnio.eu)，同意后即可安装随附的驱动。进入「PBO 调参」，确认各核心的频率、CO 和功耗读数正常。
3. 首次测试前建议先记录当前 CPU 的 CO / CS、FMax 等参数。切换到「稳定性测试」，可点击「电压对齐」生成逐核 CO 初始值；调好 CO / CS 参数后，选择「手动模式」和「全部核心」，选好测试项目，点击「开始测试」。
4. 在「运行日志」查看每轮结果。全部通过后，可在 `profiles\final_offsets.txt` 查看最终 CO。一次通过只代表这组参数通过了本次所选负载，建议再用日常应用验证后开启「开机自动应用 PBO」。

## ✨ 功能一览

### 逐核调参和监控

- **PBO 调参**　调节各核心 CO，调整 PPT、TDC、EDC 和支持机型的 FMax。Ryzen 9000 还可用 Curve Shaper（CS）分别设置 5 个频率档、3 个温度档下的偏移。
- **单核测量**　依次测量各核心的频率、有效频率和 Core VID。
- **电压对齐**　**【本软件核心功能】**以每个 CCD 内的参考核心为基准，按同频电压差生成一组 CO 并填入编辑器。结果不会自动保存，电压对齐后务必通过压力测试验证 CO 稳定性。
- **HTFmax 测试与逐核限频**　查看温度升高时频率上限如何变化，也可以单独限制各核心的最高频率。

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="温度与频率上限曲线"><br><b>HTFmax 测试</b>：记录温度升高时的频率上限曲线，支持仅记录与导出 CSV。</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="逐核限频设置"><br><b>逐核限频</b>：按 CCD 校准或微调各核心的 CPPC MaxPerf 上限，支持开机自启限频。</td>
</tr>
</table>

### 按核心或 CCD 执行压力测试

可测试全部核心，也可以自选核心、指定单个 CCD，或逐个 CCD 测试。建议选择**顺序测试**。

| 测试方式                       | 如何运行                                                         | 默认时长                                 |
| ------------------------------ | ---------------------------------------------------------------- | ---------------------------------------- |
| **单项测试**             | 自由勾选一个或多个测试项目，按需设置轮数和每轮时长。             | 每个项目每轮 2 分钟                      |
| **顺序测试（新手推荐）** | 先跑完 VT3 的 20 轮，再跑 BKT 10 轮，最后跑 SVT 10 轮。          | 每轮 2 分钟，共约 80 分钟                |
| **组合测试**             | 每轮依次运行 VT3 → BKT → SVT，三个项目都跑完算一轮，共 10 轮。 | 每项 2 分钟，每轮约 6 分钟，共约 60 分钟 |

以上总时长按单个测试范围估算，实际耗时可能因报错复测而增加。选择逐个 CCD 测试时，每个 CCD 都会执行一遍完整流程。

#### 报错处理与 CO 自动回退

y-cruncher 报错时，程序会将出错的逻辑线程映射至对应的物理核心。自动模式下，程序仅按设定步长回退受影响物理核心的 CO，其余核心保持不变，并重新执行当前轮次。

| 异常情况                      | 手动模式               | 自动模式                                           |
| ----------------------------- | ---------------------- | -------------------------------------------------- |
| 定位到出错核心                | 报错并停止，不修改参数 | 仅回退受影响的物理核心（同核去重，单轮只回退一次） |
| y-cruncher 崩溃且无法定位核心 | 报错并停止，不修改参数 | 仅回退当前测试范围内的核心，范围外保持不变         |

手动模式适用于验证既有参数的稳定性；自动模式用于自动收敛各核心 CO。回退步长支持 `+1` 至 `+5`（默认 `+2`），CO 上限为 `+30`，达到上限或无可回退核心时测试自动停止。

### 查看日志与中断续跑

「运行日志」会列出报错线程、对应的物理核心和每次 CO 回退记录。完整日志保存在 `logs\`，配置和测试进度保存在 `profiles\`。

**若测试中发生整机死机或断电，重启登录 Windows 后程序会自动拉起并续跑中断阶段**。恢复时默认对所有已启用的 CO 槽位回退一档；若已手动调整并接管 CO，续跑将直接沿用当前手动值。

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="稳定性测试的项目、核心范围与 CO 调整选项"><br><b>稳定性测试</b>：选择单项、顺序或组合测试与核心范围，并可运行单核测量与电压对齐。</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="运行日志及测试记录"><br><b>运行日志</b>：记录每轮压测状态、报错逻辑核对应的物理核心及每次自动 CO 回退。</td>
</tr>
</table>

### DDR5 内存超频

按插槽查看 SPD、颗粒信息、JEDEC 时序和 EXPO / XMP 档位。可以从 EXPO 填入目标值，也可以导入本程序或 Cat-girl memoryOC 的配置，核对频率、时序、电压后再导出保存。

**写入 BIOS** 按钮默认锁定，需在「设置」中开启「专家模式」解锁（要求主板支持 `AMD_ACPI` 接口）。写入后需重启并完成内存训练，再核对实际生效值。仅查看 SPD 或编辑目标参数时无需开启专家模式。

#### PMIC 高电压开启条件

在 `DRAM VDD` 上方点击「ACPI 内存高压」，可查看当前状态和解锁条件。满足以下**任意一项**即可解锁 ACPI 高压请求。

1. **EXPO 高电压标识**（`SPD[0x347] bit 0 = 1`）。
2. **内存 PMIC** 在 AGESA APCB 白名单内。
3. **BIOS 电压步进**已设置为 `10 mV`。进入 `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`，将 `VDD Stepping Control` 和 `VDDQ Stepping Control` **两项都设为 `10 mV`**。

> [!IMPORTANT]
> **显示「已解锁」不代表目标电压已生效。** 通过第 3 种方式解锁后，主板厂商白名单之外的 PMIC 仍可能拒绝高压写入。重启后请核对主板回读的 `DRAM VDD` 和 `DRAM VDDQ` 是否与目标值一致。
>
> 软件对这两项电压的写入上限为台式机 `1.65 V`、笔记本 `1.50 V`。这些上限不代表推荐电压。若 ACPI 写入失败，请参阅[使用指南中的 ACPI 内存高压说明](https://lengmo23.github.io/RyzenPboStudio/#acpi-dram-high-voltage)。

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="内存超频页面中的当前值与目标值"><br><b>内存超频</b>：对比当前值与目标值，编辑频率、时序、电压和信号参数并写入 BIOS。</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="按插槽查看 DDR5 SPD 详情"><br><b>SPD 详情</b>：按插槽查看颗粒、PMIC 供电与传感器、JEDEC 基础时序和 EXPO / XMP 档位。</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="ACPI 内存高压解锁条件"><br><b>ACPI 内存高压</b>：检测当前电压上限与三项解锁条件的命中状态。</td>
</tr>
</table>

## 兼容性

需要 **Windows 10 / 11 x64** 和管理员权限。具体可用功能取决于处理器型号、主板与 BIOS，以程序实际检测结果为准。

主流 Ryzen 5000 / 7000 / 9000 系列处理器的 PM Table 已完成适配。若部分移动平台、新型号或新版本 AGESA 出现功耗、电压或频率读数异常或缺失，可附 `logs\` 日志与 CPU、主板、BIOS 信息通过 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 或 QQ 群反馈适配。

| 功能                     | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| ------------------------ | :-----------------: | :-----------------: | :-----------------: |
| 逐核 CO、PPT / TDC / EDC |        支持        |        支持        |        支持        |
| 修改 FMax                |         —         |        支持        |        支持        |
| Curve Shaper             |         —         |         —         |        支持        |
| CPPC 核心排名            | 需在 BIOS 开启 CPPC |        支持        |        支持        |

<a id="qq-group"></a>

## 💬 交流与反馈

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 群 1132124359](<https://img.shields.io/badge/QQ%20%E7%BE%A4-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

遇到程序错误或有功能建议，欢迎在 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 提交反馈。使用时有疑问，或想分享 Ryzen 调参经验和压测结果，可以点击加入 [QQ 群 **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6)，也可以在 QQ 中搜索群号申请加入。

反馈问题时，请尽量附上程序版本、CPU 型号、主板型号、BIOS 版本和复现步骤。如果有报错截图或日志，发送前请先遮挡个人信息。

## 🔧 从源码构建

<details>
<summary>查看 .NET 8 SDK 构建命令</summary>

在仓库根目录打开 PowerShell，执行以下命令。

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

输出目录为 `publish\`，运行时需要 .NET 8 桌面运行时。构建脚本会从仓库根目录复制本地已有的 `y-cruncher v0.8.7.9547b\`、`PawnIO_setup.exe` 和 `dram-presets\`。缺少这些文件时会跳过对应步骤。需要完整工具包时可直接下载发行版。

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

如果 AMD Ryzen PBO Studio 帮你节省了调参的时间，欢迎在 [GitHub](https://github.com/lengmo23/RyzenPboStudio) 上点亮 Star，让更多 Ryzen 玩家发现它。

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&type=Date&theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&type=Date" alt="AMD Ryzen PBO Studio 的 GitHub Star 增长趋势" width="100%">
  </picture>
</a>

## 📄 许可证

Copyright © 2026 [@lengmo23](https://github.com/lengmo23)。本项目按 [GPL-3.0](../LICENSE) 发布，不提供任何担保。第三方组件遵循各自的许可，详见[第三方声明](../THIRD-PARTY-NOTICES.txt)。
