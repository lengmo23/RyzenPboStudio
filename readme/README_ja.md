<div align="center">

# AMD Ryzen PBO Studio

**AMD Ryzen 5000・7000・9000 シリーズ向けの Windows 用調整・安定性テストツール**

[![最新バージョン](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%E6%9C%80%E6%96%B0%E3%83%90%E3%83%BC%E3%82%B8%E3%83%A7%E3%83%B3&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![ダウンロード](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%E3%83%80%E3%82%A6%E3%83%B3%E3%83%AD%E3%83%BC%E3%83%89&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![ライセンス](https://img.shields.io/badge/%E3%83%A9%E3%82%A4%E3%82%BB%E3%83%B3%E3%82%B9-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · **日本語** · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[最新版のダウンロード](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [ユーザーガイド](https://lengmo23.github.io/RyzenPboStudio/en/) · [MCP サーバー](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio は、コア別の設定調整、y-cruncher による安定性テスト、エラー発生コアの特定に対応しています。対応マザーボードでは、DDR5 モジュールの情報を参照し、BIOS に書き込むメモリ設定を編集できます。

[インストール](#start) · [AI によるチューニング](#mcp) · [PBO](#pbo) · [電圧アライメント](#alignment) · [安定性テスト](#stability) · [DDR5](#ddr5)

> [!IMPORTANT]
> 最近、本プロジェクトのソースコードを使った改変版が、原作者の名前を記載せずに配布されていることを確認しました。本プロジェクトを基にした開発を歓迎します。変更した部分にはご自身の名前を記載できます。**再配布の際は、原作者の名前と著作権表示を残してください。** [再配布の手引きと表記例](#attribution)

<a id="start"></a>

## 📦 ダウンロードと初回起動

[GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) の **Assets** には、新規インストール用のパッケージが 2 種類あります。どちらにもアプリ本体、y-cruncher、PawnIO インストーラーが含まれます。

- **`-net8contained.zip`** は .NET 8 を同梱しています。ランタイムが未導入の場合や、インストール済みのバージョンが不明な場合に適しています。
- **`-lite.zip`** は [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) がインストール済みの環境向けの軽量パッケージです。

`-update.zip` と `-net8patch-*.zip` はアプリの自動更新用です。ツールは含まれていません。

ZIP ファイルをすべて展開し、`AMD Ryzen PBO Studio.exe` を管理者として実行します。[PawnIO](https://pawnio.eu) ドライバーが未導入の場合は、確認画面での承認後に同梱のドライバーがインストールされます。設定変更前に現在の CO、CS、Fmax の値を記録しておきます。

> [!WARNING]
> PBO やメモリの設定変更により、計算エラー、ブルースクリーン、再起動、データ損失が発生する可能性があります。メモリトレーニングに失敗すると、PC が起動できなくなる場合があります。テスト前に作業内容を保存し、BIOS への書き込み前に目標値とマザーボードの復旧手順を確認する必要があります。

<a id="mcp"></a>

## 🤖 AI によるチューニング（MCP）

バージョン 4.1.0 以降では、MCP を介した AI チューニングに対応しています。[RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP) を介して、Claude Code、Codex、Cursor などの AI エージェントが監視データの取得、安定性テストの実行、CO / CS / PBO の調整、メモリの目標値の入力を行えます。

1. **インストール**　ローカル PC でコマンドを実行できる AI エージェントには、以下のインストール指示を使用できます。手動インストールには [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) の配布パッケージを使用します。手順は[インストールガイド（英語）](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md)に記載されています。

   ```text
   以下のリポジトリのインストール手順に従い、ローカル PC に RyzenPboStudio-MCP をインストールしてください。 https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **制御の許可**　アプリの「設定」で「MCP 制御」を有効にしてから、AI エージェントを再起動します。
3. **操作対象**　AI エージェントに指定できる作業には、CPU の動作状況の確認、CPU のオーバークロック設定の調整、メモリのオーバークロック目標値の入力などがあります。

「MCP 制御」は既定で無効で、ローカル PC からの接続のみ許可します。AI が 1 回の書き込みで下げられる CO または CS の幅は最大 `5` です。PBO の設定値にも上限があります。電圧アライメントでは CO を段階的に下げるため、累積の調整幅がこの上限を超える場合があります。**メモリ設定の BIOS への書き込みはユーザーの手動操作に限られます。** AI が開始したテストがフリーズで中断した場合は自動再開せず、ユーザーがテストの続行または「AI に任せる」を選択します。

> [!IMPORTANT]
> **AI が提示する設定値と分析結果は参考情報です。** 安定性は負荷テストと日常使用時の動作に基づいて判断します。エラー、ブルースクリーン、予期しない再起動が発生した場合は、直前の安定した設定に戻す必要があります。メモリ設定を BIOS に書き込む前に、ユーザーによる全項目の確認が必要です。

<a id="pbo"></a>

## ✨ PBO 調整とリアルタイム監視

**PBO 調整** 画面では同じ負荷で各コアの動作を比較できます。画面上部には消費電力、電流、温度が表示されます。各 CCD のパネルには、コアごとのクロック、実効クロック（**EFF**）、Curve Optimizer（**CO**）、Core VID が表示されます。

画面下部の設定カードではコアごとに CO を調整でき、対応環境では PPT、TDC、EDC、Fmax も変更できます。Ryzen 9000 では Curve Shaper（**CS**）で 5 つの周波数帯と 3 つの温度帯の組み合わせごとにオフセットを設定できます。各カードは個別のウィンドウで開くことができます。

*画面例にはサンプルデータを使用しています。画像をクリックすると原寸で表示できます。*

[![PBO 調整とリアルタイム監視](../docs/images/en/pbo-tuning.png)](../docs/images/en/pbo-tuning.png)

<details>
<summary>HTFmax テスト · CPU 温度と周波数上限の関係</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/)（High-Temperature Fmax）は、一部の Ryzen プロセッサーで CPU 温度の上昇に伴って下がるブースト周波数の上限です。下のシミュレーションでは、約 64 °C から **Freq Limit** が **Fmax** を下回り続けるため、アプリはこの温度で制限が始まったと推定します。

**Freq Limit** では CPU 温度と周波数上限の関係をグラフで確認できます。**記録のみ** では、現在の処理に負荷を追加せずに測定値を記録します。測定値は CSV に出力でき、複数のテスト結果の比較に利用できます。

[![HTFmax テスト曲線](../docs/images/en/htfmax-test.png)](../docs/images/en/htfmax-test.png)

</details>

<details>
<summary>コア別周波数制限 · CCD 別およびコア別の上限設定</summary>

CCD 名の横にある **コア別周波数制限** では、CCD の目標周波数に合わせたキャリブレーションや、コアごとの CPPC MaxPerf の微調整が可能です。**起動時に制限を適用** を有効にすると、サインイン時に保存済みの制限が適用されます。

[![コア別周波数制限設定](../docs/images/en/per-core-limit.png)](../docs/images/en/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ 単コア測定と電圧アライメント

**安定性テスト** 画面の **単コア測定** では、現在の CO 設定で各コアのクロック、実効クロック、Core VID を測定します。**電圧アライメント** では、指定した初期値から CPU の CO を直接調整し、同一周波数でのコア間の電圧差を縮小します。処理の完了時に結果が編集欄に反映されます。**結果は安定性テストで検証した上で、手動で保存します。**

[![安定性テスト画面右側の「電圧アライメント」タブにある「単コア測定」と「電圧アライメント」のボタン](../docs/images/en/alignment-entry.png)](../docs/images/en/alignment-entry.png)

### CO の自動調整手順

1. **CO の初期設定**　全コアの CO を同じ初期値に設定します。CS は変更しません。初期値が負の場合は、先に CO 0 で既定電圧を測定し、調整前の比較データとします。
2. **単コア測定**　各コアのクロックと電圧を測定します。CCD ごとに、CPPC スコアが最も高いコアのうち、同一周波数での電圧が最も低いコアを基準コアに選定します。
3. **電圧アライメント**　同一周波数に換算した電圧を基準コアと比較します。電圧が基準コアより高く、差が 5 mV を超えるコアの CO を段階的に下げます。各ラウンドで対象の CCD を再測定し、最大 8 ラウンド実行します。
4. **クロックアライメント**　クロックが上がらなくなるまで、CCD 全体の CO を 1 ラウンドにつき 4 段階ずつ下げます。先に Fmax に達した場合は、電圧を下げるためさらに 3 ラウンド続けます。その後、正常に測定できた最も低い CO から 2 段階戻します。全コアを再測定し、最速コアとの周波数差が 15 MHz を超えるコアを個別に微調整します。周波数が向上しなかった場合は変更を取り消します。
5. **電圧の再調整**　CO 1 段階あたりの電圧変化はコアごとに異なるため、手順 4 の後に電圧差が再び広がる場合があります。調整後の CO を基に手順 3 を CCD ごとに最大 4 ラウンド繰り返します。

計算エラーが発生したコアは、最後に正常な測定値を得た CO に戻し、以降の引き下げ対象から除外します。処理を中断した場合は、その時点の CO を維持します。

<details>
<summary>電圧アライメントのグラフと結果一覧</summary>

**グラフ** では、CCD ごとに調整前後の測定値を比較できます。緑色の帯は基準コアとの電圧差が ±5 mV 以内の範囲です。図では基準コア以外の 7 コアのうち 6 コアが範囲内にあり、C05 は計算エラーにより調整が停止しています。

[![CCD 別の電圧アライメント結果、±5 mV の目標範囲とコア別 CO](../docs/images/en/voltage-alignment.png)](../docs/images/en/voltage-alignment.png)

**結果一覧** には、各コアの周波数、電圧、電圧差、最終 CO が表示されます。単コア測定中やアライメントのキャンセル後も、直近の完了済みアライメントのグラフを参照できます。

[![電圧アライメント前後のコア別測定値と最終 CO、調整結果](../docs/images/en/alignment-table.png)](../docs/images/en/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 安定性テストとコア統計

**手動モード** では現在の設定を検証し、エラー発生時は CO を変更せずにテストを停止します。**自動モード** では該当コアの CO を引き上げて再テストします。初回の推奨設定は **順次テスト** と **全コア** です。対象を指定したコアや単一の CCD に限定するほか、CCD ごとに順番に実行することもできます。

**コア統計** では、コアの行を選択すると、各 CO 補正の時刻、テスト項目、ラウンドが表示されます。図の C05 ではコアエラーが 4 回、一括補正が 1 回発生しています。計 5 回の `+2` 補正により、CO は `−26` から `−16` に変化しています。`?` は変更の反映を確認できていないことを示します。

[![安定性テスト中のコア統計と C05 の CO 履歴](../docs/images/en/stability-test.png)](../docs/images/en/stability-test.png)

<details>
<summary>実行ログ · エラー発生スレッドと CO 補正の記録</summary>

**コア統計** に表示される時刻を基に、**実行ログ** の該当箇所を特定できます。図の CPU では、y-cruncher が報告した論理スレッド 10 が物理コア 05 に対応し、CO は `−26` から `−24` に補正されています。

[![実行ログとテスト履歴](../docs/images/en/logging.png)](../docs/images/en/logging.png)

</details>

<details>
<summary>テスト方式と既定の所要時間</summary>

| テスト方式 | 実行内容と設定項目 | 既定の設定と所要時間の目安 |
| --- | --- | --- |
| **単体テスト** | y-cruncher の 8 種の負荷テスト（`BKT`、`BBP`、`SFTv4`、`SNT`、`SVT`、`FFTv4`、`N63`、`VT3`）および `YC018`（メモリ重視の Pi 5b / 10b ベンチマーク、全コア固定）から 1 つを選択。ラウンド数と各ラウンドの実行時間を設定可能。 | `VT3` 10 ラウンド、各 2 分（約 20 分）。`YC018` は環境により変動 |
| **順次テスト** | 各項目の全ラウンドを順次実行。項目の一覧、項目別のラウンド数と実行時間を設定可能。 | `VT3` 20 ラウンド → `BKT` 10 ラウンド → `SVT` 10 ラウンド、各ラウンド 2 分（約 80 分） |
| **複合テスト** | 選択した全項目の順次実行を 1 ラウンドとし、項目、総ラウンド数、各項目の実行時間を設定可能。 | `VT3 → BKT → SVT`（各 2 分）を 10 ラウンド実行（1 ラウンド約 6 分、合計約 60 分） |

所要時間はテスト対象 1 組あたりの目安です。エラーによる再試行で延びる場合があります。CCD 別テストでは各 CCD で全工程を繰り返します。

</details>

<details>
<summary>自動モードの CO 補正規則</summary>

アプリはエラーが発生した論理スレッドを物理コアに対応付けます。補正は各コアにつき 1 ラウンドに 1 回までです。補正幅は既定で `+2`、設定範囲は `+1` から `+5` です。エラーが発生したコアの CO がすでに `+30` の場合や、グループ内の全コアで CO を引き上げられない場合はテストを停止します。

| エラーの種類 | 手動モード | 自動モード |
| --- | --- | --- |
| エラー発生コアを特定可能 | 通知後に停止し、設定を維持 | 該当する物理コアのみ CO を補正（同一コアは 1 ラウンドにつき 1 回のみ） |
| y-cruncher が異常終了し、コアを特定できない | 通知後に停止し、設定を維持 | テスト対象のコアのみ CO を補正し、範囲外は維持 |

</details>

### テスト結果と中断後の再開

全ラウンドの合格後、最終 CO が `profiles\final_offsets.txt` に記録されます。合格の判定はテストした負荷に限られます。起動時の PBO 自動適用を有効にする前に、日常使用するアプリでも安定性の確認が必要です。ログ全体は `logs\` に、設定とテストの進捗は `profiles\` に保存されます。

フリーズや停電の後、Windows にサインインすると、中断した段階からテストを再開できます。通常は復旧時に **有効なすべてのコア** の CO を 1 段階引き上げます。テストの停止中に CO を手動で設定した場合は、その値を維持します。AI が開始したテストでは、ユーザーが再開方法を選ぶまで待機します。

<a id="ddr5"></a>

## 💾 DDR5 メモリのオーバークロック

**メモリ OC** 画面では、周波数、タイミング、電圧、信号設定の **現在値** と **目標値** を比較しながら調整できます。目標値が横線の項目は読み取り専用です。図では tREFI の現在値が `65535` で、入力欄はありません。

[![DDR5 メモリオーバークロックの現在値と目標値](../docs/images/en/memory-oc.png)](../docs/images/en/memory-oc.png)

<details>
<summary>SPD 詳細 · メモリモジュールとプロファイル</summary>

スロットごとに、メモリチップ、PMIC の測定値、JEDEC タイミング、EXPO / XMP プロファイルを確認できます。エキスパートモードが無効な場合も SPD の確認や目標値の編集ができます。

[![スロット別の DDR5 SPD 詳細](../docs/images/en/spd-details.png)](../docs/images/en/spd-details.png)

</details>

EXPO / XMP から目標値を入力するか、本アプリまたは Cat-girl memoryOC のプロファイルをインポートします。設定値の確認後、プロファイルをエクスポートしてバックアップを作成できます。デスクトップ PC で EXPO / XMP を読み込むと、CPU VDDIO にも `1.40 V` が入力されます。プロファイルにはこの項目がなく、マザーボードの既定値 `1.10 V` では起動できない場合があります。

<details>
<summary>ACPI DRAM 高電圧 · 電圧上限と制限の解除条件</summary>

**DRAM VDD** の上にある **ACPI DRAM 高電圧** では、各解除条件への適合状況を確認できます。以下の条件のうち 1 つ以上を満たすと、ACPI 経由で高電圧を要求できます。

1. EXPO 高電圧フラグ（`SPD[0x347] bit 0 = 1`）。
2. メモリの PMIC が AGESA APCB の許可リストに登録済み。
3. BIOS の `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` で `VDD Stepping Control` と `VDDQ Stepping Control` の**両方**を `10 mV` に設定。

[![ACPI メモリ高電圧の解除条件](../docs/images/en/acpi-hv.png)](../docs/images/en/acpi-hv.png)

> [!IMPORTANT]
> **ロック解除後も設定電圧が反映されるとは限りません。** 方法 3 ではマザーボードメーカーの許可リスト外の PMIC が要求を拒否する場合があります。再起動後にマザーボードの `DRAM VDD` と `DRAM VDDQ` の読み取り値を目標値と照合する必要があります。
>
> 書き込み上限はデスクトップ PC で `1.65 V`、ノート PC で `1.50 V` です。これらの上限値は推奨電圧を示すものではありません。書き込み失敗時の対処方法は [ACPI 高電圧ガイド](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage) に記載されています。

</details>

**BIOS に書き込み** の利用には、マザーボードの `AMD_ACPI` 対応と **設定 → エキスパートモード** の有効化が必要です。書き込みの確定前に各目標値を確認します。PC の再起動とメモリトレーニングの完了後、実測値と目標値を照合します。

## ✅ 対応環境

**Windows 10 / 11 x64** と管理者権限が必要です。利用できる機能は CPU、マザーボード、BIOS に応じて実行時に判定されます。

主要な Ryzen 5000 / 7000 / 9000 シリーズの PM Table に対応しています。一部のモバイルプラットフォーム、新型番、または新しい AGESA で消費電力・電圧・周波数の読み取りに異常や欠損がある場合は、`logs\` のログと CPU・マザーボード・BIOS 情報を添えて [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) または QQ グループで報告できます。「実行ログ」の「PM Table を書き出す」で作成した CSV も添付できます。

| 機能 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| コア別 CO, PPT / TDC / EDC | 対応 | 対応 | 対応 |
| Fmax 変更 | — | 対応 | 対応 |
| Curve Shaper | — | — | 対応 |
| CPPC コア順位 | BIOS で CPPC を有効化 | 対応 | 対応 |

<a id="qq-group"></a>

## 💬 技術情報の交換と不具合報告

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

不具合報告と機能要望は [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) で受け付けています。[QQ グループ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) は操作に関する質問や Ryzen の設定例、安定性テスト結果の共有に利用できます。参加申請はリンクまたは QQ のグループ番号検索から行えます。

### 不具合報告と診断情報

[不具合報告フォーム（英語）](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml)に、不具合に関連する情報を入手できる範囲で記入してください。確認できない項目は「不明」と明記してください。

- **動作環境**　アプリと Windows のバージョン、CPU の型番とステッピング、マザーボードの型番、BIOS と AGESA のバージョン。
- **現在の設定**　CO、CS、Fmax、PPT、TDC、EDC、Scalar、BCLK および関連するメモリ設定。
- **不具合の詳細**　再現手順、期待した結果と実際の結果、発生日時と頻度。
- **診断用の添付資料**　関連するスクリーンショット、不具合発生時または該当テストのログ全文、エラーメッセージの原文、例外のスタックトレース。
- **監視・互換性の問題**　該当する場合は「実行ログ → PM Table を書き出す」で生成した CSV ファイルを添付します。
- **安定性テストの問題**　テスト計画、対象コアの範囲、コア別の統計、CO 補正履歴。

**AI による報告支援**　AI は、取得可能な診断情報のうち不具合に関連するものを、エラーメッセージの原文や発生時の状況と併せて整理します。実施した切り分け手順と検証結果を列挙し、実測結果と推測を明確に区別します。

アップロード前に報告本文と添付資料を確認し、個人情報、機器のシリアル番号、アカウント名などの機密情報を削除する必要があります。AI は送信予定の本文と添付資料を事前にユーザーに提示し、承認を得た後に限り、ファイルのアップロードや報告の送信を行えます。

## 🔧 ソースコードからのビルド

<details>
<summary>.NET 8 SDK · PowerShell</summary>

以下のコマンドは、リポジトリのルートディレクトリで PowerShell から実行します。

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

出力先は `publish\` で、実行には .NET 8 Desktop Runtime が必要です。ルートにある `y-cruncher v0.8.7.9547b\`、`PawnIO_setup.exe`、`dram-presets\` をコピーし、存在しない項目はスキップします。新規インストール用の配布パッケージにはツール一式が含まれます。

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

下図は AMD Ryzen PBO Studio の [GitHub](https://github.com/lengmo23/RyzenPboStudio) リポジトリにおけるスター数の推移を示します。

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · スター数の推移" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 ライセンス

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). [GPL-3.0](../LICENSE) の下で無保証で配布しています。各コンポーネントには個別のライセンスが適用され、詳細は [サードパーティに関する表記](../THIRD-PARTY-NOTICES.txt) に記載されています。

再配布の際は、既存のライセンス表示と免責事項を残し、GPL-3.0 の全文を同梱してください。改変版も GPL-3.0 で配布し、改変した旨と日付を目立つ場所に明記してください。実行ファイルのダウンロードページには、その版に対応する完全なソースコードを追加料金なしで入手できるリンクを掲載してください。

アプリの「バージョン情報」やリリースノートには、次のように出典を記載することをお勧めします。

> 本ソフトウェアは [@lengmo23](https://github.com/lengmo23)（冷漠OC）が開発した [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio) を基に改変したものです。
