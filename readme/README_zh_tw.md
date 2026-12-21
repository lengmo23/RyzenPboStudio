<div align="center">

# AMD Ryzen PBO Studio

**適用於 AMD Ryzen 5000、7000 和 9000 系列的 Windows 調校與穩定性測試工具**

[![最新版本](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![下載量](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%E4%B8%8B%E8%BC%89%E9%87%8F&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![授權條款](https://img.shields.io/badge/%E6%8E%88%E6%AC%8A%E6%A2%9D%E6%AC%BE-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · **繁體中文** · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[下載最新版](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [使用指南](https://lengmo23.github.io/RyzenPboStudio/)

</div>

AMD Ryzen PBO Studio 將 PBO 調校、即時監控和穩定性測試整合在同一個視窗。你可以逐核調整 Curve Optimizer（CO），觀察頻率、溫度與功耗的變化，再以 y-cruncher 驗證穩定性。偵測到出錯的執行緒時，程式可自動調整對應實體核心的 CO 並重新測試。

你也可以檢視 DDR5 記憶體的 SPD 和 EXPO / XMP 設定檔，在相容的主機板上調整記憶體頻率、時序和電壓。

![PBO 調校與即時監控](../docs/images/pbo-tuning.png)

## 📦 下載與首次執行

打開 [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest)，在 **Assets** 中按檔名結尾選擇。首次安裝的兩個壓縮包都包含 y-cruncher 和 PawnIO 安裝程式。

| 你的電腦 | 選擇這個包 |
| --- | --- |
| 不確定是否安裝過 .NET 8，或希望解壓後直接執行 | **`-net8contained.zip`**，內建執行階段 |
| 已安裝 [.NET 8 桌面執行階段（x64）](https://dotnet.microsoft.com/download/dotnet/8.0) | **`-lite.zip`**，體積更小 |

`update` 和 `net8patch` 供程式自動更新使用。

> [!WARNING]
> 調整 PBO 或記憶體參數可能導致運算錯誤、藍色畫面、重新啟動或資料遺失。記憶體訓練失敗還可能導致無法開機。測試前請儲存工作，寫入 BIOS 前請核對目標值，並確認自己了解主機板的恢復方法。

1. **完整解壓**到可寫目錄，保留 `tools` 和 `lang` 等子目錄。以系統管理員身分執行 `AMD Ryzen PBO Studio.exe`。
2. 如果程式提示缺少 [PawnIO](https://pawnio.eu)，同意後即可安裝隨附的驅動程式。進入「PBO 調參」，確認各核心的頻率、CO 和功耗讀數正常。
3. 首次測試建議先保留目前參數。在「穩定性測試」選擇「手動模式」和「全部核心」，選好測試項目，點選「開始測試」。
4. 在「執行記錄」查看每輪結果。全部通過後，可在 `profiles\final_offsets.txt` 查看最終 CO。一次通過只代表這組參數通過了本次所選負載，建議再用日常應用驗證後開啟「開機自動應用 PBO」。

## ✨ 功能一覽

### 逐核調參和監控

- **PBO 調參**　逐核編輯 CO，調整 PPT、TDC、EDC 和支援機型的 FMax。Ryzen 9000 還可用 Curve Shaper（CS）分別設定 5 個頻率檔、3 個溫度檔下的偏移。
- **單核測量**　依次測量各核心的頻率、有效頻率、VID 和 Core VID，保留原參數。
- **電壓對齊**　以每個 CCD 內的參考核心為基準，按同頻電壓差生成一組 CO，填入編輯器。結果不會自動儲存，仍需壓測驗證。
- **HTFmax 測試與逐核限頻**　查看溫度升高時頻率上限如何變化，也可以單獨限制各核心的最高頻率。

<details>
<summary>查看 HTFmax 測試與逐核限頻介面</summary>

![溫度與頻率上限曲線](../docs/images/htfmax-test.png)
![逐核限頻設定](../docs/images/per-core-limit.png)

</details>

### 按核心或 CCD 執行壓力測試

可測試全部核心，也可以自選核心、指定單個 CCD，或逐個 CCD 測試。第一次壓測建議選擇 **順序測試**，直接使用預設設定。

| 測試方式 | 如何執行 | 預設時間 |
| --- | --- | --- |
| **單項測試** | 自由勾選一個或多個測試項目，按需設定輪數和每輪時間。 | 每個項目每輪 2 分鐘 |
| **順序測試（新手推薦）** | 先跑完 VT3 的 20 輪，再跑 BKT 10 輪，最後跑 SVT 10 輪。 | 每輪 2 分鐘，共約 80 分鐘 |
| **組合測試** | 每輪依次執行 VT3 → BKT → SVT，三個項目都跑完算一輪，共 10 輪。 | 每項 2 分鐘，每輪約 6 分鐘，共約 60 分鐘 |

以上總時間按一個測試範圍估算，不含項目切換和報錯重測。選擇逐個 CCD 測試時，每個 CCD 都會執行一遍完整流程。

#### 壓測報錯後，哪些核心會變？

比如你給所有核心設了 `-20` 的 Curve Optimizer（CO），跑到第 8 輪時，y-cruncher 報錯。程式會把報錯的邏輯執行緒對應到實體核心。假設只有核心 3 出錯，自動模式會按預設步長把它從 `-20` 調到 `-18`，其餘核心保持 `-20`，然後重跑整輪。

| 測試結果 | 手動模式 | 自動模式 |
| --- | --- | --- |
| 能定位到出錯核心 | 提示並停止，保留原參數 | 只回退出錯核心，同一實體核心只調整一次 |
| y-cruncher 崩潰，無法定位核心 | 提示並停止，保留原參數 | 回退本次測試範圍內的核心，範圍外保持不變 |

**只想驗證現有設定，選手動模式。** 希望程式在報錯後調整 CO 並重新測試，選自動模式。回退步長可選 `+1` 到 `+5`，預設為 `+2`。CO 上限為 `+30`，無法繼續回退時測試會停止。

![穩定性測試的項目、核心範圍與 CO 調整選項](../docs/images/stability-test.png)

### 查看記錄與中斷續跑

「執行記錄」會列出報錯執行緒、對應的實體核心和每次 CO 回退記錄。完整記錄儲存在 `logs\`，設定和測試進度儲存在 `profiles\`。

**如果整機當機或斷電**，重新登入 Windows 後可從中斷階段續跑。恢復時預設對所有已啟用的 CO 槽位回退一檔，若已在閒置狀態下手動接管 CO，續跑會保留手動值。

<details>
<summary>查看執行記錄</summary>

![執行記錄及測試記錄](../docs/images/logging.png)

</details>

### DDR5 記憶體超頻

按插槽查看 SPD、顆粒資訊、JEDEC 時序和 EXPO / XMP 檔位。可以從 EXPO 填入目標值，也可以匯入本程式或 Cat-girl memoryOC 的設定，核對頻率、時序、電壓後再匯出儲存。

![記憶體超頻頁面中的目前值與目標值](../docs/images/memory-oc.png)

**寫入 BIOS** 需要主機板提供相應的 `AMD_ACPI` 介面，並在「設定」中開啟「專家模式」。寫入後需重新啟動並完成記憶體訓練，再核對實際生效值。只查看 SPD 或編輯目標時無需開啟專家模式。

#### PMIC 高電壓開啟條件

在 `DRAM VDD` 上方點選「ACPI 記憶體高壓」，可查看目前狀態和解鎖條件。滿足以下**任意一項**即可解鎖 ACPI 高壓請求。

1. **EXPO 高電壓旗標**已置位（`SPD[0x347] bit 0 = 1`）。
2. **記憶體 PMIC** 在 AGESA APCB 白名單內。
3. **BIOS 電壓步進**已設定為 `10 mV`。進入 `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`，將 `VDD Stepping Control` 和 `VDDQ Stepping Control` **兩項都設為 `10 mV`**。

> [!IMPORTANT]
> **顯示「已解鎖」不代表目標電壓已生效。** 通過第 3 種方式解鎖後，主機板廠商白名單之外的 PMIC 仍可能拒絕高壓寫入。重新啟動後請核對主機板回讀的 `DRAM VDD` 和 `DRAM VDDQ` 是否與目標值一致。
>
> 軟體對這兩項電壓的寫入上限為桌上型電腦 `1.65 V`、筆記型電腦 `1.50 V`。這些上限不代表推薦電壓。若 ACPI 寫入失敗，請參閱[使用指南中的 ACPI 記憶體高壓說明](https://lengmo23.github.io/RyzenPboStudio/#acpi-dram-high-voltage)。

<details>
<summary>查看 SPD 詳細資料和 ACPI 記憶體高壓條件</summary>

![按插槽查看 DDR5 SPD 詳細資料](../docs/images/spd-details.png)
![ACPI 記憶體高壓解鎖條件](../docs/images/acpi-hv.png)

</details>

## 相容性

需要 **Windows 10 / 11 x64**、系統管理員權限和可用的 PawnIO 驅動程式。具體功能取決於處理器型號、主機板和 BIOS，以程式實際檢測結果為準。

| 功能 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| 逐核 CO、PPT / TDC / EDC | 支援 | 支援 | 支援 |
| 修改 FMax | — | 支援 | 支援 |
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
