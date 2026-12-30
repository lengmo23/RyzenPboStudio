<div align="center">

# AMD Ryzen PBO Studio

**AMD Ryzen 5000, 7000, 9000 시리즈용 Windows 튜닝 및 안정성 테스트 도구**

[![최신 버전](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%EC%B5%9C%EC%8B%A0%20%EB%B2%84%EC%A0%84&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![다운로드](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%EB%8B%A4%EC%9A%B4%EB%A1%9C%EB%93%9C&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![라이선스](https://img.shields.io/badge/%EB%9D%BC%EC%9D%B4%EC%84%A0%EC%8A%A4-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · **한국어** · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[최신 버전 다운로드](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [사용 가이드](https://lengmo23.github.io/RyzenPboStudio/en/) · [MCP 서버](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio는 코어별 설정 조정, y-cruncher 기반 안정성 테스트, 오류 발생 코어 식별을 지원합니다. 호환 메인보드에서는 DDR5 모듈 정보를 확인하고 BIOS에 기록할 메모리 설정을 편집할 수 있습니다.

[설치 및 실행](#start) · [AI 튜닝](#mcp) · [PBO](#pbo) · [전압 정렬](#alignment) · [안정성 테스트](#stability) · [DDR5](#ddr5)

> [!IMPORTANT]
> 최근 이 프로젝트의 소스 코드를 사용한 수정본이 원작자 표기 없이 배포된 사례를 확인했습니다. 추가 개발을 환영하며, 직접 수정한 부분에는 본인의 이름을 표기할 수 있습니다. **재배포할 때는 원작자 이름과 저작권 고지를 유지해 주세요.** [재배포 안내 및 출처 표기 예시](#attribution)

<a id="start"></a>

## 📦 다운로드 및 최초 실행

[GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest)의 **Assets** 항목에서 신규 설치용 패키지 두 종류를 제공합니다. 두 패키지 모두 프로그램 본체, y-cruncher, PawnIO 설치 프로그램을 포함합니다.

- **`-net8contained.zip`** 패키지는 .NET 8을 포함하며, 런타임이 설치되지 않았거나 설치된 버전이 불분명한 환경에 적합합니다.
- **`-lite.zip`** 패키지는 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)가 설치된 환경을 위한 경량 패키지입니다.

`-update.zip`과 `-net8patch-*.zip`은 자동 업데이트 전용 패키지로, 도구를 포함하지 않습니다.

압축 파일 전체를 해제한 후 `AMD Ryzen PBO Studio.exe`를 관리자 권한으로 실행합니다. [PawnIO](https://pawnio.eu) 드라이버가 설치되어 있지 않으면 사용자의 승인을 받아 패키지에 포함된 드라이버를 설치합니다. 설정을 변경하기 전에 현재 CO, CS, Fmax 값을 기록합니다.

> [!WARNING]
> PBO 또는 메모리 설정을 변경하면 연산 오류, 블루스크린, 재부팅 또는 데이터 손실이 발생할 수 있습니다. 메모리 트레이닝에 실패하면 부팅이 불가능할 수 있습니다. 테스트 전에 작업 내용을 저장하고 BIOS에 기록하기 전에 목표값과 메인보드 복구 절차를 확인해야 합니다.

<a id="mcp"></a>

## 🤖 AI 튜닝(MCP)

버전 4.1.0부터 MCP를 통한 AI 튜닝을 지원합니다. Claude Code, Codex, Cursor 등의 AI 에이전트는 [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)를 통해 모니터링 데이터 조회, 안정성 테스트 실행, CO / CS / PBO 조정, 메모리 목표값 입력을 수행할 수 있습니다.

1. **설치**　로컬 PC에서 명령을 실행할 수 있는 AI 에이전트에는 다음 설치 지시문을 사용할 수 있습니다. 수동 설치 시에는 [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest)에서 패키지를 다운로드한 후 [설치 가이드(영어)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md)의 절차를 따릅니다.

   ```text
   다음 저장소의 설치 가이드에 따라 로컬 PC에 RyzenPboStudio-MCP를 설치하십시오. https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **제어 권한 설정**　프로그램에서 **설정 → MCP 제어**를 활성화한 후 AI 에이전트를 다시 시작합니다.
3. **작업 지정**　AI 에이전트에 CPU 상태 조회, CPU 오버클럭 설정 조정, 메모리 오버클럭 목표값 입력 등의 작업을 지정할 수 있습니다.

MCP 제어는 기본적으로 비활성화되어 있으며 로컬 PC에서의 연결만 허용합니다. AI가 한 번의 쓰기 작업으로 낮출 수 있는 CO 또는 CS의 조정 폭은 최대 `5`이며, PBO 설정값에도 상한이 있습니다. 전압 정렬은 CO를 여러 단계에 걸쳐 낮추므로 누적 조정 폭이 이 한도를 초과할 수 있습니다. **메모리 설정은 사용자만 BIOS에 직접 기록할 수 있습니다.** AI가 시작한 테스트가 시스템 정지로 중단되면 자동으로 재개되지 않습니다. 사용자가 테스트 재개 또는 「AI에 맡기기」를 선택합니다.

> [!IMPORTANT]
> **AI가 제시하는 설정값과 분석 결과는 참고용입니다.** 안정성은 부하 테스트와 일상적인 사용 환경에서 확인한 결과를 기준으로 판단합니다. 오류, 블루스크린 또는 예기치 않은 재부팅이 발생하면 직전의 안정적인 설정으로 복원해야 합니다. 메모리 설정을 BIOS에 기록하기 전에 사용자가 모든 항목을 직접 확인해야 합니다.

<a id="pbo"></a>

## ✨ PBO 튜닝 및 실시간 모니터링

**PBO 튜닝** 화면에서는 동일한 부하에서 각 코어의 동작을 비교할 수 있습니다. 상단에는 소비 전력, 전류, 온도가 표시됩니다. 각 CCD 패널에는 코어별 클럭, 유효 클럭(**EFF**), Curve Optimizer(**CO**), Core VID가 표시됩니다.

화면 하단의 설정 카드에서 코어별 CO를 조정하고, 지원되는 환경에서는 PPT, TDC, EDC, Fmax도 변경할 수 있습니다. Ryzen 9000에서는 Curve Shaper(**CS**)로 주파수 구간 5개와 온도 구간 3개의 조합마다 오프셋을 지정할 수 있습니다. 카드는 각각 별도의 창으로 열 수 있습니다.

*화면에는 예시 데이터를 사용했습니다. 이미지를 클릭하면 원본 크기로 표시됩니다.*

[![PBO 튜닝 및 실시간 모니터링](../docs/images/en/pbo-tuning.png)](../docs/images/en/pbo-tuning.png)

<details>
<summary>HTFmax 테스트 · CPU 온도와 클럭 상한의 관계</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/)(High-Temperature Fmax)는 일부 Ryzen 프로세서에서 CPU 온도가 올라갈수록 낮아지는 부스트 클럭 상한입니다. 아래 모의 테스트에서는 약 64 °C부터 **Freq Limit**이 **Fmax**보다 낮게 유지되므로 프로그램은 이 온도에서 제한이 시작된 것으로 추정합니다.

**Freq Limit** 항목을 클릭하면 CPU 온도에 따른 클럭 상한 변화가 그래프로 표시됩니다. **기록만** 모드에서는 별도의 부하를 추가하지 않고 현재 작업 환경의 측정값을 기록합니다. 측정값은 CSV로 내보내 여러 테스트 결과를 비교하는 데 사용할 수 있습니다.

[![HTFmax 테스트 곡선](../docs/images/en/htfmax-test.png)](../docs/images/en/htfmax-test.png)

</details>

<details>
<summary>코어별 클럭 제한 · CCD 및 개별 코어의 클럭 상한</summary>

CCD 이름 옆의 **코어별 클럭 제한**에서 해당 CCD의 목표 클럭을 기준으로 보정하거나 코어별 CPPC MaxPerf를 미세 조정할 수 있습니다. **시작 시 제한 적용**을 활성화하면 로그인 시 저장된 제한이 적용됩니다.

[![코어별 주파수 제한 설정](../docs/images/en/per-core-limit.png)](../docs/images/en/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ 싱글 코어 측정 및 전압 정렬

**안정성 테스트** 화면의 **싱글 코어 측정**은 현재 CO 설정에서 코어별 클럭, 유효 클럭, Core VID를 측정합니다. **전압 정렬**은 지정된 CO 시작값을 기준으로 CPU의 CO를 직접 조정하여 동일 클럭에서 코어 간 전압 차이를 줄입니다. 정렬이 완료되면 결과가 편집란에 반영됩니다. **결과는 안정성 테스트로 검증한 후 수동으로 저장해야 합니다.**

[![안정성 테스트 화면 오른쪽 전압 정렬 탭의 싱글 코어 측정 및 전압 정렬 버튼](../docs/images/en/alignment-entry.png)](../docs/images/en/alignment-entry.png)

### CO 자동 조정 절차

1. **초기 CO 설정**　모든 코어의 CO에 동일한 시작값을 적용하고 CS는 기존 설정을 유지합니다. 시작값이 음수이면 먼저 CO 0에서 기본 전압을 측정하여 정렬 전 비교 데이터로 사용합니다.
2. **싱글 코어 측정**　각 코어의 클럭과 전압을 측정합니다. CCD별로 CPPC 최상위 코어 중 동일 클럭에서 전압이 가장 낮은 코어를 기준 코어로 선정합니다.
3. **전압 정렬**　동일 클럭에서 전압이 기준 코어보다 5 mV 넘게 높은 코어의 CO를 단계적으로 낮춥니다. 매회 해당 CCD를 다시 측정하며 최대 8회 반복합니다.
4. **클럭 정렬**　클럭이 더 이상 상승하지 않을 때까지 CCD 전체의 CO를 회차마다 4단계씩 낮춥니다. 먼저 Fmax에 도달한 경우 전압을 낮추기 위해 3회 추가로 진행합니다. 정상적으로 측정된 최저 CO에서 2단계를 올린 후 모든 코어를 다시 측정합니다. 가장 빠른 코어와의 클럭 차이가 15 MHz를 초과하는 코어는 개별적으로 미세 조정하며, 클럭이 향상되지 않으면 변경을 취소합니다.
5. **전압 재정렬**　CO 1단계당 전압 변화량이 코어마다 달라 4단계 이후 전압 차이가 다시 커질 수 있습니다. 조정된 CO를 기준으로 3단계를 CCD당 최대 4회 반복합니다.

연산 오류가 발생한 코어는 마지막으로 정상 측정된 CO로 복원하고 추가 하향 조정 대상에서 제외합니다. 작업을 중단하는 경우 해당 시점의 CO를 유지합니다.

<details>
<summary>전압 정렬 차트 및 결과 표</summary>

**차트**에서는 CCD별로 정렬 전후의 측정값을 비교할 수 있습니다. 녹색 영역은 기준 코어와의 전압 차이가 ±5 mV 이내인 구간입니다. 그림에서는 기준 코어를 제외한 코어 7개 중 6개가 이 범위에 속하며, C05는 연산 오류로 조정이 중단된 상태입니다.

[![CCD별 전압 정렬 결과와 ±5 mV 목표 범위 및 코어별 CO](../docs/images/en/voltage-alignment.png)](../docs/images/en/voltage-alignment.png)

**결과 표**에는 코어별 클럭, 전압, 전압 차이, 최종 CO가 표시됩니다. 싱글 코어 측정 중이나 전압 정렬 취소 후에도 마지막으로 완료된 정렬의 차트가 유지됩니다.

[![전압 정렬 전후의 코어별 측정값과 최종 CO 및 상태](../docs/images/en/alignment-table.png)](../docs/images/en/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 안정성 테스트 및 코어 통계

**수동 모드**는 현재 설정을 검증하며, 오류가 발생하면 CO를 변경하지 않고 테스트를 중지합니다. **자동 모드**는 영향을 받은 코어의 CO를 올리고 테스트를 다시 실행합니다. 최초 테스트의 권장 설정은 **순차 테스트**와 **전체 코어**입니다. 특정 코어 또는 단일 CCD로 범위를 제한하거나 각 CCD를 차례로 테스트할 수도 있습니다.

**코어 통계**에서 코어를 선택하면 각 CO 조정의 시각과 테스트 항목, 회차가 표시됩니다. 그림에서 C05의 코어 오류는 4회, 그룹 조정은 1회입니다. 총 5회에 걸쳐 `+2`씩 조정되어 CO가 `−26`에서 `−16`으로 변경되었습니다. `?`는 변경 사항의 적용 여부를 확인하지 못한 경우에 표시됩니다.

[![안정성 테스트 중 코어 통계와 C05의 CO 이력](../docs/images/en/stability-test.png)](../docs/images/en/stability-test.png)

<details>
<summary>실행 로그 · 오류 발생 스레드 및 CO 조정 기록</summary>

**코어 통계**의 시각을 기준으로 **실행 로그**에서 해당 기록을 확인할 수 있습니다. 그림의 CPU에서는 y-cruncher가 보고한 논리 스레드 10이 물리 코어 05에 해당하며, 해당 코어의 CO가 `−26`에서 `−24`로 조정되었습니다.

[![실행 로그 및 테스트 기록](../docs/images/en/logging.png)](../docs/images/en/logging.png)

</details>

<details>
<summary>테스트 방식 및 기본 소요 시간</summary>

| 테스트 방식 | 실행 절차 및 설정 항목 | 기본 설정 및 예상 시간 |
| --- | --- | --- |
| **단일 테스트** | y-cruncher 부하 테스트 8종(`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) 및 `YC018`(메모리 부하 Pi 5b / 10b 벤치마크, 전체 코어 고정) 중 1개를 선택하며, 회차 수와 회차별 시간 설정 가능 | `VT3` 10회, 회당 2분(약 20분). `YC018`은 시스템 사양에 따라 다름 |
| **순차 테스트** | 각 항목의 모든 회차를 완료한 후 다음 항목 실행. 항목 목록과 항목별 회차 수, 회차별 시간 설정 가능 | `VT3` 20회 → `BKT` 10회 → `SVT` 10회, 회당 2분(약 80분) |
| **복합 테스트** | 선택한 모든 항목을 순서대로 실행하면 1회로 집계. 항목, 총 회차 수, 항목별 시간 설정 가능 | 회당 `VT3 → BKT → SVT`(각 2분) × 10회(회당 약 6분, 총 약 60분) |

예상 시간은 하나의 테스트 범위를 기준으로 하며, 오류로 인한 재시도 시 연장될 수 있습니다. CCD별 테스트에서는 각 CCD에 대해 전체 절차를 반복합니다.

</details>

<details>
<summary>자동 모드의 CO 조정 규칙</summary>

프로그램은 오류가 발생한 논리 스레드에 해당하는 물리 코어를 식별합니다. 각 코어의 CO는 회차당 최대 한 번만 조정합니다. 기본 조정 폭은 `+2`이며 `+1`부터 `+5`까지 설정할 수 있습니다. 오류가 발생한 코어의 CO가 이미 `+30`이거나 그룹 내 모든 코어의 CO를 더 올릴 수 없으면 테스트를 중지합니다.

| 오류 유형 | 수동 모드 | 자동 모드 |
| --- | --- | --- |
| 오류 코어 식별됨 | 오류 알림 후 중지, 설정 유지 | 영향받은 물리 코어만 CO 조정(중복 제거, 회차당 코어별 1회) |
| y-cruncher 비정상 종료(코어 미식별) | 오류 알림 후 중지, 설정 유지 | 현재 테스트 범위 내 코어만 CO 조정, 범위 외 유지 |

</details>

### 테스트 결과 및 중단 후 재개

모든 회차를 통과하면 최종 CO 값이 `profiles\final_offsets.txt`에 기록됩니다. 통과 판정은 실제로 테스트한 부하에만 적용됩니다. 시작 시 PBO 자동 적용을 활성화하기 전에 일상적으로 사용하는 애플리케이션에서도 안정성을 확인해야 합니다. 전체 로그는 `logs\`에, 설정과 테스트 진행 상황은 `profiles\`에 저장됩니다.

시스템 정지 또는 전원 차단 후 Windows에 로그인하면 중단된 단계부터 테스트를 재개할 수 있습니다. 복구 시에는 일반적으로 **활성화된 모든 코어**의 CO를 한 단계 올립니다. 테스트가 중지된 동안 사용자가 CO를 직접 조정한 경우 수동 설정값을 유지합니다. AI가 시작한 테스트는 사용자가 복구 방법을 선택할 때까지 대기합니다.

<a id="ddr5"></a>

## 💾 DDR5 메모리 오버클럭

**메모리 OC** 화면에서는 **현재** 열과 **목표** 열의 값을 비교하면서 주파수, 타이밍, 전압, 신호 설정을 조정할 수 있습니다. 목표 열의 가로줄은 읽기 전용 항목을 나타냅니다. 그림에서 tREFI의 현재 값은 `65535`이며 입력란이 없습니다.

[![DDR5 메모리 오버클럭 현재값과 목표값](../docs/images/en/memory-oc.png)](../docs/images/en/memory-oc.png)

<details>
<summary>SPD 상세 · 메모리 모듈 및 프로필</summary>

슬롯별로 메모리 칩, PMIC 측정값, JEDEC 타이밍, EXPO / XMP 프로필을 확인할 수 있습니다. 전문가 모드가 비활성화된 상태에서도 SPD 조회와 목표값 편집이 가능합니다.

[![슬롯별 DDR5 SPD 상세](../docs/images/en/spd-details.png)](../docs/images/en/spd-details.png)

</details>

EXPO / XMP에서 목표값을 불러오거나 이 프로그램 또는 Cat-girl memoryOC의 프로필을 가져올 수 있습니다. 설정값을 검토한 후에는 프로필을 내보내 백업할 수 있습니다. 데스크톱에서 EXPO / XMP를 불러오면 CPU VDDIO에도 `1.40 V`가 입력됩니다. EXPO / XMP 프로필에는 해당 값이 없으며 일부 시스템은 메인보드 기본값인 `1.10 V`로 부팅되지 않을 수 있습니다.

<details>
<summary>ACPI DRAM 고전압 · 전압 상한 및 제한 해제 조건</summary>

**DRAM VDD** 위의 **ACPI DRAM 고전압** 항목에는 하드웨어의 조건별 충족 여부가 표시됩니다. 다음 조건 중 하나 이상을 충족하면 ACPI를 통해 고전압을 요청할 수 있습니다.

1. EXPO 고전압 플래그(`SPD[0x347] bit 0 = 1`).
2. 메모리 PMIC가 AGESA APCB 허용 목록에 있습니다.
3. BIOS의 `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`에서 `VDD Stepping Control` 및 `VDDQ Stepping Control`을 **모두** `10 mV`로 설정합니다.

[![ACPI 메모리 고전압 잠금 해제 조건](../docs/images/en/acpi-hv.png)](../docs/images/en/acpi-hv.png)

> [!IMPORTANT]
> **잠금이 해제되어도 목표 전압이 적용된다는 보장은 없습니다.** 세 번째 방법을 사용해도 메인보드 제조사 허용 목록에 없는 PMIC는 요청을 거부할 수 있습니다. 재부팅 후 메인보드에서 읽은 `DRAM VDD` 및 `DRAM VDDQ`를 목표값과 대조해야 합니다.
>
> 쓰기 상한은 데스크톱 `1.65 V`, 노트북 `1.50 V`이며 권장 전압을 의미하지 않습니다. ACPI 쓰기 실패 시의 조치 방법은 [ACPI 고전압 안내](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage)에 명시되어 있습니다.

</details>

**BIOS에 쓰기** 기능을 사용하려면 메인보드가 `AMD_ACPI`를 지원해야 하며 **설정 → 전문가 모드**가 활성화되어 있어야 합니다. 쓰기 작업을 확정하기 전에 각 목표값을 확인합니다. PC 재부팅 및 메모리 트레이닝이 완료된 후 실제 측정값을 목표값과 대조합니다.

## ✅ 호환성

**Windows 10 / 11 x64** 및 관리자 권한이 필요합니다. 사용 가능한 기능은 프로그램 실행 시 CPU, 메인보드 및 BIOS에 따라 결정됩니다.

주요 Ryzen 5000 / 7000 / 9000 시리즈 프로세서의 PM Table을 지원합니다. 일부 모바일 플랫폼, 신규 모델 또는 새 AGESA 버전에서 전력·전압·주파수 측정값이 누락되거나 비정상적인 경우 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 또는 QQ 그룹을 통해 보고할 수 있습니다. 보고 시 `logs\`의 로그와 CPU 및 메인보드 모델, BIOS 버전을 첨부하면 원인 분석에 도움이 됩니다. **실행 로그 → PM Table 내보내기**로 생성한 CSV도 첨부할 수 있습니다.

| 기능 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| 코어별 CO, PPT / TDC / EDC | 지원 | 지원 | 지원 |
| Fmax 변경 | — | 지원 | 지원 |
| Curve Shaper | — | — | 지원 |
| CPPC 코어 순위 | BIOS에서 CPPC 활성화 | 지원 | 지원 |

<a id="qq-group"></a>

## 💬 기술 정보 교류 및 오류 보고

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

[GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues)에서 오류 보고와 기능 제안을 접수합니다. [QQ 그룹 **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6)에서는 사용 관련 문의, Ryzen 튜닝 사례 및 안정성 테스트 결과를 공유할 수 있습니다. 가입 신청은 링크 또는 QQ의 그룹 번호 검색을 통해 가능합니다.

### 문제 보고 및 진단 정보

[영문 문제 보고 양식](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml)에 문제와 관련하여 확보할 수 있는 정보를 기재해 주십시오. 확인할 수 없는 항목은 ‘알 수 없음’으로 표시해 주십시오.

- **실행 환경**　프로그램 및 Windows 버전, CPU 모델과 스테핑, 메인보드 모델, BIOS 및 AGESA 버전.
- **현재 설정**　CO, CS, Fmax, PPT, TDC, EDC, Scalar, BCLK 및 관련 메모리 설정값.
- **문제 설명**　재현 절차, 예상 결과와 실제 결과, 발생 시각 및 빈도.
- **진단 첨부 자료**　관련 스크린샷, 문제 발생 당시 또는 해당 테스트의 전체 로그, 오류 메시지 원문 및 예외 스택 추적 정보.
- **모니터링 및 호환성 문제**　해당하는 경우 ‘실행 로그 → PM Table 내보내기’로 생성한 CSV 파일을 첨부합니다.
- **안정성 테스트 문제**　테스트 계획, 대상 코어 범위, 코어별 통계 및 CO 조정 기록.

**AI 보고 지원**　AI는 확보 가능한 관련 진단 정보와 오류 메시지 원문, 오류 발생 당시의 상황을 직접 정리합니다. 이미 수행한 원인 분석 절차와 검증 결과를 나열하고 실측 결과와 추정을 명확히 구분합니다.

업로드 전에는 보고서 본문과 첨부 파일을 검토하고 개인 정보, 장치 일련번호, 계정 이름 등 민감한 정보를 삭제해야 합니다. AI는 제출할 본문과 첨부 파일을 먼저 사용자에게 제시하고 사용자의 승인을 받은 후에만 파일을 업로드하거나 보고서를 제출할 수 있습니다.

## 🔧 소스 코드 빌드

<details>
<summary>.NET 8 SDK · PowerShell</summary>

다음 명령은 저장소 루트 디렉터리에서 PowerShell로 실행합니다.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

출력 디렉터리는 `publish\`이며, 실행 시 .NET 8 Desktop Runtime이 필요합니다. 빌드 과정에서 저장소 루트에 있는 `y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`를 복사하며, 존재하지 않는 항목은 건너뜁니다. 신규 설치용 릴리스 패키지에는 전체 도구가 포함됩니다.

</details>

## 🙏 개발자 및 감사의 글

[@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/))가 개발했습니다. 메모리 오버클럭 기능은 [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC)와 공동 개발했습니다.

### 외부 구성 요소

| 프로젝트 | 용도 |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Ryzen SMU 접근 및 매개변수 읽기와 쓰기 |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | SMU 명령 및 PM Table 구조 참고 |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | `inpoutx64.dll` 제공 |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | 부하 테스트 엔진 © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | 하드웨어 접근용 커널 드라이버 |

## ⭐ GitHub 스타 수 추이

아래 그래프는 AMD Ryzen PBO Studio의 [GitHub](https://github.com/lengmo23/RyzenPboStudio) 저장소에 등록된 스타 수의 변화를 나타냅니다.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · 스타 추이" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 라이선스

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). [GPL-3.0](../LICENSE)에 따라 보증 없이 배포됩니다. 외부 구성 요소에는 각각의 라이선스가 적용됩니다. 세부 사항은 [외부 구성 요소 고지](../THIRD-PARTY-NOTICES.txt)에 명시되어 있습니다.

기존 라이선스 및 면책 고지를 유지하고 GPL-3.0 전문을 함께 배포해 주세요. 수정본에도 GPL-3.0을 적용하고 수정 사실과 날짜를 눈에 띄게 표시해 주세요. 실행 파일을 제공하는 경우 다운로드 페이지에 해당 버전의 전체 대응 소스 코드를 추가 비용 없이 받을 수 있는 링크를 게시해 주세요.

프로그램 정보 창이나 릴리스 노트에 다음과 같이 출처를 표기하는 것을 권장합니다.

> 이 소프트웨어는 [@lengmo23](https://github.com/lengmo23)(冷漠OC)가 개발한 [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio)를 기반으로 수정한 버전입니다.
