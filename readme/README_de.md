<div align="center">

# AMD Ryzen PBO Studio

**Tuning und Stabilitätstests unter Windows für AMD Ryzen 5000, 7000 und 9000**

[![Version](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Version&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Downloads&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Lizenz](https://img.shields.io/badge/Lizenz-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · **Deutsch** · [Español](README_es.md) · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[Neueste Version herunterladen](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Benutzerhandbuch](https://lengmo23.github.io/RyzenPboStudio/en/) · [MCP-Server](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

Mit AMD Ryzen PBO Studio stellst du den Curve Optimizer (CO) pro Kern ein, beobachtest Takt, Temperatur und Leistungsaufnahme in Echtzeit und prüfst die Stabilität mit y-cruncher. Meldet der Test einen fehlerhaften Thread, erkennt die App den zugehörigen Kern und kann dessen CO automatisch anpassen und erneut testen.

Du kannst auch DDR5-SPD-Daten und EXPO-/XMP-Profile einsehen und auf kompatiblen Mainboards Speichertakt, Timings und Spannungen einstellen.

Du kannst auch einen KI-Agenten wie Claude Code oder Codex verbinden und ihn testen und abstimmen lassen. Siehe [KI-Tuning über MCP](#mcp).

![PBO-Tuning und Live-Überwachung](../docs/images/pbo-tuning.png)

## 📦 Download

Öffne [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), klappe **Assets** auf und wähle die Datei anhand der Endung:

| Dateiendung | Wann wählen | Inhalt |
| --- | --- | --- |
| **`-net8contained.zip`** (für Einsteiger) | .NET 8 unklar oder direkt nach dem Entpacken starten | App + .NET 8 Runtime + y-cruncher + PawnIO-Installer |
| **`-lite.zip`** | [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) bereits installiert, kleinerer Download | App + y-cruncher + PawnIO-Installer (ohne Runtime) |
| **`-update.zip` / `-net8patch-*.zip`** | **Für automatische App-Updates** | Nur App-Updatedateien (ohne y-cruncher und Tools) |

> [!WARNING]
> PBO- und Speicheränderungen können Rechenfehler, Bluescreens, Neustarts oder Datenverlust verursachen. Scheitert das Speichertraining, startet der PC womöglich nicht. Speichere deine Arbeit und prüfe vor BIOS-Schreibvorgängen Zielwerte und Wiederherstellungsverfahren des Mainboards.

1. **Entpacke das gesamte Archiv** und starte `AMD Ryzen PBO Studio.exe` als Administrator.
2. Bestätige bei Bedarf die Installation des mitgelieferten [PawnIO](https://pawnio.eu)-Treibers. Prüfe unter **PBO-Tuning** Kerntakte, CO und Leistungsaufnahme.
3. Notiere dir vor dem ersten Test deine aktuellen CO-/CS- und FMax-Werte. Wechsle zu **Stabilitätstest**, klicke bei Bedarf auf **Spannungsabgleich**, um erste CO-Startwerte je Kern zu erzeugen, stelle CO/CS ein, wähle **Manuell** und **Alle Kerne**, markiere die Tests und klicke auf **Test starten**.
4. Prüfe die Runden im **Laufprotokoll**. Nach erfolgreichem Abschluss stehen die CO-Werte in `profiles\final_offsets.txt`. Das Ergebnis gilt nur für die getesteten Lasten. Prüfe auch Alltagsanwendungen, bevor du PBO beim Start automatisch anwendest.

<a id="mcp"></a>

## 🤖 KI-Tuning über MCP

Ab Version 4.1.0 unterstützt die App das Übertakten durch KI über MCP. Mit [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP) können KI-Agenten wie Claude Code, Codex und Cursor Messwerte lesen, Stabilitätstests ausführen, CO / CS / PBO anpassen und Speicher-Zielwerte für dich eintragen.

1. **Installieren**: Schicke diesen Text an einen KI-Agenten, der auf deinem PC Befehle ausführen kann. Er installiert dann alles selbst. Für die manuelle Installation lädst du das Paket unter [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) herunter und folgst der [Installationsanleitung (Englisch)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Installiere RyzenPboStudio-MCP für mich nach der Installationsanleitung im Repository: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **Zugriff erlauben**: Schalte in der App **Einstellungen → MCP-Steuerung** ein und starte den Agenten neu.
3. **Loslegen**: Sag dem Agenten, was du möchtest, zum Beispiel „Zeig mir den aktuellen Zustand meiner CPU“, „Übertakte meine CPU“ oder „Übertakte meinen Arbeitsspeicher“.

Die MCP-Steuerung ist standardmäßig ausgeschaltet und nimmt nur Verbindungen von diesem PC an. Jeder Schreibvorgang senkt CO oder CS um höchstens `5`, und die PBO-Werte sind begrenzt. Der Spannungsabgleich senkt CO schrittweise und kann weiter gehen. **Nur du kannst Speichereinstellungen ins BIOS schreiben.** Bricht ein von der KI gestarteter Test durch einen Absturz ab, wird er nicht automatisch fortgesetzt: Du entscheidest, ob du ihn fortsetzt oder die KI übernimmt.

> [!IMPORTANT]
> **KI hat nicht immer recht.** Ihre Werte und Schlussfolgerungen sind nur Anhaltspunkte. Maßgeblich ist, wie stabil dein PC in Stresstests und im Alltag tatsächlich läuft. Kehre bei Fehlern, Bluescreens oder Neustarts zu den letzten stabilen Einstellungen zurück und prüfe jeden Wert selbst, bevor du Speichereinstellungen ins BIOS schreibst.

## ✨ Funktionen

### Abstimmung und Überwachung pro Kern

- **PBO-Tuning** — Ändere CO je Kern sowie PPT, TDC, EDC und bei Unterstützung FMax. Ryzen 9000 bietet mit Curve Shaper (CS) fünf Frequenz- und drei Temperaturbereiche. Die Karten für CO, CS und PBO lassen sich jeweils in einem eigenen Fenster öffnen.
- **Einzelkernmessung** — Lies Takt, effektiven Takt und Core VID nacheinander je Kern aus.
- **Spannungsabgleich** — **Kernfunktion.** Vergleicht Spannungen bei gleichem Takt mit einem Referenzkern je CCD und trägt CO-Vorschläge in den Editor ein. Die Werte werden nicht automatisch gespeichert; prüfe die CO-Stabilität danach unbedingt im Stresstest.
- **HTFmax-Test und Kerntaktlimits** — Beobachte die Taktgrenze bei steigender Temperatur und begrenze den Maximaltakt einzelner Kerne.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="HTFmax-Testkurve"><br><b>HTFmax-Test</b>: Verfolgt die Taktgrenze bei steigender Temperatur, inkl. Nur-Aufzeichnen-Modus und CSV-Export.</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="Kerntaktlimits"><br><b>Kerntaktlimits</b>: Kalibriert oder justiert CPPC MaxPerf je Kern pro CCD, optional mit Autostart-Anwendung.</td>
</tr>
</table>

#### Die 5 Schritte des Spannungsabgleichs

Nach dem Klick auf **Spannungsabgleich** und der Wahl des Start-CO führt das Programm diese Schritte automatisch aus:

1. **Start-CO setzen**: Alle Kerne erhalten denselben Start-CO. CS bleibt unverändert.
2. **Einzelkern-Messung**: Takt und Spannung jedes Kerns werden gemessen. Je CCD wird unter den CPPC-Top-Kernen derjenige mit der niedrigsten Spannung bei gleichem Takt zum Referenzkern.
3. **Spannungsabgleich**: Die Spannungen werden bei gleichem Takt verglichen. Bei Kernen, die mehr als 5 mV über dem Referenzkern liegen, wird CO schrittweise abgesenkt und der CCD nach jeder Runde neu gemessen, bis zu 8 Runden.
4. **Taktabgleich**: CO wird für den ganzen CCD in Runden zu je 4 Stufen abgesenkt, bis der Takt nicht mehr steigt. Wird vorher FMax erreicht, folgen 3 weitere Runden, um die Spannung zu senken. Danach wird CO vom niedrigsten fehlerfrei gemessenen Wert um 2 angehoben. Danach werden alle Kerne neu gemessen und Kerne, die mehr als 15 MHz unter dem schnellsten liegen, einzeln feinjustiert. Änderungen ohne Gewinn werden zurückgenommen.
5. **Erneuter Spannungsabgleich**: Eine CO-Stufe verändert die Spannung je Kern unterschiedlich stark, daher gehen die Spannungen nach Schritt 4 wieder auseinander. Schritt 3 wird mit dem abgesenkten CO wiederholt, bis zu 4 Runden je CCD.

Ein Kern mit Rechenfehler kehrt zum letzten fehlerfreien CO zurück und wird nicht weiter abgesenkt. Bei einem Abbruch bleibt der aktuelle CO erhalten.

### Stresstests nach Kern oder CCD

Teste alle oder ausgewählte Kerne, ein CCD oder alle CCDs nacheinander. Empfohlen wird der Modus **Sequenziell**.

| Modus | Ablauf & Anpassung | Standardplan & Richtwert |
| --- | --- | --- |
| **Einzeltest** | Wähle 1 Eintrag aus den 8 y-cruncher-Stresstests (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) oder `YC018` (speicherintensiver Pi-5b/10b-Benchmark, stets alle Kerne); Rundenzahl und Dauer frei einstellbar. | `VT3` × 10 Runden, 2 Min./Runde (~20 Min.); `YC018` hardwareabhängig |
| **Sequenziell (für Einsteiger)** | Schließt alle Runden jedes Tests nacheinander ab; Testliste, Rundenzahl und Dauer sind anpassbar. | `VT3` 20 Runden → `BKT` 10 → `SVT` 10, 2 Min./Runde (~80 Min.) |
| **Kombiniert** | Führt je Runde alle gewählten Tests nacheinander aus; Testauswahl, Gesamtrunden und Dauer pro Test sind anpassbar. | `VT3 → BKT → SVT` (je 2 Min.) × 10 Runden (~6 Min./Runde, ~60 Min. gesamt) |

Die Zeiten gelten für eine Testauswahl; bei Fehlern und Wiederholungen verlängert sich die Gesamtdauer. Bei einzeln getesteten CCDs läuft das gesamte Programm pro CCD.

#### Fehlerbehandlung und automatische CO-Korrektur

Meldet y-cruncher einen Fehler, ordnet die App den betroffenen logischen Thread dem zugehörigen physischen Kern zu. Im Automatikmodus wird nur der CO der betroffenen physischen Kerne um die eingestellte Schrittweite zurückgenommen, alle anderen Kerne bleiben unverändert und die aktuelle Runde wird wiederholt.

| Fehlerfall | Manueller Modus | Automatikmodus |
| --- | --- | --- |
| Fehlerhafter Kern erkannt | Fehler melden und ohne Änderung anhalten | Nur betroffene physische Kerne zurücknehmen (dedupliziert, einmal je Kern und Runde) |
| y-cruncher stürzt ohne Kernangabe ab | Fehler melden und ohne Änderung anhalten | Nur Kerne im aktuellen Testbereich zurücknehmen; übrige bleiben unverändert |

Der manuelle Modus dient zum Prüfen bestehender Einstellungen; der Automatikmodus konvergiert CO je Kern automatisch. Die Schrittweite reicht von `+1` bis `+5` (Standard `+2`), die CO-Obergrenze liegt bei `+30`; ohne weiteren Spielraum stoppt der Test automatisch.

### Protokoll und Fortsetzung

Das Protokoll zeigt fehlerhafte Threads, zugehörige physische Kerne und CO-Korrekturen. Protokolle liegen in `logs\`, Einstellungen und Fortschritt in `profiles\`.

**Tritt während eines Tests ein Systemabsturz oder Stromausfall auf, startet die App nach dem Neustart und der Windows-Anmeldung automatisch und setzt den unterbrochenen Abschnitt fort.** Standardmäßig werden alle aktiven CO-Einträge um einen Schritt zurückgenommen; bei manueller Übernahme bleiben deine manuellen Werte erhalten.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="Stabilitätstest, Kernauswahl und CO-Optionen"><br><b>Stabilitätstest</b>: Einzel-, Sequenziell- und Kombiniert-Modi, Kernauswahl sowie Einzelkernmessung und Spannungsabgleich.</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="Laufprotokoll und Testverlauf"><br><b>Laufprotokoll</b>: Zeichnet jede Runde, fehlerhafte Threads samt physischem Kern und jede automatische CO-Korrektur auf.</td>
</tr>
</table>

### DDR5-Übertaktung

Prüfe SPD, Speicherchips, JEDEC-Timings und EXPO-/XMP-Profile je Steckplatz. Übernimm Zielwerte aus EXPO oder importiere Profile dieser App oder von Cat-girl memoryOC. Prüfe Takt, Timings und Spannungen vor dem Export. Auf Desktops setzt das Ausfüllen aus EXPO / XMP auch CPU VDDIO auf 1,40 V: Das Profil enthält diesen Wert nicht, und mit dem Mainboard-Standard von 1,10 V startet der PC unter Umständen nicht.

**Ins BIOS schreiben** ist standardmäßig gesperrt und wird über den Expertenmodus in den Einstellungen freigeschaltet (erfordert `AMD_ACPI`-Unterstützung des Mainboards). Prüfe die Werte nach Neustart und Speichertraining. SPD-Anzeige und Zielwertbearbeitung sind ohne Expertenmodus möglich.

#### Voraussetzungen für erhöhte PMIC-Spannung

Klicke über `DRAM VDD` auf den ACPI-Hochspannungsstatus. **Eine** der folgenden Bedingungen genügt für erhöhte Spannungsanforderungen.

1. EXPO-Hochspannungsbit (`SPD[0x347] bit 0 = 1`).
2. Der PMIC steht auf der AGESA-APCB-Freigabeliste.
3. Stelle im BIOS unter `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` **beide** Optionen `VDD Stepping Control` und `VDDQ Stepping Control` auf `10 mV`.

> [!IMPORTANT]
> **Die Freigabe garantiert keine Übernahme.** Bei Option 3 kann ein vom Mainboardhersteller nicht freigegebener PMIC die Anforderung ablehnen. Vergleiche nach dem Neustart die Mainboard-Messwerte für `DRAM VDD` und `DRAM VDDQ` mit den Zielwerten.
>
> Die Schreibgrenzen von `1.65 V` für Desktop-PCs und `1.50 V` für Notebooks sind keine Empfehlungen. Bei Fehlern hilft die [ACPI-Anleitung](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="DDR5-Übertaktung Ist- und Zielwerte"><br><b>Speicher-OC</b>: Ist- und Zielwerte für Takt, Timings, Spannungen und Signale vergleichen und ins BIOS schreiben.</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="DDR5-SPD-Details je Steckplatz"><br><b>SPD-Details</b>: Speicherchips, PMIC-Sensoren, JEDEC-Timings und EXPO-/XMP-Profile je Steckplatz prüfen.</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="ACPI-Hochspannungsvoraussetzungen"><br><b>ACPI-Hochspannung</b>: Aktive Spannungsgrenze und Status der drei Freigabebedingungen prüfen.</td>
</tr>
</table>

## Kompatibilität

Erforderlich sind **Windows 10 / 11 x64** und Administratorrechte. Verfügbare Funktionen hängen von CPU, Mainboard und BIOS ab und werden zur Laufzeit erkannt.

PM Tables der meisten gängigen Ryzen-5000-, 7000- und 9000-Prozessoren werden unterstützt. Falls auf einzelnen Mobilplattformen, neueren Modellen oder nach einem AGESA-Update Leistungs-, Spannungs- oder Taktwerte fehlen oder unplausibel sind, sende bitte die Protokolle aus `logs\` samt CPU-, Mainboard- und BIOS-Angaben über [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) oder die QQ-Gruppe. Du kannst auch die CSV-Datei aus **Laufprotokoll → PM Table exportieren** anhängen.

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
