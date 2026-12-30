<div align="center">

# AMD Ryzen PBO Studio

**適用於 AMD Ryzen 5000、7000 和 9000 系列的 Windows 調校與穩定性測試工具**

[![最新版本](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![下載量](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%E4%B8%8B%E8%BC%89%E9%87%8F&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![授權條款](https://img.shields.io/badge/%E6%8E%88%E6%AC%8A%E6%A2%9D%E6%AC%BE-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · **繁體中文** · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[最新版本下載](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [使用指南](https://lengmo23.github.io/RyzenPboStudio/) · [MCP 服務](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio 支援逐核調校、y-cruncher 穩定性測試及錯誤核心定位。搭配相容的主機板，可檢視 DDR5 記憶體模組資訊，並設定待寫入 BIOS 的記憶體參數。

[安裝與啟動](#start) · [AI 調校](#mcp) · [PBO](#pbo) · [電壓對齊](#alignment) · [穩定性測試](#stability) · [DDR5](#ddr5)

> [!IMPORTANT]
> 近期我們發現，有人以本專案的原始碼為基礎發布修改版，但未註明原作者。我們歡迎大家繼續開發，也歡迎你為自己的修改署名。**重新散布時，請保留原作者署名及著作權聲明。** [重新散布說明與署名範例](#attribution)

<a id="start"></a>

## 📦 下載與首次啟動

[GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) 的 **Assets** 提供兩種首次安裝用的壓縮檔，均包含主程式、y-cruncher 和 PawnIO 安裝程式。

- **`-net8contained.zip`** 內含 .NET 8，適用於尚未安裝執行階段或版本不明的系統。
- **`-lite.zip`** 檔案較小，適用於已安裝 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) 的系統。

`-update.zip` 和 `-net8patch-*.zip` 供程式自動更新使用，不含工具。

完整解壓縮後，以系統管理員身分執行 `AMD Ryzen PBO Studio.exe`。系統缺少 [PawnIO](https://pawnio.eu) 驅動程式時，經使用者確認後才會安裝隨附的驅動程式。調校前應記錄目前的 CO、CS 和 Fmax 值。

> [!WARNING]
> 調整 PBO 或記憶體參數可能導致運算錯誤、藍色畫面、重新啟動或資料遺失。記憶體訓練失敗可能導致無法開機。測試前應儲存工作，寫入 BIOS 前須核對目標值並確認主機板的復原程序。

<a id="mcp"></a>

## 🤖 AI 調校（MCP）

自 4.1.0 版起，AMD Ryzen PBO Studio 支援透過 MCP 進行 AI 調校。搭配 [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)，Claude Code、Codex、Cursor 等 AI 助手可讀取監控資料、執行穩定性測試、調整 CO / CS / PBO，並填入記憶體目標值。

1. **安裝**　具備本機命令執行權限的 AI 助手可依下列指令安裝 MCP 服務。手動安裝所需的套件可從 [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) 下載，安裝程序詳見[中文說明](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/zh-CN/installation.md)。

   ```text
   依照下列儲存庫的安裝說明，在本機安裝 RyzenPboStudio-MCP。 https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **授權**　在程式的「設定」中啟用「MCP 控制」後，重新啟動 AI 助手。
3. **操作範圍**　AI 助手可依指令查詢 CPU 狀態、調校 CPU 超頻參數，或填入記憶體超頻目標值。

「MCP 控制」預設關閉，僅接受本機連線。AI 單次寫入可將 CO 或 CS 調低最多 `5`，PBO 參數亦設有上限。電壓對齊會分次自動調低 CO，累計調整幅度可能超過此限制。**記憶體設定僅限使用者手動寫入 BIOS。** 由 AI 啟動的測試因當機中斷後，程式會暫停自動續跑，待使用者選擇繼續測試或「交給 AI」。

> [!IMPORTANT]
> **AI 提供的參數與分析結果僅供參考。** 穩定性須以壓力測試及日常使用情況為準。若發生運算錯誤、藍色畫面或異常重新啟動，應還原至上一次穩定的設定。記憶體設定寫入 BIOS 前，使用者須逐項核對數值。

<a id="pbo"></a>

## ✨ PBO 調校與即時監控

**PBO 調參** 頁面可比較相同負載下各核心的運作狀態。頂端顯示功耗、電流和溫度。各 CCD 面板分別列出每個核心的頻率、有效頻率（**EFF**）、Curve Optimizer（**CO**）和 Core VID。

下方的設定卡片支援逐核調整 CO，並可依平台支援情況修改 PPT、TDC、EDC 和 Fmax。Ryzen 9000 的 Curve Shaper（**CS**）支援依五個頻率區間與三個溫度區間的組合設定偏移值。各卡片均可在獨立視窗中開啟。

*畫面截圖採用範例資料，點選圖片可檢視原圖。*

[![PBO 調校與即時監控](../docs/images/pbo-tuning.png)](../docs/images/pbo-tuning.png)

<details>
<summary>HTFmax 測試 · 溫度與頻率上限的關係</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/)（High-Temperature Fmax）是部分 Ryzen 處理器的高溫加速頻率上限，會隨 CPU 溫度升高而降低。下圖的模擬曲線中，**Freq Limit** 從約 64 °C 起持續低於 **Fmax**，程式據此估算 HTFmax 的介入溫度。

點選 **Freq Limit** 可檢視 CPU 溫度與頻率上限的關係曲線。**僅記錄** 模式會在目前的工作負載下記錄曲線，不會增加額外負載。測量結果可匯出為 CSV，供多次測試比對。

[![溫度與頻率上限曲線](../docs/images/htfmax-test.png)](../docs/images/htfmax-test.png)

</details>

<details>
<summary>逐核限頻 · CCD 與個別核心的頻率上限</summary>

CCD 名稱旁的 **逐核限頻** 可校準該 CCD 的目標頻率，或逐核微調 CPPC MaxPerf。啟用 **開機自啟限頻** 後，程式會在登入時套用已儲存的限制。

[![逐核限頻設定](../docs/images/per-core-limit.png)](../docs/images/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ 單核測量與電壓對齊

**穩定性測試** 頁面的 **單核測量** 會依目前的 CO 設定，逐核測量頻率、有效頻率和 Core VID。**電壓對齊** 以指定的 CO 起始值為基準，直接調整 CPU 的 CO，以縮小各核心在相同頻率下的電壓差。完成後，程式會將結果填入編輯器。**結果須經穩定性測試驗證後再手動儲存。**

[![「穩定性測試」頁右側的「電壓對齊」分頁，顯示「單核測量」和「電壓對齊」按鈕](../docs/images/alignment-entry.png)](../docs/images/alignment-entry.png)

### CO 自動調整流程

1. **初始 CO 設定**　所有核心採用相同的 CO 起始值，CS 保持不變。起始值為負時，程式會先在 CO 0 下進行預設電壓測量，作為對齊前的對照資料。
2. **單核測量**　程式逐核測量頻率與電壓，並從各 CCD 內 CPPC 分數最高的核心中，選取同頻電壓最低者作為基準核心。
3. **電壓對齊**　同頻電壓高於基準核心超過 5 mV 時，程式會逐步調低該核心的 CO。每輪調整後重新測量該 CCD，最多執行 8 輪。
4. **頻率對齊**　程式以 CCD 為單位，每輪將 CO 調低 4 檔，直到頻率不再提升。若先達到 Fmax，則再執行 3 輪以降低電壓。接著從測量正常的最低 CO 回調 2 檔，並複測全部核心。若個別核心的頻率比最快核心低逾 15 MHz，程式會單獨微調該核心，未提升頻率的調整會予以撤銷。
5. **電壓複調**　各核心每檔 CO 對應的電壓變化不同，頻率對齊後的電壓差可能再次擴大。程式會以第 4 步調整後的 CO 重複第 3 步，每個 CCD 最多執行 4 輪。

若發生計算錯誤，程式會將該核心的 CO 還原至上一次測量正常的值，並停止下調。中途停止時，程式會保留當時的 CO。

<details>
<summary>電壓對齊圖表與結果表格</summary>

**圖表** 依 CCD 比較對齊前後的測量結果。綠色區域表示與基準核心的同頻電壓差在 ±5 mV 以內。圖中除基準核心外，7 個核心中有 6 個位於此範圍內，C05 因計算錯誤而停止調整。

[![電壓對齊獨立視窗，依 CCD 顯示頻率變化、±5 mV 目標範圍和最終 CO，使用範例資料](../docs/images/voltage-alignment.png)](../docs/images/voltage-alignment.png)

**結果表格** 列出各核心的頻率、電壓、電壓差和最終 CO。執行單核測量期間或取消對齊後，程式仍會保留上次完成的圖表。

[![各核心在電壓對齊前後的測量值、最終 CO 與狀態](../docs/images/alignment-table.png)](../docs/images/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 穩定性測試與核心統計

**手動模式** 用於驗證現有設定，發生錯誤時會停止測試並保留原有 CO。**自動模式** 會調高受影響核心的 CO 並重新測試。初次測試建議選用 **順序測試** 和 **全部核心**。測試範圍也可限定為指定核心或單一 CCD，或依序測試各個 CCD。

**核心統計** 分別記錄「本核錯誤」與「隨組回退」次數。選取核心後可檢視每次 CO 回退的時間、測試項目和輪次。圖中 C05 發生 4 次本核錯誤及 1 次隨組回退，共 5 次，每次 `+2`，CO 由 `−26` 調整為 `−16`。`?` 表示尚未確認變更是否生效。

[![穩定性測試中的核心統計及 C05 的 CO 回退軌跡](../docs/images/stability-test.png)](../docs/images/stability-test.png)

<details>
<summary>執行日誌 · 錯誤執行緒與 CO 調整記錄</summary>

**核心統計** 中的時間可用於比對 **執行日誌** 的對應記錄。圖中 y-cruncher 回報的邏輯執行緒 10 對應至該 CPU 的實體核心 05，其 CO 由 `−26` 調整為 `−24`。

[![執行記錄及測試記錄](../docs/images/logging.png)](../docs/images/logging.png)

</details>

<details>
<summary>測試方式與預設執行時間</summary>

| 測試方式 | 執行流程與可調整項目 | 預設設定與預估時間 |
| --- | --- | --- |
| **單項測試** | 從 y-cruncher 的 8 項壓力測試（`BKT`、`BBP`、`SFTv4`、`SNT`、`SVT`、`FFTv4`、`N63`、`VT3`）及 `YC018`（以記憶體為主的 Pi 5b / 10b 基準測試，固定使用全部核心）中選擇 1 項，可自訂輪數與每輪時間。 | `VT3` 10 輪，每輪 2 分鐘（約 20 分鐘）。`YC018` 的時間取決於硬體配置。 |
| **順序測試** | 依序完成各項目的全部輪次，可自訂測試項目、各項輪數與每輪時間。 | `VT3` 20 輪 → `BKT` 10 輪 → `SVT` 10 輪，每輪 2 分鐘（約 80 分鐘） |
| **組合測試** | 每輪依序執行所有指定項目，全部完成後計為 1 輪。可自訂測試項目、總輪數與各項目每輪的執行時間。 | 每輪 `VT3 → BKT → SVT`（各 2 分鐘），共 10 輪（每輪約 6 分鐘，共約 60 分鐘） |

預估時間以單一測試範圍為準，因錯誤而重新測試時，實際時間可能延長。逐一測試 CCD 時，各 CCD 均會執行完整流程。

</details>

<details>
<summary>自動模式下的 CO 回退規則</summary>

程式會將發生錯誤的邏輯執行緒對應至實體核心。每個受影響的核心每輪最多回退一次，預設為 `+2`，可調整為 `+1` 至 `+5`。若出錯核心的 CO 已達 `+30`，或整組核心均無法再回退，程式會停止測試。

| 異常情況 | 手動模式 | 自動模式 |
| --- | --- | --- |
| 可定位出錯核心 | 顯示錯誤並停止測試，保留原設定 | 僅回退受影響的實體核心，同一核心每輪最多回退一次 |
| y-cruncher 異常結束且無法定位核心 | 顯示錯誤並停止測試，保留原設定 | 僅回退目前測試範圍內的核心，範圍外的核心保持不變 |

</details>

### 測試結果與中斷復原

所有輪次通過後，最終 CO 記錄於 `profiles\final_offsets.txt`。測試結果僅適用於實際執行的負載。啟用開機自動套用 PBO 前，應先驗證日常應用程式的穩定性。完整日誌存放於 `logs\`，設定與測試進度存放於 `profiles\`。

當機或斷電後，程式可在再次登入 Windows 時從中斷的階段繼續測試。復原時通常會將 **所有已啟用核心** 的 CO 調高一檔。若使用者已在測試停止期間手動接管 CO，則保留手動設定值。由 AI 啟動的測試須待使用者選擇復原方式。

<a id="ddr5"></a>

## 💾 DDR5 記憶體超頻

**記憶體超頻** 頁面的 **目前** 與 **目標** 兩欄並列顯示頻率、時序、電壓與訊號設定，供調整前比對。目標欄以橫線標示唯讀項目。圖中 tREFI 的讀數為 `65535`，未提供輸入欄位。

[![記憶體超頻頁面中的目前值與目標值](../docs/images/memory-oc.png)](../docs/images/memory-oc.png)

<details>
<summary>SPD 詳情 · 記憶體模組與設定檔</summary>

各插槽的 SPD 資訊包含記憶體顆粒、JEDEC 時序及 EXPO / XMP 設定檔，另可檢視 PMIC 讀數。檢視 SPD 與編輯目標值均無須啟用專家模式。

[![按插槽查看 DDR5 SPD 詳細資料](../docs/images/spd-details.png)](../docs/images/spd-details.png)

</details>

目標值可由 EXPO / XMP 填入，也可從本程式或 Cat-girl memoryOC 的設定檔匯入。核對數值後可匯出設定檔備份。桌上型電腦載入 EXPO / XMP 時，程式會一併將 CPU VDDIO 填為 `1.40 V`。EXPO / XMP 設定檔未包含此項目，部分系統若沿用主機板預設的 `1.10 V`，可能無法開機。

<details>
<summary>ACPI 記憶體高壓 · 電壓上限與解鎖條件</summary>

**DRAM VDD** 上方的 **ACPI 記憶體高壓** 可顯示硬體符合的解鎖條件。符合下列任一條件時，可透過 ACPI 提出高電壓要求。

1. **EXPO 高電壓旗標**（`SPD[0x347] bit 0 = 1`）。
2. **記憶體 PMIC** 在 AGESA APCB 白名單內。
3. **BIOS 電壓步進**　步進值為 `10 mV`。`AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` 下的 `VDD Stepping Control` 與 `VDDQ Stepping Control` **均設為 `10 mV`**。

[![ACPI 記憶體高壓解鎖條件](../docs/images/acpi-hv.png)](../docs/images/acpi-hv.png)

> [!IMPORTANT]
> **「已解鎖」僅表示符合高電壓要求條件。** 透過第 3 種方式解鎖後，未列入主機板廠商白名單的 PMIC 仍可能拒絕高壓寫入。重新啟動後須核對主機板讀回的 `DRAM VDD` 和 `DRAM VDDQ` 是否與目標值一致。
>
> 兩項電壓的軟體寫入上限為桌上型電腦 `1.65 V`、筆記型電腦 `1.50 V`。上述上限不代表建議電壓。ACPI 寫入失敗時的處理方式詳見[使用指南中的 ACPI 記憶體高壓說明](https://lengmo23.github.io/RyzenPboStudio/#acpi-dram-high-voltage)。

</details>

**寫入 BIOS** 需主機板支援 `AMD_ACPI`，並啟用 **設定 → 專家模式**。確認寫入前須逐一核對目標值。電腦重新啟動並完成記憶體訓練後，須比對實際讀數與目標值。

## ✅ 相容性

執行環境須為 **Windows 10 / 11 x64**，並具備系統管理員權限。可用功能取決於處理器型號、主機板與 BIOS，以程式實際偵測結果為準。

程式支援主流 Ryzen 5000 / 7000 / 9000 系列處理器的 PM Table。若部分行動平台、新型號或新版 AGESA 出現功耗、電壓或頻率讀數異常或缺漏，可透過 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 或 QQ 群回報，並附上 `logs\` 中的記錄、CPU 與主機板型號及 BIOS 版本。另可附上「執行日誌」頁面「匯出 PM Table」產生的 CSV 檔案。

| 功能 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| 逐核 CO、PPT / TDC / EDC | 支援 | 支援 | 支援 |
| 修改 Fmax | — | 支援 | 支援 |
| Curve Shaper | — | — | 支援 |
| CPPC 核心排名 | 需在 BIOS 開啟 CPPC | 支援 | 支援 |

<a id="qq-group"></a>

## 💬 技術交流與問題回報

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 群 1132124359](<https://img.shields.io/badge/QQ%20%E7%BE%A4-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

[GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 用於回報程式錯誤及提交功能建議。[QQ 群 **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) 提供操作問題討論、Ryzen 調校經驗及穩定性測試結果交流，可透過連結或在 QQ 搜尋群組編號申請加入。

### 問題回報與診斷資訊

請透過[英文問題回報表單](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml)提交與故障相關且可取得的資訊。無法確認的項目請標註為「未知」。

- **執行環境**　程式版本、Windows 版本、CPU 型號與 Stepping、主機板型號、BIOS 與 AGESA 版本。
- **目前設定**　CO、CS、Fmax、PPT、TDC、EDC、Scalar、BCLK 及相關記憶體參數。
- **故障說明**　重現步驟、預期結果與實際結果、發生時間及頻率。
- **診斷附件**　相關截圖、本次故障或測試的完整日誌、原始錯誤訊息及例外狀況的堆疊追蹤。
- **監控與相容性問題**　如有相關資料，請附上「執行日誌 → 匯出 PM Table」產生的 CSV 檔案。
- **穩定性測試問題**　測試計畫、受測核心範圍、逐核統計及 CO 回退記錄。

**AI 輔助回報**　AI 應主動彙整可取得的相關診斷資訊、原始錯誤訊息及發生時的情境，列出已執行的排查步驟與驗證結果，並區分實測結果與推測。

上傳前須核對回報內容及附件，移除個人資訊、裝置序號、帳戶名稱等敏感資料。AI 須先向使用者展示待提交的內容與附件，經使用者確認後方可上傳或提交。

## 🔧 原始碼建置

<details>
<summary>.NET 8 SDK 建置命令</summary>

下列命令適用於在儲存庫根目錄執行的 PowerShell 工作階段。

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

輸出目錄為 `publish\`，執行時需要 .NET 8 桌面執行階段。建置指令碼會從儲存庫根目錄複製本機已有的 `y-cruncher v0.8.7.9547b\`、`PawnIO_setup.exe` 和 `dram-presets\`，缺少的項目會略過。首次安裝用的發行套件包含完整工具。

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

## ⭐ GitHub Star 數量趨勢

下圖顯示 AMD Ryzen PBO Studio 在 [GitHub](https://github.com/lengmo23/RyzenPboStudio) 上的 Star 數量變化。

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio 的 GitHub Star 增長趨勢" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 授權條款

Copyright © 2026 [@lengmo23](https://github.com/lengmo23)。本項目按 [GPL-3.0](../LICENSE) 發布，不提供任何擔保。第三方元件遵循各自的授權，詳見[第三方聲明](../THIRD-PARTY-NOTICES.txt)。

重新散布時，請保留原有的授權與免責聲明，並附上 GPL-3.0 全文。修改版須繼續採用 GPL-3.0 授權，並在顯眼處註明已修改及修改日期。若提供執行檔下載，請在下載頁面附上該版本完整對應原始碼的連結，讓使用者無須額外付費即可取得。

建議在軟體的「關於」頁面或版本說明中註明來源，可參考以下寫法。

> 本軟體以 [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio) 為基礎修改，原作者為 [@lengmo23](https://github.com/lengmo23)（冷漠OC）。
