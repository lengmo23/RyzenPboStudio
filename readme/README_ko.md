<div align="center">

# AMD Ryzen PBO Studio

**AMD Ryzen 5000, 7000, 9000 시리즈용 Windows 튜닝 및 안정성 테스트 도구**

[![최신 버전](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=%EC%B5%9C%EC%8B%A0%20%EB%B2%84%EC%A0%84&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![다운로드](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=%EB%8B%A4%EC%9A%B4%EB%A1%9C%EB%93%9C&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![라이선스](https://img.shields.io/badge/%EB%9D%BC%EC%9D%B4%EC%84%A0%EC%8A%A4-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · **한국어** · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[최신 버전 다운로드](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [사용 가이드](https://lengmo23.github.io/RyzenPboStudio/en/)

</div>

AMD Ryzen PBO Studio에서 코어별 Curve Optimizer(CO)를 조정하고 주파수, 온도, 소비 전력을 실시간으로 확인하며 y-cruncher로 안정성을 검증할 수 있습니다. 오류가 발생한 스레드의 물리 코어를 찾아 CO 조정과 재테스트를 자동으로 진행할 수도 있습니다.

DDR5 SPD 정보와 EXPO / XMP 프로필을 확인하고 호환 메인보드에서 메모리 주파수, 타이밍, 전압을 조정할 수 있습니다.

![PBO 튜닝 및 실시간 모니터링](../docs/images/pbo-tuning.png)

## 📦 다운로드 및 첫 실행

[GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) 의 **Assets**에서 파일 이름 끝부분을 확인하세요. 두 패키지 모두 y-cruncher와 PawnIO 설치 프로그램을 포함합니다.

| 사용 환경 | 패키지 |
| --- | --- |
| .NET 8 설치 여부가 불확실하거나 압축 해제 후 바로 실행하려는 경우 | **`-net8contained.zip`** 런타임 포함 |
| [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) 설치 완료 | **`-lite.zip`** 용량이 작은 버전 |

`update`와 `net8patch`는 자동 업데이트용입니다.

> [!WARNING]
> PBO 및 메모리 설정을 바꾸면 연산 오류, 블루스크린, 재부팅 또는 데이터 손실이 발생할 수 있습니다. 메모리 트레이닝 실패 시 부팅이 안 될 수 있습니다. 작업을 저장하고 BIOS에 쓰기 전에 목표값과 메인보드 복구 방법을 확인하세요.

1. 쓰기 가능한 폴더에 `tools`와 `lang`을 포함해 **모두 압축 해제**하고 `AMD Ryzen PBO Studio.exe` 를 관리자 권한으로 실행하세요.
2. 안내가 나오면 동봉된 [PawnIO](https://pawnio.eu) 드라이버 설치에 동의하세요. PBO 튜닝 화면에서 코어별 주파수, CO 및 소비 전력을 확인하세요.
3. 처음에는 현재 설정을 유지하세요. 안정성 테스트에서 수동 모드와 모든 코어를 선택하고 항목을 고른 뒤 테스트를 시작하세요.
4. 실행 로그에서 회차별 결과를 확인하세요. 모두 통과하면 `profiles\final_offsets.txt` 에 최종 CO가 저장됩니다. 선택한 부하에만 해당하는 결과이므로 시작 시 PBO 자동 적용을 켜기 전에 평소 사용하는 앱에서도 확인하세요.

## ✨ 주요 기능

### 코어별 튜닝 및 모니터링

- **PBO 튜닝** — 코어별 CO와 PPT, TDC, EDC 및 지원 모델의 FMax를 조정합니다. Ryzen 9000은 Curve Shaper(CS)로 주파수 5단계와 온도 3단계 조합별 오프셋을 설정할 수 있습니다.
- **단일 코어 측정** — 설정을 변경하지 않고 각 코어의 주파수, 유효 주파수, VID와 Core VID를 차례로 측정합니다.
- **전압 정렬** — CCD별 기준 코어와 동일 주파수에서 전압을 비교해 CO 후보를 편집기에 채웁니다. 자동 저장되지 않으므로 부하 테스트로 검증한 후 직접 저장하세요.
- **HTFmax 테스트 및 코어별 주파수 제한** — 온도가 오를 때 주파수 상한이 어떻게 변하는지 확인하고 코어별 최대 주파수를 제한합니다.

<details>
<summary>HTFmax 테스트 및 코어별 주파수 제한</summary>

![HTFmax](../docs/images/htfmax-test.png)
![HTFmax 테스트 및 코어별 주파수 제한](../docs/images/per-core-limit.png)

</details>

### 코어 또는 CCD별 부하 테스트

모든 코어, 선택한 코어, 특정 CCD 또는 각 CCD를 차례로 테스트할 수 있습니다. 처음에는 **순차 테스트**의 기본 설정을 권장합니다.

| 방식 | 실행 순서 | 기본 시간 |
| --- | --- | --- |
| **단일 테스트** | 하나 이상의 항목을 선택하고 횟수와 회차별 시간을 설정합니다. | 회차당 각 항목 2분 |
| **순차 테스트(초보자 권장)** | VT3 20회 완료 후 BKT 10회, SVT 10회를 실행합니다. | 회당 2분, 총 약 80분 |
| **조합 테스트** | VT3 → BKT → SVT를 한 회로 묶어 10회 반복합니다. | 항목당 2분, 회당 약 6분, 총 약 60분 |

예상 시간은 한 범위 기준이며 항목 전환과 재시도 시간은 제외합니다. CCD별 테스트에서는 각 CCD가 전체 과정을 반복합니다.

#### 부하 테스트에서 오류가 나면 어떤 코어가 바뀌나요?

모든 코어의 Curve Optimizer(CO)를 `-20`으로 설정하고 8회차에 y-cruncher가 오류를 보고했다고 가정해 보겠습니다. 앱은 오류가 발생한 논리 스레드에 해당하는 물리 코어를 찾습니다. 코어 3만 문제라면 자동 모드에서 기본 조정 폭을 적용해 코어 3을 `-18`로 바꾸고 나머지는 `-20`으로 유지한 채 해당 회차를 처음부터 다시 실행합니다.

| 결과 | 수동 모드 | 자동 모드 |
| --- | --- | --- |
| 오류 코어 확인 가능 | 설정을 유지하고 알림 후 중지 | 문제가 있는 물리 코어마다 CO를 한 번씩 조정 |
| y-cruncher가 비정상 종료되어 코어 확인 불가 | 설정을 유지하고 알림 후 중지 | 현재 테스트 범위 안의 코어만 CO 조정 |

**현재 설정만 검증하려면 수동 모드를 선택하세요.** 자동 모드는 CO를 조정하고 다시 테스트합니다. 조정 폭은 `+1`~`+5`이며 기본값은 `+2`입니다. 상한인 `+30`까지 더 이상 조정할 수 없으면 중지합니다.

![부하 테스트에서 오류가 나면 어떤 코어가 바뀌나요?](../docs/images/stability-test.png)

### 로그 및 중단 후 재개

실행 로그에 오류 스레드, 해당 물리 코어와 CO 조정 내역이 표시됩니다. 로그는 `logs\` 에, 설정과 진행 상황은 `profiles\` 에 저장됩니다.

**시스템이 멈추거나 전원이 끊긴 경우** Windows에 다시 로그인하면 중단된 단계부터 재개할 수 있습니다. 복구 시 활성화된 모든 CO 슬롯을 한 단계씩 되돌립니다. 대기 중 수동 제어로 전환했다면 수동 설정값을 유지합니다.

<details>
<summary>로그 및 중단 후 재개</summary>

![로그 및 중단 후 재개](../docs/images/logging.png)

</details>

### DDR5 메모리 오버클럭

슬롯별 SPD, 메모리 칩, JEDEC 타이밍과 EXPO / XMP 프로필을 확인합니다. EXPO에서 목표값을 채우거나 이 앱 또는 Cat-girl memoryOC의 설정을 가져옵니다. 내보내기 전에 주파수, 타이밍과 전압을 확인하세요.

![DDR5 메모리 오버클럭](../docs/images/memory-oc.png)

**BIOS 쓰기**에는 메인보드의 `AMD_ACPI` 지원과 설정의 전문가 모드가 필요합니다. 재부팅 후 메모리 트레이닝이 끝나면 적용값을 확인하세요. SPD 조회와 목표값 편집은 일반 모드에서도 가능합니다.

#### PMIC 고전압 활성화 조건

`DRAM VDD` 위의 ACPI 메모리 고전압 상태를 클릭하세요. 아래 조건 중 **하나만** 충족해도 ACPI 고전압 요청이 가능합니다.

1. EXPO 고전압 플래그가 설정되어 있습니다(`SPD[0x347] bit 0 = 1`).
2. 메모리 PMIC가 AGESA APCB 허용 목록에 있습니다.
3. BIOS의 `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` 에서 `VDD Stepping Control` 및 `VDDQ Stepping Control` 를 **모두** `10 mV`로 설정합니다.

> [!IMPORTANT]
> **잠금이 해제되어도 목표 전압이 적용된다는 보장은 없습니다.** 세 번째 방법을 사용해도 메인보드 제조사 허용 목록에 없는 PMIC는 요청을 거부할 수 있습니다. 재부팅 후 메인보드에서 읽은 `DRAM VDD` 및 `DRAM VDDQ`를 목표값과 비교하세요.
>
> 쓰기 상한은 데스크톱 `1.65 V`, 노트북 `1.50 V`이며 권장 전압이 아닙니다. 쓰기 실패 시 [ACPI 고전압 안내](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage) 를 확인하세요.

<details>
<summary>SPD · PMIC 고전압 활성화 조건</summary>

![DDR5 SPD](../docs/images/spd-details.png)
![PMIC 고전압 활성화 조건](../docs/images/acpi-hv.png)

</details>

## 호환성

**Windows 10 / 11 x64**, 관리자 권한과 정상 작동하는 PawnIO 드라이버가 필요합니다. 앱이 CPU, 메인보드 및 BIOS에 따라 지원 기능을 확인합니다.

| 기능 | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| 코어별 CO, PPT / TDC / EDC | 지원 | 지원 | 지원 |
| FMax 변경 | — | 지원 | 지원 |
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
