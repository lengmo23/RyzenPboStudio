<div align="center">

# AMD Ryzen PBO Studio

**AMD Ryzen 5000・7000・9000 シリーズ向けの Windows 用調整・安定性テストツール**

[![最新バージョン](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%E6%9C%80%E6%96%B0%E3%83%90%E3%83%BC%E3%82%B8%E3%83%A7%E3%83%B3&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![ダウンロード](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%E3%83%80%E3%82%A6%E3%83%B3%E3%83%AD%E3%83%BC%E3%83%89&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![ライセンス](https://img.shields.io/badge/%E3%83%A9%E3%82%A4%E3%82%BB%E3%83%B3%E3%82%B9-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · **日本語** · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[最新版をダウンロード](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [使い方](https://lengmo23.github.io/RyzenPboStudio/en/) · [MCP サーバー](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio では、コアごとに Curve Optimizer（CO）を調整し、周波数や温度、消費電力をリアルタイムで確認しながら、y-cruncher で安定性を検証できます。エラーが出たスレッドから物理コアを特定し、CO の調整と再テストを自動化できます。

DDR5 の SPD 情報や EXPO / XMP プロファイルの確認に加え、対応マザーボードではメモリの周波数、タイミング、電圧を調整できます。

Claude Code や Codex などの AI エージェントを接続し、テストや調整を任せることもできます。詳しくは [AI によるチューニング（MCP）](#mcp)をご覧ください。

![PBO 調整とリアルタイム監視](../docs/images/pbo-tuning.png)

## 📦 ダウンロード

[GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) の下部にある **Assets** を開き、ファイル名の末尾で選択してください：

| ファイル名の末尾 | 対象 | 同梱内容 |
| --- | --- | --- |
| **`-net8contained.zip`**（初心者向け） | .NET 8 の有無が不明、または展開後すぐに使いたい | 本体 + .NET 8 ランタイム + y-cruncher + PawnIO インストーラー |
| **`-lite.zip`** | [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) を導入済み、軽量版がよい | 本体 + y-cruncher + PawnIO インストーラー（ランタイムなし） |
| **`-update.zip` / `-net8patch-*.zip`** | **アプリの自動更新用** | 本体の更新ファイルのみ（y-cruncher 等のツールなし） |

> [!WARNING]
> PBO やメモリ設定の変更は、計算エラー、ブルースクリーン、再起動、データ損失の原因になります。メモリトレーニングに失敗すると起動できない場合があります。作業を保存し、BIOS への書き込み前に設定値とマザーボードの復旧手順を確認してください。

1. アーカイブを**すべて展開**し、`AMD Ryzen PBO Studio.exe` を管理者として実行します。
2. 案内が表示されたら付属の [PawnIO](https://pawnio.eu) ドライバーをインストールします。「PBO 調整」で各コアの周波数、CO、消費電力を確認します。
3. 初回テストの前に現在の CO / CS や FMax などの値を控えておきます。「安定性テスト」に切り替え、必要に応じて「電圧調整」でコア別 CO の初期値を生成し、CO / CS を整えてから手動モードと全コアを選び、項目を選択して開始します。
4. 実行ログで各周の結果を確認します。すべて合格すると最終 CO が `profiles\final_offsets.txt` に保存されます。結果は選択した負荷に限られます。起動時の PBO 自動適用を有効にする前に、普段使うアプリでも確認してください。

<a id="mcp"></a>

## 🤖 AI によるチューニング（MCP）

バージョン 4.1.0 から、MCP 経由で AI にオーバークロックを任せられるようになりました。[RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP) を使うと、Claude Code、Codex、Cursor などの AI エージェントがモニター値の読み取り、安定性テストの実行、CO / CS / PBO の調整、メモリ目標値の入力を行えます。

1. **インストール**：PC でコマンドを実行できる AI エージェントに次の文を送ると、自動でインストールされます。手動で行う場合は [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) からパッケージをダウンロードし、[インストールガイド（英語）](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md)に従ってください。

   ```text
   リポジトリのインストールガイドに従って RyzenPboStudio-MCP をインストールしてください: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **許可**：本アプリの「設定」で「MCP 制御」をオンにし、AI エージェントを再起動します。
3. **開始**：「CPU の現在の状態を見せて」「CPU をオーバークロックして」「メモリをオーバークロックして」のように、やりたいことを伝えます。

「MCP 制御」は既定でオフで、この PC からの接続だけを受け付けます。1 回の書き込みで下げられる CO / CS は最大 `5` で、PBO の値にも上限があります。電圧調整は CO を段階的に自動で下げるため、下げ幅がさらに大きくなることがあります。**メモリ設定を BIOS に書き込めるのはユーザーだけです。** AI が開始したテストがフリーズで中断した場合、自動では再開されません。続行するか AI に任せるかを選択します。

> [!IMPORTANT]
> **AI が常に正しいとは限りません。** AI が示す設定値や結論は参考情報です。ストレステストと普段の使用での実際の安定性を基準に判断してください。エラー、ブルースクリーン、再起動が発生したら、直前の安定した設定に戻してください。メモリ設定を BIOS に書き込む前に、すべての値をご自身で確認してください。

## ✨ 主な機能

### コア別の調整と監視

- **PBO 調整** — コア別 CO、PPT、TDC、EDC、対応機種では FMax を調整できます。Ryzen 9000 の Curve Shaper（CS）では周波数 5 段階と温度 3 段階の組み合わせごとにオフセットを指定できます。CO、CS、PBO の各カードは別ウィンドウで開けます。
- **シングルコア測定** — 各コアの周波数、実効周波数、Core VID を順番に測定します。
- **電圧調整** — **中核機能。** CCD ごとに基準コアと同周波数での電圧差を比較し、CO の候補をエディターに入力します。自動保存されないため、電圧調整後は必ず負荷テストで CO の安定性を検証してください。
- **HTFmax テストとコア別周波数制限** — 温度上昇に伴う周波数上限の変化を確認し、コアごとに上限を設定できます。

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="HTFmax テスト曲線"><br><b>HTFmax テスト</b>：温度上昇時の周波数上限カーブを記録し、記録専用モードや CSV エクスポートに対応します。</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="コア別周波数制限設定"><br><b>コア別周波数制限</b>：CCD ごとに各コアの CPPC MaxPerf 上限を校正・微調整でき、起動時の自動適用にも対応します。</td>
</tr>
</table>

#### 電圧調整の 5 つの手順

電圧調整のボタンをクリックして開始 CO を選ぶと、次の手順が自動で実行されます。

1. **開始 CO の統一**：全コアの CO を同じ開始値に揃えます。CS は変更しません。
2. **単コア測定**：各コアのクロックと電圧を測定します。CCD ごとに、CPPC 最上位コアのうち同クロックで最も電圧の低いコアを基準コアにします。
3. **電圧アライメント**：同じクロックに換算して電圧を比較し、基準コアより 5 mV を超えて高いコアの CO を段階的に下げます。1 ラウンドごとに CCD を再測定し、最大 8 ラウンド繰り返します。
4. **クロックアライメント**：クロックが上がらなくなるまで、CCD 全体の CO を 1 ラウンドにつき 4 段階ずつ下げます。先に FMax に達した場合は、電圧を下げるためさらに 3 ラウンド続けます。その後、正常に測定できた最も低い CO から 2 段階戻します。続いて全コアを再測定し、最速コアより 15 MHz を超えて低いコアを個別に微調整します。効果のない変更は取り消します。
5. **電圧の再アライメント**：CO 1 段階あたりの電圧変化はコアごとに異なるため、手順 4 の後は電圧差が再び広がります。そこで、下げた CO で手順 3 を繰り返します（CCD ごとに最大 4 ラウンド）。

計算エラーが出たコアは、最後に正常だった CO に戻し、それ以上は下げません。途中で停止した場合は、その時点の CO を維持します。

### コア別・CCD 別の負荷テスト

全コア、任意のコア、単一の CCD、または CCD ごとの順次実行を選べます。**順次テスト**の使用をおすすめします。

| 方式 | 実行内容とカスタマイズ | 既定設定と目安時間 |
| --- | --- | --- |
| **単項目テスト** | y-cruncher の 8 種の負荷テスト（`BKT`、`BBP`、`SFTv4`、`SNT`、`SVT`、`FFTv4`、`N63`、`VT3`）および `YC018`（メモリ重視の Pi 5b / 10b ベンチ、全コア固定）から 1 つを選択。周回数と 1 周の時間を設定可能。 | `VT3` 10 周、1 周 2 分（約 20 分）。`YC018` は環境により変動 |
| **順次テスト（初心者向け）** | 各項目の全周回を順番に完了。項目リスト・周回数・各周の時間をカスタマイズ可能。 | `VT3` 20 周 → `BKT` 10 周 → `SVT` 10 周、1 周 2 分（約 80 分） |
| **組み合わせテスト** | 選択した複数項目を 1 周ごとに順番に実行。項目・総周回数・各項目の時間をカスタマイズ可能。 | 1 周 `VT3 → BKT → SVT`（各 2 分）× 10 周（1 周約 6 分、合計約 60 分） |

所要時間はテスト対象 1 組分の目安であり、エラー再試行により延びる場合があります。CCD ごとの実行では各 CCD で全工程を繰り返します。

#### エラー処理と CO 自動調整

y-cruncher がエラーを報告すると、アプリは該当する論理スレッドを対応する物理コアにマッピングします。自動モードでは影響を受けた物理コアの CO のみを設定ステップ分戻し、他のコアは変更せずに現在の周を再実行します。

| 異常ケース | 手動モード | 自動モード |
| --- | --- | --- |
| エラー発生コアを特定できた | 通知して停止し、設定を維持 | 該当する物理コアのみ CO を戻す（同一コアは 1 周につき 1 回のみ） |
| y-cruncher が異常終了し、コアを特定できない | 通知して停止し、設定を維持 | 今回のテスト対象範囲内のコアのみ CO を戻し、範囲外は維持 |

手動モードは既存設定の安定性検証に適しており、自動モードはコア別 CO の自動収束に使用します。調整ステップは `+1`～`+5`（既定 `+2`）、CO 上限は `+30` で、上限到達または調整可能なコアがなくなると自動停止します。

### 実行ログと中断後の再開

実行ログにはエラーが出たスレッド、対応する物理コア、CO の調整履歴が表示されます。ログは `logs\`、設定と進捗は `profiles\` に保存されます。

**テスト中にシステムがフリーズまたは停電した場合、再起動して Windows にサインインするとアプリが自動起動し、中断した段階から再開します。** 復旧時は有効な全 CO スロットを 1 段階戻します。手動調整で制御を引き継いだ場合は現在の手動値を維持します。

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="安定性テストの項目、コア範囲、CO 調整設定"><br><b>安定性テスト</b>：単項目・順次・組み合わせテストとコア範囲を選択でき、シングルコア測定や電圧調整も実行できます。</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="実行ログとテスト履歴"><br><b>実行ログ</b>：各周のテスト結果、エラー発生スレッドに対応する物理コア、自動 CO 調整履歴を記録します。</td>
</tr>
</table>

### DDR5 メモリのオーバークロック

スロット別に SPD、メモリチップ、JEDEC タイミング、EXPO / XMP プロファイルを確認できます。EXPO の値を反映するか、本アプリまたは Cat-girl memoryOC の設定を読み込み、周波数、タイミング、電圧を確認してからエクスポートします。デスクトップでは、EXPO / XMP の入力時に CPU VDDIO も 1.40 V に設定されます。プロファイルにはこの項目がなく、マザーボード既定の 1.10 V では起動しないことがあるためです。

**BIOS への書き込み**ボタンは既定でロックされており、設定画面でエキスパートモードを有効にして解除します（マザーボードの `AMD_ACPI` 対応が必要）。再起動後、メモリトレーニングが完了したら実際の値を確認してください。SPD の閲覧や目標値の編集にはエキスパートモードは不要です。

#### PMIC の高電圧を有効にする条件

`DRAM VDD` の上にある ACPI メモリ高電圧の表示をクリックすると状態を確認できます。次の**いずれか 1 つ**で ACPI の高電圧要求が可能になります。

1. EXPO 高電圧フラグ（`SPD[0x347] bit 0 = 1`）。
2. メモリの PMIC が AGESA APCB の許可リストに登録済み。
3. BIOS の `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` で `VDD Stepping Control` と `VDDQ Stepping Control` の**両方**を `10 mV` に設定。

> [!IMPORTANT]
> **ロック解除後も設定電圧が反映されるとは限りません。** 方法 3 ではマザーボードメーカーの許可リスト外の PMIC が要求を拒否する場合があります。再起動後にマザーボードの `DRAM VDD` と `DRAM VDDQ` の読み取り値を目標値と照合してください。
>
> 書き込み上限はデスクトップで `1.65 V`、ノート PC で `1.50 V` です。推奨値ではありません。失敗時は [ACPI 高電圧ガイド](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage) をご覧ください。

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="DDR5 メモリオーバークロックの現在値と目標値"><br><b>メモリ OC</b>：現在値と目標値を比較しながら、周波数・タイミング・電圧・信号設定を編集して BIOS へ書き込みます。</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="スロット別の DDR5 SPD 詳細"><br><b>SPD 詳細</b>：スロットごとにメモリチップ、PMIC センサー、JEDEC タイミング、EXPO / XMP プロファイルを確認します。</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="ACPI メモリ高電圧の解除条件"><br><b>ACPI 高電圧</b>：現在の電圧上限と 3 つのロック解除条件の達成状況を確認します。</td>
</tr>
</table>

## 対応環境

**Windows 10 / 11 x64** と管理者権限が必要です。利用できる機能は CPU、マザーボード、BIOS に応じて実行時に判定されます。

主要な Ryzen 5000 / 7000 / 9000 シリーズの PM Table に対応しています。一部のモバイルプラットフォーム、新型番、または新しい AGESA で消費電力・電圧・周波数の読み取りに異常や欠損がある場合は、`logs\` のログと CPU・マザーボード・BIOS 情報を添えて [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) または QQ グループまでご報告ください。「実行ログ」の「PM Table を書き出す」で作成した CSV も添付できます。

| 機能 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| コア別 CO, PPT / TDC / EDC | 対応 | 対応 | 対応 |
| FMax 変更 | — | 対応 | 対応 |
| Curve Shaper | — | — | 対応 |
| CPPC コア順位 | BIOS で CPPC を有効化 | 対応 | 対応 |

<a id="qq-group"></a>

## 💬 交流とフィードバック

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

不具合報告や機能要望は [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) へ。質問や設定例、テスト結果の共有には [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) に参加するか、QQ でグループ番号を検索してください。

アプリのバージョン、CPU、マザーボード、BIOS バージョン、再現手順を添え、画像やログの個人情報は伏せてください。

## 🔧 ソースからビルド

<details>
<summary>.NET 8 SDK · PowerShell</summary>

リポジトリのルートで PowerShell から実行します。

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

出力先は `publish\` で、実行には .NET 8 Desktop Runtime が必要です。ルートにある `y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\` をコピーし、存在しない項目はスキップします。ツール一式はリリース版に含まれます。

</details>

## 🙏 作者と謝辞

開発は [@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/))、メモリのオーバークロック機能は [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC) との共同開発です。

### サードパーティ製コンポーネント

| プロジェクト | 用途 |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Ryzen SMU アクセスとパラメーターの読み書き |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | SMU コマンドと PM Table 構成の参考資料 |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | `inpoutx64.dll` の提供 |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | 負荷テストエンジン © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | ハードウェアアクセス用カーネルドライバー |

## ⭐ スター数の推移

調整時間の短縮に役立ったら、ほかの Ryzen ユーザーが見つけやすいよう [GitHub](https://github.com/lengmo23/RyzenPboStudio) でスターを付けてください。

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · スター数の推移" width="100%">
  </picture>
</a>

## 📄 ライセンス

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). [GPL-3.0](../LICENSE) の下で無保証で配布しています。各コンポーネントには個別のライセンスが適用されます。[サードパーティに関する表記](../THIRD-PARTY-NOTICES.txt) をご覧ください。
