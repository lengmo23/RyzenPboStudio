# MCP 控制接口（协议版本 1）

本机程序（例如 MCP Server）可以通过命名管道读取 AMD Ryzen PBO Studio 的数据、运行测试、写入 CO / PBO / CS、保存配置，或填写内存目标值。接口默认关闭，由用户在“设置 → MCP 控制”中打开。

## 连接

- 管道名：`\\.\pipe\RyzenPboStudio.Control`，只接受本机当前用户和管理员的连接，客户端不需要管理员权限。最多同时连接 4 个客户端。
- 每条消息是一行 UTF-8 JSON，以 `\n` 结尾。请求最长 64 KiB。同一连接上的请求按顺序处理。
- 找不到管道，说明软件未运行、仍在启动，或“MCP 控制”已关闭。

```json
{"id":1,"method":"hello","params":{"protocol":1,"client":"my-client"}}
{"id":1,"ok":true,"result":{"protocol":1,"app_version":"V4.1.0"}}
{"id":2,"method":"apply_co","params":{"cores":[{"core":0,"co":-15}]}}
{"id":2,"ok":false,"error":{"code":"not_allowed","message":"..."}}
```

第一条请求必须是 `hello`，10 秒内发出。协议版本不一致时返回 `protocol_mismatch` 并断开。新增方法或字段不改版本号，客户端应忽略不认识的结果字段。请求中不认识的参数会报错。

## 授权

“MCP 控制”只有打开和关闭两种状态。打开时用户确认一次风险，之后全部方法可用。关闭后立即断开所有连接。开关状态会保存，软件重启后不变，不再重复确认。软件在开机应用写入完成后才开始接受连接，`pbo_ceiling` 也在这时重新读取。

## 只读方法

