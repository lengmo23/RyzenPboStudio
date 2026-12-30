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

AMD Ryzen PBO Studio ermöglicht die Abstimmung einzelner Kerne und Stabilitätstests mit y-cruncher. Bei einem Fehler ordnet die Anwendung den gemeldeten Thread dem betroffenen Kern zu. Auf kompatiblen Mainboards lassen sich außerdem DDR5-Module auslesen und Speichereinstellungen für das BIOS vorbereiten.

[Erste Schritte](#start) · [KI-Tuning](#mcp) · [PBO](#pbo) · [Spannungsabgleich](#alignment) · [Stabilitätstests](#stability) · [DDR5](#ddr5)

> [!IMPORTANT]
> Kürzlich haben wir eine auf unserem Quellcode basierende Version entdeckt, in der der ursprüngliche Autor nicht genannt wurde. Wir begrüßen Weiterentwicklungen. Eigene Änderungen können Sie unter Ihrem Namen kennzeichnen. **Bitte behalten Sie bei der Weitergabe die ursprüngliche Autorenangabe und die Urheberrechtshinweise bei.** [Hinweise zur Weitergabe und Beispiel](#attribution)

<a id="start"></a>

## 📦 Download und erster Start

Die beiden Pakete für die Erstinstallation stehen auf [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) unter **Assets** bereit. Beide enthalten die Anwendung, y-cruncher und das Installationsprogramm für PawnIO.

- **`-net8contained.zip`** enthält .NET 8 und eignet sich auch für Systeme mit unbekannter oder fehlender .NET-Version.
- Das kleinere Paket **`-lite.zip`** setzt die [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) voraus.

Für automatische Updates verwendet die Anwendung `-update.zip` und `-net8patch-*.zip`. Diese Pakete enthalten keine zusätzlichen Tools.

Das Archiv vollständig entpacken und `AMD Ryzen PBO Studio.exe` als Administrator starten. Auf Aufforderung die Installation des mitgelieferten [PawnIO](https://pawnio.eu)-Treibers bestätigen. Vor der ersten Änderung die aktuellen Werte für CO, CS und Fmax notieren.

> [!WARNING]
> Änderungen an PBO- oder Speichereinstellungen können Rechenfehler, Bluescreens, Neustarts oder Datenverlust verursachen. Ein fehlgeschlagenes Speichertraining kann den Systemstart verhindern. Vor dem Test alle offenen Dokumente speichern. Vor dem Schreiben ins BIOS die Zielwerte und das Wiederherstellungsverfahren des Mainboards prüfen.

<a id="mcp"></a>

## 🤖 KI-Tuning über MCP

Seit Version 4.1.0 unterstützt AMD Ryzen PBO Studio die KI-gestützte Übertaktung über MCP. Mit [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP) können KI-Agenten wie Claude Code, Codex und Cursor Messwerte auslesen, Stabilitätstests ausführen, CO, CS und PBO anpassen sowie Zielwerte für den Arbeitsspeicher eintragen.

1. Für die **Installation** durch einen KI-Agenten mit lokaler Befehlsausführung dient die folgende Anweisung. Für die manuelle Installation stehen das Paket unter [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) und die [Installationsanleitung (Englisch)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md) bereit.

   ```text
   Installieren Sie RyzenPboStudio-MCP gemäß der Installationsanleitung im Repository https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. Zur **Zugriffsfreigabe** in der Anwendung **Einstellungen → MCP-Steuerung** aktivieren und den Agenten neu starten.
3. **Aufträge an den Agenten** können beispielsweise die Abfrage des aktuellen CPU-Status, die Übertaktung der CPU oder die Anpassung der Einstellungen zur Speicherübertaktung umfassen.

Die MCP-Steuerung ist standardmäßig deaktiviert und akzeptiert nur lokale Verbindungen. Pro Schreibvorgang kann der Agent CO oder CS um höchstens `5` Stufen senken. Für PBO gelten Obergrenzen. Beim schrittweisen Spannungsabgleich kann die Gesamtabsenkung des CO größer ausfallen. **Nur der Benutzer kann Speichereinstellungen ins BIOS schreiben.** Nach einem Absturz bleibt ein vom Agenten gestarteter Test unterbrochen, bis der Benutzer ihn selbst fortsetzt oder dem Agenten übergibt.

> [!IMPORTANT]
> **KI-Empfehlungen müssen überprüft werden.** Die vorgeschlagenen Werte und Schlussfolgerungen dienen der Orientierung. Maßgeblich ist die Stabilität im Stresstest und im regulären Betrieb. Bei Fehlern, Bluescreens oder Neustarts die letzten stabilen Einstellungen wiederherstellen. Vor dem Schreiben ins BIOS jeden Speicherwert einzeln prüfen.

<a id="pbo"></a>

## ✨ PBO-Tuning und Echtzeitüberwachung

Die Ansicht **PBO-Tuning** ermöglicht den Vergleich der Kerne bei gleicher Last. Die obere Leiste zeigt Leistungsaufnahme, Stromstärke und Temperatur. Die CCD-Anzeigen enthalten für jeden Kern den Takt, den effektiven Takt (**EFF**), den Wert des Curve Optimizer (**CO**) und die Core VID.

Die darunterliegenden Karten bieten Einstellungen für den CO je Kern und je nach CPU für PPT, TDC, EDC und Fmax. Bei Ryzen 9000 unterstützt Curve Shaper (**CS**) Korrekturwerte für fünf Frequenzbänder und drei Temperaturbereiche. Jede Karte lässt sich in einem eigenen Fenster öffnen.

*Die Abbildungen zeigen Beispieldaten. Ein Klick öffnet die jeweilige Abbildung in Originalgröße.*

[![PBO-Tuning und Live-Überwachung](../docs/images/en/pbo-tuning.png)](../docs/images/en/pbo-tuning.png)

<details>
<summary>HTFmax-Test · Temperaturabhängigkeit des Taktlimits</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/) (High-Temperature Fmax) bezeichnet eine Obergrenze für den Boost-Takt, die bei einigen Ryzen-Modellen mit steigender CPU-Temperatur sinkt. Im simulierten Beispiel bleibt das aktuelle Taktlimit (**Freq Limit**) ab etwa 64 °C unter dem eingestellten **Fmax**. Aus diesem Verlauf schätzt die Anwendung die Temperatur, bei der die Begrenzung einsetzt.

Ein Klick auf **Freq Limit** öffnet das Diagramm des Taktlimits in Abhängigkeit von der CPU-Temperatur. Im Modus **Nur aufzeichnen** erfasst die Anwendung die Messwerte bei der aktuellen Last, ohne zusätzliche Last zu erzeugen. Für den Vergleich mehrerer Durchläufe steht ein CSV-Export zur Verfügung.

[![HTFmax-Testkurve](../docs/images/en/htfmax-test.png)](../docs/images/en/htfmax-test.png)

</details>

<details>
<summary>Taktlimit pro Kern und CCD-Kalibrierung</summary>

Die Schaltfläche **Taktlimit pro Kern** neben dem CCD-Namen öffnet die Kalibrierung der Zielfrequenz für diesen CCD. Dort lässt sich CPPC MaxPerf auch für einzelne Kerne feinjustieren. Mit **Limit beim Start anwenden** werden die gespeicherten Grenzen bei der Anmeldung erneut angewendet.

[![Kerntaktlimits](../docs/images/en/per-core-limit.png)](../docs/images/en/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ Einzelkern-Messung und Spannungsabgleich

Unter **Stabilitätstest** erfasst die **Einzelkern-Messung** den Takt, den effektiven Takt und die Core VID beim aktuellen CO. Der **Spannungsabgleich** verringert die Spannungsunterschiede bei gleichem Takt. Ausgehend vom gewählten Startwert passt die Anwendung den CO direkt auf der CPU an und trägt die Ergebnisse anschließend in den Editor ein. **Vor dem manuellen Speichern die Stabilität der neuen Werte prüfen.**

[![Einzelkern-Messung und Spannungsabgleich auf der rechten Seite des Stabilitätstests](../docs/images/en/alignment-entry.png)](../docs/images/en/alignment-entry.png)

### Ablauf der automatischen CO-Anpassung

1. Die Anwendung setzt für alle Kerne denselben **CO-Startwert**. CS bleibt unverändert. Bei einem negativen Startwert misst sie zuvor die Standardspannung bei CO 0 als Vergleichsbasis.
2. Die **Einzelkern-Messung** erfasst Takt und Spannung jedes Kerns. Pro CCD wählt die Anwendung unter den Kernen mit der höchsten CPPC-Einstufung den Kern mit der niedrigsten Spannung bei gleichem Takt als Referenz.
3. Beim **Spannungsabgleich** sinkt der CO schrittweise für Kerne, deren Spannung bei gleichem Takt mehr als 5 mV über der Referenz liegt. Nach jeder der maximal 8 Runden misst die Anwendung den gesamten CCD erneut.
4. Beim **Taktabgleich** sinkt der CO des gesamten CCD um 4 Stufen pro Runde, bis der Takt nicht mehr steigt. Erreicht der CCD vorher Fmax, folgen 3 weitere Runden zur Spannungsabsenkung. Anschließend erhöht die Anwendung den niedrigsten fehlerfrei gemessenen CO um 2 Stufen und misst alle Kerne erneut. Kerne mit mehr als 15 MHz Abstand zum schnellsten Kern werden einzeln nachjustiert. Änderungen ohne Taktgewinn werden zurückgenommen.
5. Da sich eine CO-Stufe je nach Kern unterschiedlich auf die Spannung auswirkt, können nach Schritt 4 erneut Spannungsunterschiede auftreten. Für den **erneuten Spannungsabgleich** wiederholt die Anwendung Schritt 3 mit den abgesenkten CO-Werten für höchstens 4 Runden je CCD.

Bei einem Rechenfehler stellt die Anwendung für den betroffenen Kern den letzten fehlerfreien CO wieder her und senkt ihn nicht weiter ab. Bei einem Abbruch bleibt der aktuelle CO wirksam.

<details>
<summary>Spannungsabgleich · Diagramm und Ergebnistabelle</summary>

Im **Diagramm** lassen sich die Messwerte vor und nach dem Abgleich für den ausgewählten CCD vergleichen. Das grüne Band markiert den Bereich von ±5 mV um die Spannung des Referenzkerns. Im Beispiel liegen sechs der sieben übrigen Kerne in diesem Bereich. Bei C05 endete die Anpassung nach einem Rechenfehler.

[![Spannungsabgleich pro CCD mit Zielbereich ±5 mV und CO-Werten je Kern](../docs/images/en/voltage-alignment.png)](../docs/images/en/voltage-alignment.png)

Die **Ergebnistabelle** zeigt Takt, Spannung, Spannungsdifferenz und endgültigen CO je Kern. Das Diagramm des letzten abgeschlossenen Abgleichs bleibt während einer Einzelkern-Messung und nach einem Abbruch verfügbar.

[![Messwerte pro Kern vor und nach dem Spannungsabgleich mit endgültigem CO und Status](../docs/images/en/alignment-table.png)](../docs/images/en/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 Stabilitätstests und Kernstatistik

Im Modus **Manuell** prüft die Anwendung die vorhandenen Einstellungen und hält bei einem Fehler an, ohne den CO zu ändern. Im Modus **Auto** erhöht sie den CO der betroffenen Kerne und wiederholt den Test. Für eine erste Prüfung eignen sich **Sequenziell** und **Alle Kerne**. Der Testbereich lässt sich auf einzelne Kerne oder einen CCD beschränken. Alternativ können die CCDs nacheinander geprüft werden.

Nach Auswahl einer Zeile in der **Kernstatistik** erscheinen zu jeder CO-Änderung die Uhrzeit, der Test und die Runde. Im Beispiel entfielen auf C05 vier eigene Fehler und eine Korrektur für die gesamte Gruppe. Fünf Schritte von je `+2` erhöhten den CO von `−26` auf `−16`. Ein `?` kennzeichnet eine unbestätigte Änderung.

[![Kernstatistik und CO-Verlauf von C05 im Stabilitätstest](../docs/images/en/stability-test.png)](../docs/images/en/stability-test.png)

<details>
<summary>Laufprotokoll · Zuordnung von Threadfehlern und CO-Änderungen</summary>

Über die Uhrzeit in der **Kernstatistik** lässt sich der zugehörige Eintrag im **Laufprotokoll** ermitteln. Im Beispiel meldete y-cruncher einen Fehler auf dem logischen Thread 10, der bei dieser CPU zum physischen Kern 05 gehört. Sein CO stieg von `−26` auf `−24`.

[![Laufprotokoll und Testverlauf](../docs/images/en/logging.png)](../docs/images/en/logging.png)

</details>

<details>
<summary>Einzeltests, sequenzielle und kombinierte Tests · Ablauf und Standarddauer</summary>

| Modus | Ablauf und Einstellungen | Standardplan und geschätzte Dauer |
| --- | --- | --- |
| **Einzeltest** | Auswahl von 1 Test aus den 8 y-cruncher-Stresstests (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) oder `YC018` (speicherintensiver Pi-5b/10b-Benchmark auf allen Kernen). Rundenzahl und Dauer sind einstellbar. | `VT3` × 10 Runden, 2 Min./Runde (~20 Min.). Die Dauer von `YC018` hängt von der Hardware ab. |
| **Sequenziell** | Die Anwendung schließt alle Runden eines Tests ab, bevor der nächste beginnt. Testliste, Rundenzahl und Dauer sind einstellbar. | `VT3` 20 Runden → `BKT` 10 → `SVT` 10, 2 Min./Runde (~80 Min.) |
| **Kombiniert** | In jeder Runde laufen alle ausgewählten Tests nacheinander. Testauswahl, Gesamtrundenzahl und Dauer je Test sind einstellbar. | `VT3 → BKT → SVT` (je 2 Min.) × 10 Runden (~6 Min./Runde, ~60 Min. gesamt) |

Die Zeitangaben gelten für einen Testbereich. Fehler und Wiederholungen verlängern die Gesamtdauer. Bei separater Prüfung der CCDs läuft der vollständige Testplan für jeden CCD.

</details>

<details>
<summary>Automatische CO-Korrektur bei Testfehlern</summary>

Die Anwendung ordnet die gemeldeten logischen Threads den physischen Kernen zu. Pro Runde erhöht sie den CO jedes betroffenen Kerns höchstens einmal. Die Schrittweite beträgt standardmäßig `+2` und ist von `+1` bis `+5` einstellbar. Der Test endet, wenn ein betroffener Kern bereits bei `+30` liegt oder sich der CO in der Gruppe auf keinem Kern mehr erhöhen lässt.

| Fehlerfall | Manueller Modus | Automatikmodus |
| --- | --- | --- |
| Betroffener Kern bekannt | Fehlermeldung und Teststopp ohne Änderung | CO-Erhöhung nur auf den betroffenen physischen Kernen, höchstens einmal je Kern und Runde |
| Absturz von y-cruncher ohne Kernangabe | Fehlermeldung und Teststopp ohne Änderung | CO-Erhöhung nur auf den Kernen im aktuellen Testbereich |

</details>

### Testergebnisse und Wiederaufnahme unterbrochener Tests

Nach erfolgreichem Abschluss aller Runden stehen die endgültigen CO-Werte in `profiles\final_offsets.txt`. Das Ergebnis gilt nur für die getesteten Lasten. Vor der Aktivierung von **PBO beim Start anwenden** empfiehlt sich eine Prüfung mit den im Alltag verwendeten Programmen. Vollständige Protokolle liegen in `logs\`, Einstellungen und Testfortschritt in `profiles\`.

Nach einem Systemstillstand oder Stromausfall kann die Anwendung den unterbrochenen Testabschnitt bei der Windows-Anmeldung fortsetzen. Dabei erhöht sie den CO normalerweise auf **allen aktiven Kernen** um einen Schritt. Bei manueller Übernahme der CO-Einstellungen während der Unterbrechung bleiben die manuell gewählten Werte erhalten. Bei Tests, die ein KI-Agent gestartet hat, entscheidet der Benutzer über die Fortsetzung.

<a id="ddr5"></a>

## 💾 DDR5-Speicherübertaktung

Unter **Speicher-OC** stehen die Spalten **Aktuell** und **Ziel** zum Vergleich der Frequenz, Timings, Spannungen und Signaleinstellungen vor einer Änderung nebeneinander. Ein Strich kennzeichnet einen schreibgeschützten Wert. Im Beispiel zeigt tREFI den Wert `65535` ohne Eingabefeld.

[![DDR5-Übertaktung Ist- und Zielwerte](../docs/images/en/memory-oc.png)](../docs/images/en/memory-oc.png)

<details>
<summary>SPD-Details · Speichermodule und Profile</summary>

Nach Auswahl eines Steckplatzes erscheinen die Angaben zu Speicherchips, PMIC-Messwerten, JEDEC-Timings und EXPO- bzw. XMP-Profilen. Auch bei deaktiviertem Expertenmodus lassen sich SPD-Daten einsehen und Zielwerte bearbeiten.

[![DDR5-SPD-Details je Steckplatz](../docs/images/en/spd-details.png)](../docs/images/en/spd-details.png)

</details>

Die Zielwerte lassen sich aus EXPO / XMP übernehmen oder aus einem Profil von AMD Ryzen PBO Studio oder Cat-girl memoryOC importieren. Nach der Prüfung kann das Profil als Sicherung exportiert werden. Auf Desktop-PCs trägt die Anwendung beim Laden von EXPO / XMP zusätzlich `1.40 V` für CPU VDDIO ein. Das Profil enthält diesen Wert nicht. Mit der Mainboard-Voreinstellung von `1.10 V` starten manche Systeme nicht.

<details>
<summary>ACPI DRAM-Hochspannung · Spannungsgrenze und Freigabebedingungen</summary>

Die Schaltfläche **ACPI DRAM-Hochspannung** über **DRAM VDD** zeigt an, welche Bedingungen die Hardware erfüllt. Für die Anforderung einer höheren Spannung über ACPI genügt eine der folgenden Bedingungen.

1. Das EXPO-Hochspannungsbit ist gesetzt (`SPD[0x347] bit 0 = 1`).
2. Der PMIC steht auf der AGESA-APCB-Freigabeliste.
3. Im BIOS sind unter `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` **beide** Optionen `VDD Stepping Control` und `VDDQ Stepping Control` auf `10 mV` eingestellt.

[![ACPI-Hochspannungsvoraussetzungen](../docs/images/en/acpi-hv.png)](../docs/images/en/acpi-hv.png)

> [!IMPORTANT]
> **Die Freigabe garantiert keine Übernahme der Spannung.** Bei Option 3 kann ein vom Mainboardhersteller nicht freigegebener PMIC die Anforderung ablehnen. Nach dem Neustart die Mainboard-Messwerte für `DRAM VDD` und `DRAM VDDQ` mit den Zielwerten vergleichen.
>
> Die Schreibgrenzen von `1.65 V` für Desktop-PCs und `1.50 V` für Notebooks sind keine Spannungsempfehlungen. Weitere Hinweise zu Schreibfehlern enthält die [ACPI-Anleitung](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

</details>

Die Funktion **Ins BIOS schreiben** setzt ein Mainboard mit `AMD_ACPI`-Unterstützung und die Aktivierung von **Einstellungen → Expertenmodus** voraus. Vor der Bestätigung jeden Zielwert prüfen. Anschließend den PC neu starten, das Speichertraining abwarten und die Messwerte mit den Zielwerten vergleichen.

## ✅ Kompatibilität

Erforderlich sind **Windows 10 / 11 x64** und Administratorrechte. Verfügbare Funktionen hängen von CPU, Mainboard und BIOS ab und werden zur Laufzeit erkannt.

Die Anwendung unterstützt die PM Tables der meisten gängigen Prozessoren der Ryzen-Serien 5000, 7000 und 9000. Bei fehlenden oder unplausiblen Leistungs-, Spannungs- oder Taktwerten auf Mobilplattformen, neueren Modellen oder nach einem AGESA-Update sind die Protokolle aus `logs\` sowie Angaben zu CPU, Mainboard und BIOS für die Diagnose hilfreich. Meldungen sind über [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) oder die QQ-Gruppe möglich. Über **Laufprotokoll → PM Table exportieren** lässt sich eine ergänzende CSV-Datei erstellen.

| Funktion | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO je Kern, PPT / TDC / EDC | Ja | Ja | Ja |
| Fmax ändern | — | Ja | Ja |
| Curve Shaper | — | — | Ja |
| CPPC-Kernrangfolge | CPPC im BIOS aktivieren | Ja | Ja |

<a id="qq-group"></a>

## 💬 Austausch und Feedback

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

[GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) dient der Erfassung von Fehlern und Funktionswünschen. Die Gruppe [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) bietet Raum für Fragen, Einstellungen und Testergebnisse. Sie ist auch über die Gruppennummer in QQ auffindbar.

### Fehlerberichte und Diagnosedaten

Bitte übermitteln Sie die verfügbaren Angaben zum Fehler über das [englischsprachige Formular für Fehlerberichte](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml). Kennzeichnen Sie Angaben, die sich nicht bestätigen lassen, als unbekannt.

- **Systemumgebung** – Programm- und Windows-Version, CPU-Modell und Stepping, Mainboardmodell sowie BIOS- und AGESA-Version.
- **Aktuelle Konfiguration** – CO, CS, Fmax, PPT, TDC, EDC, Scalar, BCLK und relevante Speichereinstellungen.
- **Fehlerbeschreibung** – Schritte zur Reproduktion, erwartetes und tatsächliches Ergebnis sowie Zeitpunkt und Häufigkeit des Fehlers.
- **Diagnoseanhänge** – Relevante Screenshots, vollständige Protokolle des Vorfalls oder Testlaufs, Fehlermeldungen im Original und Stacktraces der Ausnahmen.
- **Überwachungs- und Kompatibilitätsprobleme** – Falls verfügbar, die über **Laufprotokoll → PM Table exportieren** erstellte CSV-Datei beifügen.
- **Probleme bei Stabilitätstests** – Testplan, Auswahl der getesteten Kerne, Kernstatistik und Verlauf der CO-Korrekturen.

**KI-gestützte Fehlerberichte** – Der KI-Agent stellt die verfügbaren relevanten Diagnosedaten und die ursprünglichen Fehlermeldungen mit ihrem Kontext zusammen. Er dokumentiert die Schritte zur Fehlersuche und die Prüfergebnisse und unterscheidet klar zwischen Messwerten und Vermutungen.

Vor dem Hochladen den Bericht und alle Anhänge prüfen. Personenbezogene Daten, Geräteseriennummern, Kontonamen und andere sensible Angaben entfernen. Der KI-Agent muss dem Benutzer vorab den vollständigen Bericht und die vorgesehenen Anhänge zeigen. Erst nach dessen Bestätigung darf er Dateien hochladen oder den Bericht einreichen.

## 🔧 Kompilierung aus dem Quellcode

<details>
<summary>.NET 8 SDK · PowerShell</summary>

Der folgende PowerShell-Befehl wird im Stammverzeichnis des Repositorys ausgeführt.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

Die Ausgabe in `publish\` benötigt die .NET 8 Desktop Runtime. Der Build kopiert die im Stammverzeichnis vorhandenen Komponenten (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) und überspringt fehlende Komponenten. Die Releases enthalten das vollständige Paket.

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

## ⭐ Entwicklung der GitHub-Sterne

Das Diagramm zeigt die Anzahl der Sterne für AMD Ryzen PBO Studio auf [GitHub](https://github.com/lengmo23/RyzenPboStudio) im Zeitverlauf.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Star-Verlauf" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 Lizenz

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Veröffentlicht unter [GPL-3.0](../LICENSE) ohne Gewährleistung. Für Drittanbieterkomponenten gelten eigene Lizenzen. Siehe [Lizenzhinweise](../THIRD-PARTY-NOTICES.txt).

Legen Sie den vollständigen Text der GPL-3.0 bei und behalten Sie die Lizenz- und Haftungshinweise bei. Geben Sie geänderte Versionen ebenfalls unter der GPL-3.0 weiter und weisen Sie gut sichtbar auf die Änderung und deren Datum hin. Wenn Sie Binärdateien zum Download anbieten, verlinken Sie auf derselben Seite den vollständigen zugehörigen Quellcode dieser Version, der ohne Aufpreis verfügbar sein muss.

Für den Infodialog oder die Versionshinweise empfehlen wir eine Quellenangabe wie diese.

> Diese Software basiert auf [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio) von [@lengmo23](https://github.com/lengmo23) (冷漠OC).
