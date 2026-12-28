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

AMD Ryzen PBO Studio에서 코어별 Curve Optimizer(CO)를 조정하고 주파수, 온도, 소비 전력을 실시간으로 확인하며 y-cruncher로 안정성을 검증할 수 있습니다. 오류가 발생한 스레드의 물리 코어를 찾아 CO 조정과 재테스트를 자동으로 진행할 수도 있습니다.

DDR5 SPD 정보와 EXPO / XMP 프로필을 확인하고 호환 메인보드에서 메모리 주파수, 타이밍, 전압을 조정할 수 있습니다.

Claude Code, Codex 같은 AI 에이전트를 연결해 테스트와 튜닝을 맡길 수도 있습니다. [AI 튜닝(MCP)](#mcp)을 참고하세요.

![PBO 튜닝 및 실시간 모니터링](../docs/images/pbo-tuning.png)

## 📦 다운로드

[GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) 하단의 **Assets**를 펼쳐 파일명 접미사로 선택하세요:

| 파일명 접미사 | 권장 대상 | 포함 내용 |
| --- | --- | --- |
| **`-net8contained.zip`**(초보자 권장) | .NET 8 설치 여부가 불확실하거나 압축 해제 후 바로 실행하려는 경우 | 앱 + .NET 8 런타임 + y-cruncher + PawnIO 설치 프로그램 |
| **`-lite.zip`** | [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) 설치 완료, 용량이 작은 버전 | 앱 + y-cruncher + PawnIO 설치 프로그램(런타임 미포함) |
| **`-update.zip` / `-net8patch-*.zip`** | **앱 자동 업데이트용** | 앱 업데이트 파일만 포함(y-cruncher 등 도구 미포함) |

> [!WARNING]
> PBO 및 메모리 설정을 바꾸면 연산 오류, 블루스크린, 재부팅 또는 데이터 손실이 발생할 수 있습니다. 메모리 트레이닝 실패 시 부팅이 안 될 수 있습니다. 작업을 저장하고 BIOS에 쓰기 전에 목표값과 메인보드 복구 방법을 확인하세요.

1. **압축을 모두 해제**한 뒤 `AMD Ryzen PBO Studio.exe`를 관리자 권한으로 실행하세요.
2. 안내가 나오면 동봉된 [PawnIO](https://pawnio.eu) 드라이버 설치에 동의하세요. PBO 튜닝 화면에서 코어별 주파수, CO 및 소비 전력을 확인하세요.
3. 첫 테스트 전에 현재 CPU의 CO / CS, Fmax 값을 기록해 두는 것이 좋습니다. **안정성 테스트**로 전환해 필요 시 **전압 정렬**로 초기 코어별 CO 값을 생성한 뒤, CO / CS를 조정하고 수동 모드와 모든 코어를 선택해 테스트를 시작하세요.
4. 실행 로그에서 회차별 결과를 확인하세요. 모두 통과하면 `profiles\final_offsets.txt` 에 최종 CO가 저장됩니다. 선택한 부하에만 해당하는 결과이므로 시작 시 PBO 자동 적용을 켜기 전에 평소 사용하는 앱에서도 확인하세요.

<a id="mcp"></a>

## 🤖 AI 튜닝(MCP)

버전 4.1.0부터 MCP를 통해 AI가 오버클럭을 제어할 수 있습니다. [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)를 사용하면 Claude Code, Codex, Cursor 같은 AI 에이전트가 모니터링 값을 읽고, 안정성 테스트를 실행하고, CO / CS / PBO를 조정하고, 메모리 목표값을 입력할 수 있습니다.

1. **설치**: PC에서 명령을 실행할 수 있는 AI 에이전트에 아래 문장을 보내면 알아서 설치합니다. 직접 설치하려면 [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest)에서 패키지를 내려받아 [설치 가이드(영어)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md)를 따르세요.

   ```text
   저장소의 설치 가이드에 따라 RyzenPboStudio-MCP를 설치해 줘: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **허용**: 이 앱에서 **설정 → MCP 제어**를 켠 다음 AI 에이전트를 다시 시작합니다.
3. **시작**: “CPU 현재 상태를 보여 줘”, “CPU를 오버클럭해 줘”, “메모리를 오버클럭해 줘”처럼 원하는 작업을 말합니다.

MCP 제어는 기본적으로 꺼져 있으며 이 PC의 연결만 허용합니다. 한 번에 CO 또는 CS를 최대 `5`까지만 낮출 수 있고 PBO 값에도 상한이 있습니다. 전압 정렬은 CO를 단계적으로 자동으로 낮추므로 더 많이 내려갈 수 있습니다. **메모리 설정은 사용자만 BIOS에 쓸 수 있습니다.** AI가 시작한 테스트가 시스템 멈춤으로 중단되면 자동으로 재개되지 않으며, 계속할지 AI에 맡길지 직접 선택합니다.

> [!IMPORTANT]
> **AI가 항상 옳은 것은 아닙니다.** AI가 제시하는 설정값과 결론은 참고용이며, 스트레스 테스트와 일상 사용에서 확인한 실제 안정성을 기준으로 판단하세요. 오류, 블루스크린, 재부팅이 발생하면 마지막으로 안정적이었던 설정으로 되돌리세요. 메모리 설정을 BIOS에 쓰기 전에 모든 값을 직접 확인하세요.

## ✨ 주요 기능

### 코어별 튜닝 및 모니터링

- **PBO 튜닝** — 코어별 CO와 PPT, TDC, EDC 및 지원 모델의 Fmax를 조정합니다. Ryzen 9000은 Curve Shaper(CS)로 주파수 5단계와 온도 3단계 조합별 오프셋을 설정할 수 있습니다. CO, CS, PBO 카드는 각각 별도 창으로 열 수 있습니다.
- **단일 코어 측정** — 각 코어의 주파수, 유효 주파수 및 Core VID를 차례로 측정합니다.
- **전압 정렬** — **핵심 기능.** CCD별 기준 코어와 동일 주파수에서 전압을 비교해 CO 후보를 편집기에 채웁니다. 자동 저장되지 않으므로 전압 정렬 후 반드시 부하 테스트로 CO 안정성을 검증하세요.
- **HTFmax 테스트 및 코어별 주파수 제한** — 온도가 오를 때 주파수 상한이 어떻게 변하는지 확인하고 코어별 최대 주파수를 제한합니다.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="HTFmax 테스트 곡선"><br><b>HTFmax 테스트</b>: 온도 상승에 따른 주파수 상한 변화를 기록하며 기록 전용 모드와 CSV 내보내기를 지원합니다.</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="코어별 주파수 제한 설정"><br><b>코어별 주파수 제한</b>: CCD별로 각 코어의 CPPC MaxPerf 상한을 보정·미세 조정하며 시작 시 자동 적용을 지원합니다.</td>
</tr>
</table>

#### 전압 정렬의 5단계

전압 정렬 버튼을 클릭하고 시작 CO를 선택하면 다음 단계가 자동으로 실행됩니다.

1. **시작 CO 통일**: 모든 코어의 CO를 같은 시작 값으로 설정합니다. CS는 그대로 유지합니다.
2. **싱글 코어 측정**: 각 코어의 클럭과 전압을 측정합니다. CCD별로 CPPC 최상위 코어 중 동일 클럭에서 전압이 가장 낮은 코어를 기준 코어로 선정합니다.
3. **전압 정렬**: 동일 클럭 기준으로 전압을 비교해 기준 코어보다 5 mV 넘게 높은 코어의 CO를 단계적으로 낮춥니다. 라운드마다 해당 CCD를 다시 측정하며 최대 8라운드까지 진행합니다.
4. **클럭 정렬**: 클럭이 더 오르지 않을 때까지 CCD 전체의 CO를 라운드마다 4단계씩 낮춥니다. 먼저 Fmax에 도달하면 전압을 낮추기 위해 3라운드를 더 진행합니다. 그런 다음 정상 측정된 가장 낮은 CO에서 2단계 올립니다. 이후 모든 코어를 다시 측정하고, 가장 빠른 코어보다 15 MHz 넘게 낮은 코어를 개별 미세 조정합니다. 효과가 없는 변경은 되돌립니다.
5. **전압 재정렬**: CO 1단계당 전압 변화가 코어마다 달라 4단계 이후 전압 차이가 다시 벌어집니다. 따라서 낮춘 CO에서 3단계를 반복합니다(CCD당 최대 4라운드).

연산 오류가 발생한 코어는 마지막으로 정상이었던 CO로 되돌리고 더 이상 낮추지 않습니다. 도중에 중지하면 그 시점의 CO를 유지합니다.

### 코어 또는 CCD별 부하 테스트

모든 코어, 선택한 코어, 특정 CCD 또는 각 CCD를 차례로 테스트할 수 있습니다. **순차 테스트**를 권장합니다.

| 방식 | 실행 방식 및 사용자 지정 | 기본 설정 및 예상 시간 |
| --- | --- | --- |
| **단일 테스트** | y-cruncher 8종 부하 테스트(`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) 및 `YC018`(메모리 부하 Pi 5b / 10b 벤치마크, 전체 코어 고정) 중 1개 선택, 회차 수와 회차별 시간 지정 가능. | `VT3` 10회, 회당 2분(약 20분); `YC018`은 시스템 사양에 따라 다름 |
| **순차 테스트(초보자 권장)** | 각 항목의 모든 회차를 순서대로 완료하며 항목 목록·회차 수·회차별 시간 사용자 지정 가능. | `VT3` 20회 → `BKT` 10회 → `SVT` 10회, 회당 2분(약 80분) |
| **조합 테스트** | 선택한 여러 항목을 회차마다 순서대로 실행하며 포함 항목·총 회차·항목별 시간 사용자 지정 가능. | 회당 `VT3 → BKT → SVT`(각 2분) × 10회(회당 약 6분, 총 약 60분) |

예상 시간은 단일 범위 기준이며 오류 재시도에 따라 늘어날 수 있습니다. CCD별 테스트에서는 각 CCD가 전체 과정을 반복합니다.

#### 오류 처리 및 CO 자동 조정

y-cruncher가 오류를 보고하면 앱은 오류가 발생한 논리 스레드를 해당 물리 코어에 매핑합니다. 자동 모드에서는 영향받은 물리 코어의 CO만 설정된 단계만큼 되돌리고 나머지 코어는 유지한 채 현재 회차를 다시 실행합니다.

| 오류 유형 | 수동 모드 | 자동 모드 |
| --- | --- | --- |
| 오류 코어 식별됨 | 오류 알림 후 중지, 설정 유지 | 영향받은 물리 코어만 CO 조정(중복 제거, 회차당 코어별 1회) |
| y-cruncher 비정상 종료(코어 미식별) | 오류 알림 후 중지, 설정 유지 | 현재 테스트 범위 내 코어만 CO 조정, 범위 외 유지 |

수동 모드는 기존 설정의 안정성 검증에, 자동 모드는 코어별 CO 자동 수렴에 사용합니다. 조정 폭은 `+1`~`+5`(기본 `+2`), CO 상한은 `+30`이며 더 이상 조정할 수 없으면 테스트가 자동 중지됩니다.

### 로그 및 중단 후 재개

실행 로그에 오류 스레드, 해당 물리 코어와 CO 조정 내역이 표시됩니다. 로그는 `logs\` 에, 설정과 진행 상황은 `profiles\` 에 저장됩니다.

**테스트 중 시스템이 멈추거나 전원이 끊긴 경우, 재부팅 후 Windows에 로그인하면 앱이 자동으로 실행되어 중단된 단계부터 재개합니다.** 복구 시 활성화된 모든 CO 슬롯을 한 단계씩 되돌리며, 수동으로 CO를 조정해 제어권을 넘겨받은 경우 현재 수동 값을 유지합니다.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="안정성 테스트 항목, 코어 범위 및 CO 옵션"><br><b>안정성 테스트</b>: 단일·순차·조합 테스트와 코어 범위를 선택하고 단일 코어 측정과 전압 정렬을 실행할 수 있습니다.</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="실행 로그 및 테스트 기록"><br><b>실행 로그</b>: 회차별 결과, 오류 논리 스레드에 매핑된 물리 코어 및 자동 CO 조정 내역을 기록합니다.</td>
</tr>
</table>

### DDR5 메모리 오버클럭

슬롯별 SPD, 메모리 칩, JEDEC 타이밍과 EXPO / XMP 프로필을 확인합니다. EXPO에서 목표값을 채우거나 이 앱 또는 Cat-girl memoryOC의 설정을 가져옵니다. 내보내기 전에 주파수, 타이밍과 전압을 확인하세요. 데스크톱에서는 EXPO / XMP를 채울 때 CPU VDDIO도 1.40 V로 설정됩니다. 프로필에 이 항목이 없고, 메인보드 기본값인 1.10 V로는 부팅되지 않을 수 있기 때문입니다.

**BIOS 쓰기** 버튼은 기본 잠금 상태이며 설정에서 전문가 모드를 켜야 잠금이 해제됩니다(메인보드 `AMD_ACPI` 지원 필요). 재부팅 후 메모리 트레이닝이 끝나면 적용값을 확인하세요. SPD 조회와 목표값 편집에는 전문가 모드가 필요하지 않습니다.

#### PMIC 고전압 활성화 조건

`DRAM VDD` 위의 ACPI 메모리 고전압 상태를 클릭하세요. 아래 조건 중 **하나만** 충족해도 ACPI 고전압 요청이 가능합니다.

1. EXPO 고전압 플래그(`SPD[0x347] bit 0 = 1`).
2. 메모리 PMIC가 AGESA APCB 허용 목록에 있습니다.
3. BIOS의 `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` 에서 `VDD Stepping Control` 및 `VDDQ Stepping Control` 를 **모두** `10 mV`로 설정합니다.

> [!IMPORTANT]
> **잠금이 해제되어도 목표 전압이 적용된다는 보장은 없습니다.** 세 번째 방법을 사용해도 메인보드 제조사 허용 목록에 없는 PMIC는 요청을 거부할 수 있습니다. 재부팅 후 메인보드에서 읽은 `DRAM VDD` 및 `DRAM VDDQ`를 목표값과 비교하세요.
>
> 쓰기 상한은 데스크톱 `1.65 V`, 노트북 `1.50 V`이며 권장 전압이 아닙니다. 쓰기 실패 시 [ACPI 고전압 안내](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage) 를 확인하세요.

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="DDR5 메모리 오버클럭 현재값과 목표값"><br><b>메모리 OC</b>: 현재값과 목표값을 비교하며 주파수·타이밍·전압·신호 설정을 편집하고 BIOS에 기록합니다.</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="슬롯별 DDR5 SPD 상세"><br><b>SPD 상세</b>: 슬롯별로 메모리 칩, PMIC 센서, JEDEC 타이밍과 EXPO / XMP 프로필을 확인합니다.</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="ACPI 메모리 고전압 잠금 해제 조건"><br><b>ACPI 고전압</b>: 현재 전압 상한과 3가지 잠금 해제 조건의 충족 여부를 확인합니다.</td>
</tr>
</table>

## 호환성

**Windows 10 / 11 x64**와 관리자 권한이 필요합니다. 지원 기능은 CPU, 메인보드 및 BIOS에 따라 실행 시 감지됩니다.

주요 Ryzen 5000 / 7000 / 9000 시리즈 프로세서의 PM Table이 지원됩니다. 일부 모바일 플랫폼, 신형 모델 또는 새 AGESA 버전에서 전력·전압·주파수 수치가 누락되거나 비정상적인 경우 `logs\` 로그와 CPU, 메인보드, BIOS 버전을 첨부해 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 또는 QQ 그룹으로 제보해 주세요. **실행 로그 → PM Table 내보내기**로 만든 CSV도 첨부할 수 있습니다.

| 기능 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| 코어별 CO, PPT / TDC / EDC | 지원 | 지원 | 지원 |
| Fmax 변경 | — | 지원 | 지원 |
| Curve Shaper | — | — | 지원 |
| CPPC 코어 순위 | BIOS에서 CPPC 활성화 | 지원 | 지원 |

<a id="qq-group"></a>

## 💬 커뮤니티 및 피드백

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

오류 신고와 기능 제안은 [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) 에 남겨 주세요. 질문하거나 튜닝 경험과 결과를 공유하려면 [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) 에 가입하거나 QQ에서 그룹 번호를 검색하세요.

앱 버전, CPU, 메인보드, BIOS 버전과 재현 절차를 알려 주세요. 스크린샷과 로그에서 개인 정보는 가려 주세요.

## 🔧 소스에서 빌드

<details>
<summary>.NET 8 SDK · PowerShell</summary>

저장소 루트에서 PowerShell로 실행하세요.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

출력 폴더는 `publish\` 이며 .NET 8 Desktop Runtime이 필요합니다. 빌드 시 루트에 있는 항목(`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`)을 복사하고 없는 항목은 건너뜁니다. 모든 도구가 필요하면 릴리스 패키지를 다운로드하세요.

</details>

## 🙏 개발자 및 감사의 글

[@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)) 개발. 메모리 오버클럭 기능은 [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC) 와 공동 개발했습니다.

### 외부 구성 요소

| 프로젝트 | 용도 |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Ryzen SMU 접근 및 매개변수 읽기와 쓰기 |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | SMU 명령 및 PM Table 구조 참고 |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | `inpoutx64.dll` 제공 |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | 부하 테스트 엔진 © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | 하드웨어 접근용 커널 드라이버 |

## ⭐ 스타 추이

AMD Ryzen PBO Studio로 튜닝 시간을 줄였다면 다른 Ryzen 사용자도 찾을 수 있도록 [GitHub](https://github.com/lengmo23/RyzenPboStudio) 에서 스타를 눌러 주세요.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · 스타 추이" width="100%">
  </picture>
</a>

## 📄 라이선스

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). [GPL-3.0](../LICENSE) 에 따라 보증 없이 배포됩니다. 외부 구성 요소에는 각각의 라이선스가 적용됩니다. [외부 구성 요소 고지](../THIRD-PARTY-NOTICES.txt) 를 참고하세요.