| 方法 | 参数 | 结果 |
| --- | --- | --- |
| `get_status` | 无 | 版本、界面语言 `lang`（已解析 `auto`）、当前语言文件的完整路径 `lang_file`、常用界面名称 `labels`（英文名对应界面上显示的名称；英文界面时 `lang_file` 为 `null`，`labels` 为空）、CPU 与核心（`laptop` 表示笔记本，`stock_fmax_mhz` 是原厂 Fmax，目前只有 Ryzen 7000 / 9000 台式机能读到，其他为 `null`，`cppc` 越高，系统越优先使用该核心）、正在运行的任务 `running`（用户导出 PM Table 时 `kind` 为 `pm_table`，没有可查询的结果）、`last_id`、中断的测试 `interrupted_test`、用户交给 AI 的中断测试 `handed_over_test`（字段与 `interrupted_test` 相同，下次测试开始或软件关闭后清空）、最近一次 CO 写入 `last_co_write`、回退步进 `co_backoff_step`、两个开机应用开关 `startup`、设置开关 `options`。`blocked_by` 说明当前为何不能开始测试或写入，`null` 表示可以 |
| `get_monitor` | 无 | 软件最近一次采样，不额外访问硬件。窗口隐藏时停止采样，测试或测量运行期间除外。`stale` 为 `true` 表示数据已过时。`htf_limited` 为 `true` 表示正被 HTFmax 限频，`htf_cap_mhz` 是当前温度下的 HTFmax 上限，`null` 表示读不到。`bclk_mhz` 是核心实际外频（界面上的 BCLK2），`fmax_mhz` 以 100 MHz 外频为基准。EDC 字段见[测试统计](#测试统计) |
| `get_tuning` | 无 | 从 CPU 读取的 CO / PBO / CS、各 CCD 的频率限制 `ccd_limits`（不支持时为 `null`）和各项可写范围 `limits`。`null` 表示读不到，不等于 0 |
| `get_log` | `after`、`limit`（默认 100，最多 500） | 运行日志。下次把 `next_after` 作为 `after` 传入即可只取新内容 |
| `get_test_result` | `id`（省略则取最新） | 一次测试、测量或电压对齐的进度与结果，由 `kind` 区分（`test`、`measure`、`align`、`htfmax`），保留本次启动后的最近 10 份。压力测试附带 `test.stats` 和 `test.core_stats`，电压对齐提供 `measurement.alignment_chart`，见下文 |
| `get_memory` | 无 | 内存条、颗粒、PMIC、EXPO / XMP 档位 `profiles` 和 BIOS 中可调的设置 `settings` |
| `list_memory_presets` | 无 | `dram` 文件夹中的预设：名称、频率、CL、电压。`needs_high_voltage` 表示 DRAM 电压高于 1.43 V |

`core` 是软件界面中的物理核心编号，从 0 开始。被屏蔽的核心 `enabled` 为 `false`。

从 4.1.2 起，`get_tuning` 与 `apply_pbo` 除了 `pbo`，还返回同名字段组成的 `pbo_status`。每次都重新读取硬件，只复用 PM Table 的布局。只有 `ok` 对应有效值，其余状态对应 `null`。

| 状态 | 含义 |
| --- | --- |
| `ok` | 当前读数有效 |
| `unsupported` | 平台没有可用的读写命令 |
| `read_failed` | 硬件忙或读取失败 |
| `layout_unknown` | 无法识别当前 PM Table 布局 |
| `invalid_data` | 数据无效或超出可用范围 |

## 测试方法

`start_test` 立即返回 `id`，进度用 `get_test_result` 查询。

| 参数 | 说明 |
| --- | --- |
| `mode` | 必填。单项 `BKT`、`BBP`、`SFTv4`、`SNT`、`SVT`、`FFTv4`、`N63`、`VT3`，或 `YC018`、`SEQ`（顺序）、`COMBO`（组合） |
| `seconds` / `rounds` | 每轮秒数 1–3600，轮数 1–1000。省略则用软件默认值。`SEQ` 在 `steps` 中分别设置 |
| `scope` | `all`（默认）、`ccd`（配合 `ccd`）、`each_ccd`、`custom`（配合 `cores`） |
| `auto_adjust` | 默认 `true`：报错时软件按现有步进回退 CO 并重测。`false`：报错即停止，不改 CO |
| `steps` | `SEQ` 的 2–6 步 `{test, rounds, seconds}`，省略则用软件中保存的方案 |
| `tests` | `COMBO` 的测试列表，至少 2 项，省略则用软件中保存的方案 |

`outcome` 的取值：

| 值 | 含义 |
| --- | --- |
| `running` | 进行中 |
| `passed` | 全部通过。`events` 不为空表示中途报过错并已回退，以结果中的 `co` 为准 |
| `stopped` | 被停止 |
| `restarted` | 用户在测试中改了参数并选择重测，后续见 `superseded_by` |
| `core_error` | `auto_adjust` 为 `false` 时报错或崩溃 |
| `co_limit` | 报错核心的 CO 已到上限，原因多半不是 CO |
| `write_failed` / `launch_failed` / `error` | CO 写入失败或续跑时 PBO 恢复未通过验证 / y-cruncher 无法启动 / 其他错误，详见日志 |

- `start_measure` 运行单核测量，返回 `id`。
- `start_htfmax` 运行 HTFmax 测试，返回 `id` 和最长用时 `max_seconds`。所有线程的负载在 4 分钟内从 0 升到 100%，到温度上限、温度不再上升或满 6 分钟时结束。结果在 `htfmax` 中：`onset_c` 是开始限频的温度（`null` 表示没有出现限频），`points` 是各温度下的频率上限，频率以 100 MHz 外频为基准。软件窗口隐藏时也能运行。
- `stop_test` 停止正在运行的测试、测量、HTFmax 测试或电压对齐，包括用户启动的。HTFmax 测试窗口中的测试除外。
- 连接断开不会停止测试。
- 测试和测量期间系统不会自动睡眠。用户手动睡眠或休眠时任务停止，结果为 `stopped`，恢复后 CO、CS、PBO 可能已回到 BIOS 设置，应先用 `get_tuning` 核对。

## 写入方法

| 方法 | 参数 | 限制 |
| --- | --- | --- |
| `apply_co` | `cores: [{core, co}]`，未列出的核心不变 | 单次每核最多降低 5。Zen 3 为 -30 至 +30，其他为 -50 至 +30 |
| `apply_pbo` | `fmax`、`ppt`、`edc`、`tdc`、`scalar`，至少一项 | 不高于 `get_tuning` 的 `pbo_ceiling`。台式机的 PPT / TDC / EDC 上限取打开 MCP 控制或软件启动时的数值与推荐值（单 CCD 162 / 120 / 180，双 CCD 270 / 210 / 255）中较高的一个，`fmax`、`scalar` 和笔记本不高于当时的数值。返回的 `pbo` 是写入后的实际读数。`fmax` 为 25 MHz 的倍数 |
| `apply_cs` | `cells: [{band, temp, value}]`，未列出的不变 | 单次每格最多降低 5，范围 -50 至 +30。`band`：`min` `low` `med` `high` `max`，`temp`：`low` `med` `high` |
| `start_align` | `start_co`：所有核心的起始 CO | -30 至 +30，且不低于 CPU 下限 |
| `limit_ccd` | `ccd`、`mhz`，`mhz` 为 0 时撤销 AI 设的限制。`cores` 为该 CCD 上的核心编号，只限制这些核心，省略则限制整个 CCD | 3000–7000 MHz，仅 Zen 4 / Zen 5 且 BIOS 开启 CPPC |

- `start_align` 立即返回 `id` 和最长用时 `max_seconds`。它先把所有核心设为 `start_co`（负值时先在 CO 0 下进行默认电压测量，作为对齐前数据），再自动逐步降低 CO，不受单次最多降 5 的限制，可一直降到 CPU 下限。结束后 `co` 为最终值，`cores` 为各核心最后一次有效测量，附带是否对齐，见下文。被停止时保留当时的 CO。
- `limit_ccd` 约需十几秒，完成后才返回。限制在电脑重启后失效，除非用 `set_startup` 加入开机应用。软件重启后仍可用 `mhz: 0` 撤销，恢复到 AI 首次限制之前的状态。用户自己设的限制返回 `limited_by_user`，不会被覆盖。
- `limit_ccd` 填 `cores` 时，其他核心保持原来的限制，可多次调用给不同核心设不同频率。放开某个核心就给它填更高的频率，最高到 AI 首次限制之前的状态。此时 `ccd_limits` 的 `cores` 是各核心限频时的实测频率，`mhz` 是其中最高的一个；限制整个 CCD 时 `cores` 为 `null`。
- `written` 为 `false` 表示与当前值相同，没有写入。`verified` 为 `false` 表示写入或回读失败，应重新读取 `get_tuning`。
- `apply_pbo` 写入前，若请求项不受支持，返回 `unsupported`。请求项暂时缺读、布局未识别或数据无效时返回 `read_failed`。这两种情况下都不发写命令。
- `apply_pbo` 的 `written` 仅表示是否尝试过写入。新增的 `verification` 只列出请求项，每项给出 `requested`、`actual`、`command`（SMU 状态，未发命令为 `null`）和 `result`。结果为 `matched`、`mismatch`、`unavailable` 或 `command_failed`。Fmax 按 MHz 比较，PPT、EDC、TDC 按整 W 或 A 比较，Scalar 按有效整数倍数比较。重试只回读，不重复写入。
- 从 4.1.2 起，只有全部请求项回读匹配、命令执行成功且 CPPC 恢复无错误，`verified` 才为 `true`。`failed` 列出未通过的参数名和可能出现的 `cppc_max_perf_restore`。旧版本可能只核对命令状态。遇到缺读或不匹配时，先查看 `pbo_status` 和 `get_log`，不能据此判定 BIOS 锁定。
- AI 写入的数值要用 `save_profile` 保存后才会用于开机应用。
- AI 启动的测试中死机或重启后，软件不会自动续跑，由用户选择。“继续测试”会回退 CO 后续跑，不恢复未加入开机应用的 CCD 限频。“交给 AI”会放弃这次测试，MCP 控制未打开时一并打开，此时 CO、PBO 等写入值已失效，AI 需先恢复再测试。
- 测试或测量期间、有中断的测试未处理、或软件中有弹窗时，写入会被拒绝。

对齐结果和之后 `start_measure` 的结果中，每个核心都有 `align_state` 和 `align_delta_mv`（相对同一 CCD 参考核心的电压差，已扣除频率差异）。仅比较有效且无计算错误的样本，±5 mV 两端均包含在对齐范围内。临界值附近保留更多小数，避免将超出范围的读数显示为 5.0 mV。本次启动后尚无已完成的对齐结果，或当前 CCD 没有可用参考核时，两项为 `null`。

| `align_state` | 含义 |
| --- | --- |
| `reference` / `aligned` | 参考核心 / 已对齐 |
| `high` | 电压偏高，还没降到位 |
| `low` | 电压偏低，降过头了 |
| `low_ok` | 电压偏低但属正常：本来就低，或软件为了频率特意多降 |
| `error_limit` | 对齐时因计算错误停止下调，即使回退后进入目标范围，也保留该状态 |
| `error` / `invalid` | 本次测量出现计算错误 / 测量无效 |

### 电压对齐图表

主软件 4.1.2 起，`get_test_result` 的 `measurement.alignment_chart` 对应独立图表和结果表格。仅在 `kind` 为 `align`、`outcome` 为 `done` 且至少有一组有效的前后测量时返回对象，其余情况为 `null`。旧版可能省略该字段。查询只读指定任务的报告，保留原有 `measurement.cores` 和 `measurement.co`。

对象包含起始值 `start_co`、目标容差 `tolerance_mv` 和 `ccds`。每个 CCD 包含以下字段。

| 字段 | 含义 |
| --- | --- |
| `ccd`、`reference_core` | CCD 编号与参考核的全局槽位编号，无参考核时为 `null` |
| `aligned`、`non_reference_cores` | 落在目标范围内且未因错误停止的非参考核数、全部非参考核数 |
| `peak_before_mhz`、`peak_after_mhz`、`mean_gain_mhz` | 对齐前后峰值和平均频率变化，仅使用两次测量都有效的配对 |
| `mean_abs_before_mv`、`mean_abs_after_mv` | 前后平均绝对电压偏差，仅统计两次偏差都有效的非参考核 |
| `cores` | 按槽位排列的逐核对比行，包含 `core`、`rank`、`rank_label`、`medal`、最终 `co`、布尔值 `reference`、`stopped`、`aligned`，以及下列数值和状态 |

每行的 `before_mhz`、`after_mhz`、`gain_mhz` 为前后频率和变化量。`start_co` 为负值时，对齐前数据来自 CO 0 下的默认电压测量，否则在 `start_co` 下测得。`before_v`、`after_v` 为对齐使用的电压（V），优先使用 Core VID，缺失时用 VID。`before_mv`、`after_mv` 为扣除频率差异后相对同 CCD 参考核的有符号电压偏差（mV）。参考核的图表偏差为 `null`，原有 `align_delta_mv` 仍为 0。无有效配对时相应汇总为 `null`。

`status` 取 `error_stop`、`reference`、`unavailable`、`aligned`、`below_target` 或 `above_target`。`note` 为本地化表格说明。图表状态描述对齐结果，是否需要调整 CO 仍需结合 `align_state` 和实际测试结果判断。

`below_target` 对应的 `align_state` 可为 `low_ok`（允许偏低）或 `low`（下调过量）。参考核测量无效时 `reference_core` 为 `null`，该 CCD 的对齐数量无比较意义。取消后，最新 CO 与测量时 CO 不同的核心不会带出旧读数。界面保留最近一次完成的图表，接口始终返回指定任务的数据。

## 配置与开机应用

| 方法 | 参数 | 说明 |
| --- | --- | --- |
| `save_profile` | `co`、`pbo`、`cs`，至少一项为 `true` | 把 CPU 当前运行的值保存为配置，覆盖原来的配置。PBO 只保存平台支持的 Fmax / PPT / EDC / TDC，不含 Scalar。无可保存项时返回 `unsupported`。任何必要读数缺失时返回 `read_failed`，所有选中的配置均保持原样 |
| `load_profile` | 同上 | 把已保存的值填入界面并返回，不写入 CPU。要生效，再用 `apply_*` 写入 |
| `set_startup` | `apply_pbo`、`limit_ccds`，至少一项 | “开机应用 PBO”和“开机应用 CCD 限频”开关。前者需先保存 CO。后者保存当前生效的 CCD 限频。返回开机时会写入的值 |

- 开机应用 PBO 使用已保存的 CO、CS 和最近一次完整保存或验证通过并保存的手动 PBO 配置。返回结果中的 `saved` 就是这些值，打开前应核对。
- 开机应用后 3 分钟内异常重启，下次开机跳过，和用户自己打开时一样。
- 开机应用 PBO 打开时，电脑从睡眠或休眠恢复后也会重新应用。PBO 逐项核对，睡眠前后读数相同的项保持原样。恢复时跳过相差不超过 1 W 或 1 A 的功耗与电流限制，Fmax 以整 MHz 核对。

## 软件设置

`set_options` 修改以下设置，至少填一项，省略的不变，立即保存。返回修改后的值。专家模式和“MCP 控制”只能由用户切换。

| 参数 | 说明 |
| --- | --- |
| `co_backoff_step` | 自动模式报错后 CO 调高的步进，1–5。中断续跑的回退也使用它 |
| `confirm_exit` | 退出前确认 |
| `close_to_tray` | 关闭主界面时回到托盘。窗口隐藏后监控停止采样，测试或测量运行期间除外 |
| `hide_at_startup` | 开机自启时不显示主界面 |
| `check_updates` | 启动时自动检查更新 |

## 导出

`export` 的 `what` 为 `memory` 时，把内存页的目标值导出到 `dram` 文件夹，之后也会出现在预设列表中。为 `spd` 时，把 SPD 完整报告导出到 `logs` 文件夹。返回文件路径 `path`，不覆盖已有文件。

## 内存

AI 只能填写内存页的目标值。写入 BIOS 必须由用户在软件中核对并点击“写入 BIOS”，且需先开启专家模式。

`get_memory` 的 `settings` 中，`live` 是当前运行值，`bios` 是 BIOS 设置，`target` 是内存页的目标值。刚写入 BIOS、尚未重启时，`live` 与 `bios` 不同。`dram_high_voltage` 为 `limited` 表示 BIOS 报告 DRAM 电压上限为 1.43 V，更高的电压能否生效取决于主板和 PMIC。软件读不出颗粒是 A-die 还是 M-die。

`fill_memory` 的参数：

| 参数 | 说明 |
| --- | --- |
| `profile` | EXPO / XMP 档位编号，来自 `get_memory` |
| `preset` | 预设名称，来自 `list_memory_presets`。`profile`、`preset`、`config` 只能选一个 |
| `config` | 内存配置文件的 JSON 内容，支持本软件和 memoryOC 的格式 |
| `values` | `[{function, value}]`，单独使用，或覆盖在档位、预设、配置文件之上。`function` 来自 `settings`，`value` 用界面显示的写法，例如 `"6000"`、`"1.35"`、`"36"`。DRAM VDD / VDDQ 最高 1.43 V，不能设置终端电阻和驱动强度 |
| `confirm_high_voltage` | 用户已同意在 `limited` 时使用高于 1.43 V 的预设，或使用高于 1.43 V 的配置文件 |

- 每次都从 BIOS 当前设置重新填写，之前的目标值会被替换。
- 任何一项超出 BIOS 范围时整次拒绝，恢复原来的目标值，不会自动改成最大值。
- `not_filled` 是这块主板没有提供或不接受的次要设置。`adjusted` 是按 BIOS 步进取整的设置。
- CPU VDDIO 台式机最高填 1.50 V，与用户手动填写的上限相同。笔记本上 AI 最高填 1.20 V。超过时整次拒绝。
- `needs_cpu_vddio` 为 `true` 表示台式机要写入频率或 DRAM 电压，但没有写入 CPU VDDIO。此时主板使用默认的 1.10 V，很可能无法开机。应在 `values` 中加上 `Set APU VDDIO`（默认 1.40 V）重新填写，再请用户写入。软件不会拦截，只在写入前提醒用户。笔记本始终为 `false`。
- 台式机填写 EXPO / XMP 档位时，CPU VDDIO 自动填 1.40 V。笔记本不填。
- CPU VDDIO 目标值未改动，且为 1.40 V 或与 DRAM VDDQ 相差不超过 100 mV 时，会随其他改动一起写入，并列在 `changes` 中。

## 测试统计

主软件 4.1.2 起，`get_monitor.data.edc_a` 与界面采用同一读数，`edc_estimated` 为 `true` 时显示「≈」，`edc_raw_a` 保留同一次采样的原始电流。没有估算值时，`edc_a` 与 `edc_raw_a` 相同，均读不到时为 `null`。核对 PBO 设置使用 `edc_limit_a`。旧版可能没有原始值和估算标记字段。

压力测试的 `stats` 每个测试一项，由监控已有的采样得出，不额外访问硬件。运行中也可读取，此时是目前为止的数据。

| 字段 | 说明 |
| --- | --- |
| `test`、`cores` | 测试名称、参与的核心（`null` 为全部） |
| `samples`、`seconds` | 计入的采样数和跨越的秒数。软件窗口隐藏时照常采样 |
| `core_freq` | 每核平均频率 `avg_mhz` |
| `target_mhz` | Fmax 按实际外频换算后的频率 |
| `avg_temp_c`、`max_temp_c`、`temp_limit_c` | 平均温度、最高温度、温度上限 |
| `avg_ppt_w`、`max_ppt_w`、`ppt_limit_w` | 平均功耗、最高功耗、功耗上限 |
| `max_tdc_a`、`tdc_limit_a`、`edc_limit_a` | 最高 TDC、TDC 上限、EDC 上限 |
| `max_edc_a`、`max_edc_estimated` | 阶段内有估算值时只取估算值的最大值，标记为 `true`。否则返回原始最大值或 `null`，标记为 `false` |
| `max_edc_raw_a` | 阶段内所有有效原始 EDC 的最大值，包含未能估算的采样。两个最大值可能来自不同时刻 |
| `htf_limited_percent` | 被 HTFmax 限频的时间占比，`null` 表示读不到 |

- 只统计参与核心满载的时段，跳过负载开始后的 20 秒。
- 报错后重跑会重新统计，结果对应最后一次运行。

### 核心统计与回退记录

主软件 4.1.2 起，`get_test_result` 在压力测试期间和结束后都提供 `test.core_stats`。按任务 `id` 查询，旧版缺失时仍可读 `test.events`、`test.co` 和 `test.stats`。这些字段原有含义不变。

| 字段 | 含义 |
| --- | --- |
| `started_at`、`elapsed_seconds` | 原始测试起点及累计秒数，续跑保留有效历史，结束后用时固定 |
| `passed_rounds` | 当前阶段使用当前配置通过的轮数，不能代替 `test.outcome` |
| `named_errors`、`unlocated_crashes` | 报错点名的核心总次数（同一事件内去重）和无法定位核心的崩溃次数。异常恢复不重复计为崩溃 |
| `cores` | 全部启用核心，保留屏蔽槽位造成的编号空缺。每行含 `core`、`ccd`、`in_scope`（是否在当前阶段范围内）及排名 |
| `initial_co`、`current_co` | 初始 CO 和报告中最新已知 CO，未知为 `null`。需要实时回读时使用 `get_tuning` |
| `errors`、`last_error` | 本核被点名的次数和最近一次时间。未被点名时，时间为 `null` |
| `group_backoffs`、`total_backoff` | 本核随组回退的次数，以及本核所有实际回退的累计 CO 档数 |
| `steps` | 按时间顺序列出每次实际调高 CO 的 `time`、`test`、`round`、`kind`、`from`、`to`。含续跑前保留的全部历史，不受界面分页限制 |

`core_error` 表示本核报错，`crash` 表示未定位崩溃，`crash_recovery` 表示异常续跑回退（轮次为 0）。后两种回退不计入本核报错。部分写入失败时，仅把读回确认达到目标的 CO 增量计入回退记录。未能读全时 `test.co` 为 `null`，仍可从各核 `current_co` 查看有效读数，缺失项为 `null`。每次查询都是完整快照，不要把各次查询、事件和逐核记录相加。

两类结果的 `rank` 为 CCD 内排名，`rank_label` 与界面相同（前两名均为 `#1`），无法排名时均为 `null`。硬件排名完整时，每个 CCD 的前两名分别标为 `gold` 和 `silver`。否则按 CPPC 在全 CPU 选出一金一银，排名仍按 CCD 计算。未获标记的核心 `medal` 为 `null`。界面名称从 `get_status.labels` 获取。

## 错误码

| 错误码 | 含义 |
| --- | --- |
| `invalid_request` / `invalid_params` | 请求或参数格式错误 |
| `unknown_method` | 没有这个方法 |
| `hello_required` / `protocol_mismatch` | 未握手 / 协议版本不一致，随后断开 |
| `not_allowed` | “MCP 控制”已关闭 |
| `busy` | 正在测试、测量、写入，或有弹窗等待用户 |
| `interrupted_test` | 有中断的测试，需用户处理 |
| `out_of_range` / `step_too_large` / `above_ceiling` | 超出范围 / 单次降幅过大 / 高于允许的 PBO 上限 |
| `unsupported` / `read_failed` / `no_data` | CPU 不支持 / 读不到当前值 / 暂无监控数据 |
| `not_found` / `not_running` | 没有该结果 / 没有运行中的任务 |
| `not_saved` / `write_failed` | 没有可用于开机应用的配置或限频 / 文件或开关保存失败 |
| `limited_by_user` | 用户已限制该 CCD 的频率，只能由用户修改 |
| `voltage_unconfirmed` | DRAM 电压高于 1.43 V，且 BIOS 报告受限或来自配置文件，需用户同意 |
| `y_cruncher_missing` | 缺少 y-cruncher |
| `internal_error` | 其他错误，详见软件日志 |

离线测试在 `Tests\AiControl`，用 `dotnet run` 运行，不访问硬件。
