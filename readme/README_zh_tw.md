<div align="center">

# AMD Ryzen PBO Studio

**適用於 AMD Ryzen 5000、7000 和 9000 系列的 Windows 調校與穩定性測試工具**

[![最新版本](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![下載量](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%E4%B8%8B%E8%BC%89%E9%87%8F&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![授權條款](https://img.shields.io/badge/%E6%8E%88%E6%AC%8A%E6%A2%9D%E6%AC%BE-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · **繁體中文** · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[下載最新版](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [使用指南](https://lengmo23.github.io/RyzenPboStudio/) · [MCP 服務](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio 將 PBO 調校、即時監控和穩定性測試整合在同一個視窗。你可以逐核調整 Curve Optimizer（CO），觀察頻率、溫度與功耗的變化，再以 y-cruncher 驗證穩定性。偵測到出錯的執行緒時，程式可自動調整對應實體核心的 CO 並重新測試。

你也可以檢視 DDR5 記憶體的 SPD 和 EXPO / XMP 設定檔，在相容的主機板上調整記憶體頻率、時序和電壓。

你也可以連接 Claude Code、Codex 等 AI 助手，讓它幫你測試和調校，見 [AI 調校（MCP）](#mcp)。

![PBO 調校與即時監控](../docs/images/pbo-tuning.png)

## 📦 下載

打開 [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest)，展開頁面底部的 **Assets**，按檔名結尾選擇：

| 檔名結尾 | 適用情境 | 包含內容 |
| --- | --- | --- |
| **`-net8contained.zip`**（新手推薦） | 未安裝或不確定是否安裝過 .NET 8，解壓即用 | 主程式 + 內建 .NET 8 環境 + y-cruncher + PawnIO 安裝程式 |
| **`-lite.zip`** | 已安裝 [.NET 8 環境（x64）](https://dotnet.microsoft.com/download/dotnet/8.0)，希望下載體積更小 | 主程式 + y-cruncher + PawnIO 安裝程式（不含 .NET 8 環境） |
| **`-update.zip` / `-net8patch-*.zip`** | **供程式自動更新使用** | 僅主程式更新檔案（不含 y-cruncher 等工具） |

> [!WARNING]
> 調整 PBO 或記憶體參數可能導致運算錯誤、藍色畫面、重新啟動或資料遺失。記憶體訓練失敗還可能導致無法開機。測試前請儲存工作，寫入 BIOS 前請核對目標值，並確認自己了解主機板的恢復方法。

1. **完整解壓**，以系統管理員身分執行 `AMD Ryzen PBO Studio.exe`。
2. 如果程式提示缺少 [PawnIO](https://pawnio.eu)，同意後即可安裝隨附的驅動程式。進入「PBO 調參」，確認各核心的頻率、CO 和功耗讀數正常。
3. 首次測試前建議先記錄目前 CPU 的 CO / CS、Fmax 等參數。切換到「穩定性測試」，可點選「電壓對齊」產生逐核 CO 初始值；調好 CO / CS 參數後，選擇「手動模式」和「全部核心」，選好測試項目，點選「開始測試」。
4. 在「執行記錄」查看每輪結果。全部通過後，可在 `profiles\final_offsets.txt` 查看最終 CO。一次通過只代表這組參數通過了本次所選負載，建議再用日常應用驗證後開啟「開機自動應用 PBO」。

<a id="mcp"></a>

## 🤖 AI 調校（MCP）

從 4.1.0 起，本軟體支援透過 MCP 讓 AI 控制超頻。搭配 [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)，Claude Code、Codex、Cursor 等 AI 助手可以讀取監控資料、執行穩定性測試、調整 CO / CS / PBO，並替你填寫記憶體目標值。

1. **安裝**：把下面這句話傳給能在電腦上執行命令的 AI 助手，它會自行完成安裝。想手動安裝時，從 [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) 下載安裝包，依照[中文說明](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/zh-CN/installation.md)操作。

   ```text
   幫我安裝 RyzenPboStudio-MCP，依照儲存庫裡的安裝說明操作: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **授權**：在本軟體的「設定」中開啟「MCP 控制」，然後重新啟動 AI 助手。
3. **開始**：直接告訴 AI 你想做什麼，例如「看看 CPU 現在的狀態」「幫我超頻 CPU」「幫我超頻記憶體」。

「MCP 控制」預設關閉，只接受本機連線。AI 每次寫入最多將 CO 或 CS 降低 `5`，PBO 數值也有上限。電壓對齊會自動逐步降低 CO，降幅可能更大。**記憶體設定只能由你親自寫入 BIOS。** AI 啟動的測試因當機中斷後不會自動續跑，由你選擇繼續測試或交給 AI。

> [!IMPORTANT]
> **AI 並非絕對正確。** 它給出的參數和結論僅供參考，請以壓力測試和日常使用中的實際穩定性為準。出現錯誤、藍畫面或重新啟動時，請退回上一組穩定的參數。記憶體設定寫入 BIOS 前，請親自核對每一項數值。

## ✨ 功能一覽

### 逐核調參和監控

- **PBO 調參**　逐核編輯 CO，調整 PPT、TDC、EDC 和支援機型的 Fmax。Ryzen 9000 還可用 Curve Shaper（CS）分別設定 5 個頻率檔、3 個溫度檔下的偏移。CO、CS、PBO 卡片可分別在獨立視窗中開啟。
- **單核測量**　依次測量各核心的頻率、有效頻率和 Core VID。
- **電壓對齊**　<b>【本軟體核心功能】</b>以每個 CCD 內的基準核為參照，按同頻電壓差產生一組 CO 並填入編輯器。結果不會自動儲存，電壓對齊後務必透過壓力測試驗證 CO 穩定性。
- **HTFmax 測試與逐核限頻**　查看溫度升高時頻率上限如何變化，也可以單獨限制各核心的最高頻率。

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="溫度與頻率上限曲線"><br><b>HTFmax 測試</b>：記錄溫度升高時的頻率上限曲線，支援僅記錄與匯出 CSV。</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="逐核限頻設定"><br><b>逐核限頻</b>：按 CCD 校準或微調各核心的 CPPC MaxPerf 上限，支援開機自啟限頻。</td>
</tr>
</table>

#### 電壓對齊的 5 個步驟

點擊「電壓對齊」並選擇初始 CO 後，程式自動執行以下步驟：

1. **統一初始 CO**：將全部核心的 CO 設為同一個初始值，CS 保持不變。
2. **單核測量**：逐核測量頻率與電壓。在每個 CCD 的 CPPC 最高核心中，選同頻電壓最低的一個作為基準核。
3. **電壓對齊**：按相同頻率比較電壓，對高出基準核 5 mV 以上的核心逐步降低 CO，每輪降低後重新測量該 CCD，最多 8 輪。
4. **頻率對齊**：以 CCD 為單位整體降低 CO，每輪 4 檔，直到頻率不再提升。如果先達到 Fmax，則再降 3 輪以降低電壓。之後從測量正常的最低 CO 回調 2 檔。隨後複測全部核心，對比最快核心低 15 MHz 以上的核心單獨微調，沒有提升則撤回。
5. **電壓複調**：每檔 CO 在不同核心上對應的電壓變化不同，第 4 步之後電壓差會重新拉開，因此在下調後的 CO 上重複第 3 步，每個 CCD 最多 4 輪。

出現計算錯誤的核心會退回上一個測量正常的 CO，並停止下調。中途停止時，保留當時的 CO。

### 按核心或 CCD 執行壓力測試

可測試全部核心，也可以自選核心、指定單個 CCD，或逐個 CCD 測試。建議選擇**順序測試**。

| 測試方式 | 執行方式與可自訂項 | 預設設定與參考時間 |
| --- | --- | --- |
| **單項測試** | 從 y-cruncher 8 項壓力測試（`BKT`、`BBP`、`SFTv4`、`SNT`、`SVT`、`FFTv4`、`N63`、`VT3`）及 `YC018`（Pi 5b / 10b 記憶體向基準，固定全核）中任選 1 項，可自訂輪數與每輪時間。 | `VT3` 10 輪，每輪 2 分鐘（約 20 分鐘）；`YC018` 時間取決於硬體配置 |
| **順序測試（新手推薦）** | 按順序依次跑完每個項目的全部輪數；可自訂項目清單、各項目輪數與每輪時間。 | `VT3` 20 輪 → `BKT` 10 輪 → `SVT` 10 輪，每輪 2 分鐘（約 80 分鐘） |
| **組合測試** | 每輪依次執行選定的多個項目，全部跑完記為 1 輪；可自訂包含的項目、總輪數與每項每輪時間。 | 每輪 `VT3 → BKT → SVT`（各 2 分鐘），共 10 輪（每輪約 6 分鐘，共約 60 分鐘） |

以上總時間按單個測試範圍估算，實際耗時可能因報錯複測而增加。選擇逐個 CCD 測試時，每個 CCD 都會執行一遍完整流程。

#### 報錯處理與 CO 自動回退

y-cruncher 報錯時，程式會將出錯的邏輯執行緒對應至實體核心。自動模式下，程式僅按設定步長回退受影響實體核心的 CO，其餘核心保持不變，並重新執行目前輪次。

| 異常情況 | 手動模式 | 自動模式 |
| --- | --- | --- |
| 定位到出錯核心 | 報錯並停止，不修改參數 | 僅回退受影響的實體核心（同核去重，單輪只回退一次） |
| y-cruncher 崩潰且無法定位核心 | 報錯並停止，不修改參數 | 僅回退目前測試範圍內的核心，範圍外保持不變 |

手動模式適用於驗證既有參數的穩定性；自動模式用於自動收斂各核心 CO。回退步長支援 `+1` 至 `+5`（預設 `+2`），CO 上限為 `+30`，達到上限或無可回退核心時測試自動停止。

### 查看記錄與中斷續跑

「執行記錄」會列出報錯執行緒、對應的實體核心和每次 CO 回退記錄。完整記錄儲存在 `logs\`，設定和測試進度儲存在 `profiles\`。

**若測試中發生整機當機或斷電，重新啟動登入 Windows 後程式會自動拉起並續跑中斷階段**。恢復時預設對所有已啟用的 CO 槽位回退一檔；若已手動調整並接管 CO，續跑將直接沿用目前手動值。

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="穩定性測試的項目、核心範圍與 CO 調整選項"><br><b>穩定性測試</b>：選擇單項、順序或組合測試與核心範圍，並可執行單核測量與電壓對齊。</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="執行記錄及測試記錄"><br><b>執行記錄</b>：記錄每輪壓測狀態、報錯邏輯核對應的實體核心及每次自動 CO 回退。</td>
</tr>
</table>

### DDR5 記憶體超頻

按插槽查看 SPD、顆粒資訊、JEDEC 時序和 EXPO / XMP 檔位。可以從 EXPO 填入目標值，也可以匯入本程式或 Cat-girl memoryOC 的設定，核對頻率、時序、電壓後再匯出儲存。桌上型電腦填入 EXPO / XMP 時，CPU VDDIO 會一併填為 1.40 V。設定檔本身不含這一項，沿用主機板預設的 1.10 V 可能無法開機。

**寫入 BIOS** 按鈕預設鎖定，需在「設定」中開啟「專家模式」解鎖（要求主機板支援 `AMD_ACPI` 介面）。寫入後需重新啟動並完成記憶體訓練，再核對實際生效值。僅查看 SPD 或編輯目標參數時無需開啟專家模式。

#### PMIC 高電壓開啟條件

在 `DRAM VDD` 上方點選「ACPI 記憶體高壓」，可查看目前狀態和解鎖條件。滿足以下**任意一項**即可解鎖 ACPI 高壓請求。

1. **EXPO 高電壓旗標**（`SPD[0x347] bit 0 = 1`）。
2. **記憶體 PMIC** 在 AGESA APCB 白名單內。
3. **BIOS 電壓步進**已設定為 `10 mV`。進入 `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`，將 `VDD Stepping Control` 和 `VDDQ Stepping Control` **兩項都設為 `10 mV`**。

> [!IMPORTANT]
> **顯示「已解鎖」不代表目標電壓已生效。** 通過第 3 種方式解鎖後，主機板廠商白名單之外的 PMIC 仍可能拒絕高壓寫入。重新啟動後請核對主機板回讀的 `DRAM VDD` 和 `DRAM VDDQ` 是否與目標值一致。
>
> 軟體對這兩項電壓的寫入上限為桌上型電腦 `1.65 V`、筆記型電腦 `1.50 V`。這些上限不代表推薦電壓。若 ACPI 寫入失敗，請參閱[使用指南中的 ACPI 記憶體高壓說明](https://lengmo23.github.io/RyzenPboStudio/#acpi-dram-high-voltage)。

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="記憶體超頻頁面中的目前值與目標值"><br><b>記憶體超頻</b>：對比目前值與目標值，編輯頻率、時序、電壓和訊號參數並寫入 BIOS。</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="按插槽查看 DDR5 SPD 詳細資料"><br><b>SPD 詳細資料</b>：按插槽查看顆粒、PMIC 供電與感測器、JEDEC 基礎時序和 EXPO / XMP 檔位。</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="ACPI 記憶體高壓解鎖條件"><br><b>ACPI 記憶體高壓</b>：檢測目前電壓上限與三項解鎖條件的命中狀態。</td>
</tr>
</table>

## 相容性

需要 **Windows 10 / 11 x64** 和系統管理員權限。具體可用功能取決於處理器型號、主機板與 BIOS，以程式實際檢測結果為準。

主流 Ryzen 5000 / 7000 / 9000 系列處理器的 PM Table 已完成適配。若部分行動平台、新型號或新版本 AGESA 出現功耗、電壓或頻率讀數異常或缺失，可附 `logs\` 記錄與 CPU、主機板、BIOS 資訊透過 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 或 QQ 群回饋適配。也可以附上「執行日誌」頁「匯出 PM Table」產生的 CSV。

| 功能 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| 逐核 CO、PPT / TDC / EDC | 支援 | 支援 | 支援 |
| 修改 Fmax | — | 支援 | 支援 |
| Curve Shaper | — | — | 支援 |
| CPPC 核心排名 | 需在 BIOS 開啟 CPPC | 支援 | 支援 |

<a id="qq-group"></a>

## 💬 交流與回饋

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 群 1132124359](<https://img.shields.io/badge/QQ%20%E7%BE%A4-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

遇到程式錯誤或有功能建議，歡迎在 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 提交回饋。使用時有疑問，或想分享 Ryzen 調參經驗和壓測結果，可以點選加入 [QQ 群 **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6)，也可以在 QQ 中搜尋群號申請加入。

回饋問題時，請盡量附上程式版本、CPU 型號、主機板型號、BIOS 版本和重現步驟。如果有報錯截圖或記錄，發送前請先遮擋個人資訊。

## 🔧 從原始碼建置

<details>
<summary>查看 .NET 8 SDK 建置命令</summary>

在儲存庫根目錄打開 PowerShell，執行以下命令。

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

輸出目錄為 `publish\`，執行時需要 .NET 8 桌面執行階段。建置腳本會從儲存庫根目錄複製本地已有的 `y-cruncher v0.8.7.9547b\`、`PawnIO_setup.exe` 和 `dram-presets\`。缺少這些檔案時會跳過對應步驟。需要完整工具包時可直接下載發行版。

</details>

## 🙏 作者與致謝

由 [@lengmo23](https://github.com/lengmo23)（[冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)）開發，記憶體超頻功能由 [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/)（Cat-girl-memoryOC）聯合開發。

### 第三方元件

| 項目 | 用途 |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Ryzen SMU 存取與參數讀寫 |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | SMU 命令和 PM Table 配置參考 |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | 提供 `inpoutx64.dll` |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | 壓力測試引擎，版權歸 Alexander J. Yee 所有 |
| [PawnIO](https://pawnio.eu) | 硬體存取所需的核心驅動程式 |

## ⭐ Star 趨勢

如果 AMD Ryzen PBO Studio 幫你節省了調參的時間，歡迎在 [GitHub](https://github.com/lengmo23/RyzenPboStudio) 上點亮 Star，讓更多 Ryzen 玩家發現它。

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio 的 GitHub Star 增長趨勢" width="100%">
  </picture>
</a>

## 📄 授權條款

Copyright © 2026 [@lengmo23](https://github.com/lengmo23)。本項目按 [GPL-3.0](../LICENSE) 發布，不提供任何擔保。第三方元件遵循各自的授權，詳見[第三方聲明](../THIRD-PARTY-NOTICES.txt)。
