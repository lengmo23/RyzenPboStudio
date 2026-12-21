<div align="center">

# AMD Ryzen PBO Studio

**Tuning und Stabilitätstests unter Windows für AMD Ryzen 5000, 7000 und 9000**

[![Version](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Version&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Downloads&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Lizenz](https://img.shields.io/badge/Lizenz-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · **Deutsch** · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[Neueste Version herunterladen](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Benutzerhandbuch](https://lengmo23.github.io/RyzenPboStudio/en/)

</div>

Mit AMD Ryzen PBO Studio stellst du den Curve Optimizer (CO) pro Kern ein, beobachtest Takt, Temperatur und Leistungsaufnahme in Echtzeit und prüfst die Stabilität mit y-cruncher. Meldet der Test einen fehlerhaften Thread, erkennt die App den zugehörigen Kern und kann dessen CO automatisch anpassen und erneut testen.

Du kannst auch DDR5-SPD-Daten und EXPO-/XMP-Profile einsehen und auf kompatiblen Mainboards Speichertakt, Timings und Spannungen einstellen.

![PBO-Tuning und Live-Überwachung](../docs/images/pbo-tuning.png)

## 📦 Download und erster Start

Wähle bei [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) unter **Assets** das Paket anhand der Dateiendung. Beide enthalten y-cruncher und das PawnIO-Installationsprogramm.

| System | Paket |
| --- | --- |
| .NET 8 unklar oder direkt nach dem Entpacken starten | **`-net8contained.zip`** mit Laufzeitumgebung |
| [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) installiert | **`-lite.zip`** kleinerer Download |

`update` und `net8patch` dienen der automatischen Aktualisierung.

> [!WARNING]
> PBO- und Speicheränderungen können Rechenfehler, Bluescreens, Neustarts oder Datenverlust verursachen. Scheitert das Speichertraining, startet der PC womöglich nicht. Speichere deine Arbeit und prüfe vor BIOS-Schreibvorgängen Zielwerte und Wiederherstellungsverfahren des Mainboards.

1. **Entpacke alles** samt `tools` und `lang` in einen beschreibbaren Ordner. Starte `AMD Ryzen PBO Studio.exe` als Administrator.
2. Bestätige bei Bedarf die Installation des mitgelieferten [PawnIO](https://pawnio.eu)-Treibers. Prüfe unter **PBO-Tuning** Kerntakte, CO und Leistungsaufnahme.
3. Lass zunächst alle Werte unverändert. Wähle im **Stabilitätstest** die Optionen **Manuell** und **Alle Kerne**, markiere die Tests und klicke auf **Test starten**.
4. Prüfe die Runden im **Laufprotokoll**. Nach erfolgreichem Abschluss stehen die CO-Werte in `profiles\final_offsets.txt`. Das Ergebnis gilt nur für die getesteten Lasten. Prüfe auch Alltagsanwendungen, bevor du PBO beim Start automatisch anwendest.

## ✨ Funktionen

### Abstimmung und Überwachung pro Kern

- **PBO-Tuning** — Ändere CO je Kern sowie PPT, TDC, EDC und bei Unterstützung FMax. Ryzen 9000 bietet mit Curve Shaper (CS) fünf Frequenz- und drei Temperaturbereiche.
- **Einzelkernmessung** — Lies Takt, effektiven Takt, VID und Core VID nacheinander je Kern aus, ohne Einstellungen zu ändern.
- **Spannungsabgleich** — Die App vergleicht Spannungen bei gleichem Takt mit einem Referenzkern je CCD und trägt CO-Vorschläge in den Editor ein. Prüfe sie unter Last und speichere sie manuell.
- **HTFmax-Test und Kerntaktlimits** — Beobachte die Taktgrenze bei steigender Temperatur und begrenze den Maximaltakt einzelner Kerne.

<details>
<summary>HTFmax-Test und Kerntaktlimits</summary>

![HTFmax](../docs/images/htfmax-test.png)
![HTFmax-Test und Kerntaktlimits](../docs/images/per-core-limit.png)

</details>

### Stresstests nach Kern oder CCD

Teste alle oder ausgewählte Kerne, ein CCD oder alle CCDs nacheinander. Für den Einstieg empfehlen wir **Sequenziell** mit Standardwerten.

| Modus | Ablauf | Standarddauer |
| --- | --- | --- |
| **Einzeltest** | Wähle einen oder mehrere Tests und bestimme Rundenzahl und Dauer. | 2 Min. je Test und Runde |
| **Sequenziell (für Einsteiger)** | Erst 20 Runden VT3, dann 10 BKT und 10 SVT. | 2 Min. je Runde, insgesamt ca. 80 Min. |
| **Kombiniert** | In jeder der 10 Runden laufen VT3 → BKT → SVT. | 2 Min. je Test, ca. 6 Min. je Runde und 60 Min. insgesamt |

Die Zeiten gelten für eine Auswahl ohne Wechsel und Wiederholungen. Bei einzeln getesteten CCDs läuft das gesamte Programm pro CCD.

#### Welche Kerne ändern sich bei einem Testfehler?

Angenommen, der Curve Optimizer (CO) steht für alle Kerne auf `-20`. In Runde 8 meldet y-cruncher einen Fehler. Die App ordnet den betroffenen logischen Thread dem physischen Kern zu. Ist nur Kern 3 betroffen, setzt die Automatik ihn mit der Standardschrittweite auf `-18`, belässt alle anderen bei `-20` und wiederholt die ganze Runde.

| Ergebnis | Manuell | Automatisch |
| --- | --- | --- |
| Betroffene Kerne bekannt | Fehler melden und ohne Änderung anhalten | CO je betroffenem physischem Kern einmal zurücknehmen |
| y-cruncher stürzt ohne Kernangabe ab | Fehler melden und ohne Änderung anhalten | CO nur für die aktuell getesteten Kerne zurücknehmen |

**Zur Prüfung der aktuellen Werte eignet sich der manuelle Modus.** Die Automatik korrigiert CO und testet erneut. Die Schrittweite reicht von `+1` bis `+5` (Standard `+2`). Ist bis zur Grenze von `+30` keine Korrektur mehr möglich, endet der Test.

![Welche Kerne ändern sich bei einem Testfehler?](../docs/images/stability-test.png)

### Protokoll und Fortsetzung

Das Protokoll zeigt fehlerhafte Threads, zugehörige physische Kerne und CO-Korrekturen. Protokolle liegen in `logs\`, Einstellungen und Fortschritt in `profiles\`.

**Nach einem Systemabsturz oder Stromausfall** kannst du den unterbrochenen Abschnitt nach der Windows-Anmeldung fortsetzen. Alle aktiven CO-Einträge gehen einen Schritt zurück. Bei manueller Übernahme im Leerlauf bleiben deine Werte erhalten.

<details>
<summary>Protokoll und Fortsetzung</summary>

![Protokoll und Fortsetzung](../docs/images/logging.png)

</details>

### DDR5-Übertaktung

Prüfe SPD, Speicherchips, JEDEC-Timings und EXPO-/XMP-Profile je Steckplatz. Übernimm Zielwerte aus EXPO oder importiere Profile dieser App oder von Cat-girl memoryOC. Prüfe Takt, Timings und Spannungen vor dem Export.

![DDR5-Übertaktung](../docs/images/memory-oc.png)

**Ins BIOS schreiben** erfordert `AMD_ACPI` auf dem Mainboard und den Expertenmodus in den Einstellungen. Prüfe die Werte nach Neustart und Speichertraining. SPD-Anzeige und Zielwertbearbeitung sind ohne Expertenmodus möglich.

#### Voraussetzungen für erhöhte PMIC-Spannung

Klicke über `DRAM VDD` auf den ACPI-Hochspannungsstatus. **Eine** der folgenden Bedingungen genügt für erhöhte Spannungsanforderungen.

1. Das EXPO-Hochspannungsbit ist gesetzt (`SPD[0x347] bit 0 = 1`).
2. Der PMIC steht auf der AGESA-APCB-Freigabeliste.
3. Stelle im BIOS unter `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` **beide** Optionen `VDD Stepping Control` und `VDDQ Stepping Control` auf `10 mV`.

> [!IMPORTANT]
> **Die Freigabe garantiert keine Übernahme.** Bei Option 3 kann ein vom Mainboardhersteller nicht freigegebener PMIC die Anforderung ablehnen. Vergleiche nach dem Neustart die Mainboard-Messwerte für `DRAM VDD` und `DRAM VDDQ` mit den Zielwerten.
>
> Die Schreibgrenzen von `1.65 V` für Desktop-PCs und `1.50 V` für Notebooks sind keine Empfehlungen. Bei Fehlern hilft die [ACPI-Anleitung](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<details>
<summary>SPD · Voraussetzungen für erhöhte PMIC-Spannung</summary>

![DDR5 SPD](../docs/images/spd-details.png)
![Voraussetzungen für erhöhte PMIC-Spannung](../docs/images/acpi-hv.png)

</details>

## Kompatibilität

Erforderlich sind **Windows 10 / 11 x64**, Administratorrechte und ein funktionierender PawnIO-Treiber. Die App ermittelt die verfügbaren Funktionen anhand von CPU, Mainboard und BIOS.

| Funktion | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO je Kern, PPT / TDC / EDC | Ja | Ja | Ja |
| FMax ändern | — | Ja | Ja |
| Curve Shaper | — | — | Ja |
| CPPC-Kernrangfolge | CPPC im BIOS aktivieren | Ja | Ja |

<a id="qq-group"></a>

## 💬 Austausch und Feedback

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

Melde Fehler und Funktionswünsche über [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues). Für Fragen, Tipps und Testergebnisse tritt [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) bei oder suche in QQ nach der Gruppennummer.

Nenne App-Version, CPU, Mainboard, BIOS-Version und Schritte zur Reproduktion. Entferne persönliche Daten aus Bildern und Protokollen.

## 🔧 Aus dem Quellcode erstellen

<details>
<summary>.NET 8 SDK · PowerShell</summary>

Führe im Stammverzeichnis des Repositorys folgenden PowerShell-Befehl aus.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

Die Ausgabe in `publish\` benötigt .NET 8 Desktop Runtime. Der Build kopiert vorhandene Einträge aus dem Stammverzeichnis (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) und überspringt fehlende. Das vollständige Paket findest du in den Releases.

</details>

## 🙏 Autoren und Danksagung

Entwickelt von [@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)). Speicherübertaktung gemeinsam mit [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC).

### Drittanbieterkomponenten

| Projekt | Aufgabe |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Zugriff auf Ryzen-SMU und Parameter |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | Referenz für SMU-Befehle und PM-Tabellen |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | Liefert `inpoutx64.dll` |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | Stresstest-Engine © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | Kerneltreiber für Hardwarezugriff |

## ⭐ Star-Verlauf

Spart dir AMD Ryzen PBO Studio Zeit, gib dem Projekt auf [GitHub](https://github.com/lengmo23/RyzenPboStudio) einen Stern, damit andere Ryzen-Nutzer es leichter finden.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Star-Verlauf" width="100%">
  </picture>
</a>

## 📄 Lizenz

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Veröffentlicht unter [GPL-3.0](../LICENSE) ohne Gewährleistung. Für Drittanbieterkomponenten gelten eigene Lizenzen. Siehe [Lizenzhinweise](../THIRD-PARTY-NOTICES.txt).
