<div align="center">

# AMD Ryzen PBO Studio

**Ajustes y pruebas de estabilidad en Windows para AMD Ryzen 5000, 7000 y 9000**

[![Versión](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Versi%C3%B3n&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Descargas](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Descargas&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licencia](https://img.shields.io/badge/Licencia-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · **Español** · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[Descargar la última versión](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guía de uso](https://lengmo23.github.io/RyzenPboStudio/en/)

</div>

AMD Ryzen PBO Studio permite ajustar Curve Optimizer (CO) por núcleo, supervisar frecuencias, temperatura y consumo en tiempo real y comprobar la estabilidad con y-cruncher. Si falla un hilo, la aplicación identifica el núcleo físico y puede corregir su CO y repetir la prueba automáticamente.

También puedes consultar datos SPD y perfiles EXPO / XMP de la memoria DDR5 y ajustar frecuencias, tiempos y voltajes en placas compatibles.

![Ajustes de PBO y monitorización en tiempo real](../docs/images/pbo-tuning.png)

## 📦 Descarga y primer inicio

En [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), abre **Assets** y elige el archivo por su sufijo. Ambos paquetes incluyen y-cruncher y el instalador de PawnIO.

| Equipo | Paquete |
| --- | --- |
| No sabes si tienes .NET 8 o prefieres ejecutar tras extraer | **`-net8contained.zip`** incluye el entorno de ejecución |
| Ya tienes [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) | **`-lite.zip`** descarga más pequeña |

La aplicación usa `update` y `net8patch` para las actualizaciones automáticas.

> [!WARNING]
> Modificar PBO o la memoria puede causar errores de cálculo, pantallazos azules, reinicios o pérdida de datos. Si falla el entrenamiento de memoria, el equipo podría no arrancar. Guarda tu trabajo y comprueba los valores y el procedimiento de recuperación de la placa antes de escribir en la BIOS.

1. **Extrae todo** en una carpeta con permisos de escritura, incluidas `tools` y `lang`. Ejecuta `AMD Ryzen PBO Studio.exe` como administrador.
2. Si se solicita, acepta instalar el controlador [PawnIO](https://pawnio.eu) incluido. En los ajustes de PBO, comprueba frecuencias por núcleo, CO y consumo.
3. Conserva los valores actuales. En la prueba de estabilidad, elige el modo manual y todos los núcleos, selecciona las pruebas e inicia el proceso.
4. Consulta cada ronda en el registro. Al superar todas las pruebas encontrarás los valores finales de CO en `profiles\final_offsets.txt`. El resultado solo cubre las cargas elegidas. Prueba también tus aplicaciones habituales antes de aplicar PBO automáticamente al inicio.

## ✨ Funciones

### Ajuste y monitorización por núcleo

- **PBO** — Ajusta CO por núcleo, PPT, TDC, EDC y FMax si está disponible. En Ryzen 9000, Curve Shaper (CS) admite cinco bandas de frecuencia y tres intervalos de temperatura.
- **Medición individual** — Consulta frecuencia, frecuencia efectiva, VID y Core VID de cada núcleo sin modificar parámetros.
- **Alineación de voltaje** — La aplicación compara el voltaje a igual frecuencia con un núcleo de referencia por CCD y propone valores de CO en el editor. Valídalos bajo carga y guárdalos manualmente.
- **Prueba HTFmax y límites por núcleo** — Observa cómo varía el límite de frecuencia con la temperatura y fija máximos individuales.

<details>
<summary>Prueba HTFmax y límites por núcleo</summary>

![HTFmax](../docs/images/htfmax-test.png)
![Prueba HTFmax y límites por núcleo](../docs/images/per-core-limit.png)

</details>

### Pruebas de estrés por núcleo o CCD

Prueba todos los núcleos, una selección, un CCD o cada CCD por separado. Para empezar, recomendamos la **prueba secuencial** con los valores predeterminados.

| Modo | Ejecución | Duración predeterminada |
| --- | --- | --- |
| **Individual** | Elige una o varias pruebas y configura las rondas y su duración. | 2 min por prueba y ronda |
| **Secuencial (para principiantes)** | Completa 20 rondas de VT3, luego 10 de BKT y 10 de SVT. | 2 min por ronda, unos 80 min en total |
| **Combinada** | Ejecuta VT3 → BKT → SVT en cada una de las 10 rondas. | 2 min por prueba, unos 6 min por ronda y 60 min en total |

Los tiempos corresponden a una selección y excluyen transiciones y reintentos. Al probar los CCD por separado, se repite todo el proceso en cada uno.

#### ¿Qué núcleos cambian si falla una prueba?

Supongamos que todos los núcleos tienen un valor de Curve Optimizer (CO) de `-20`. En la ronda 8, y-cruncher detecta un error. La aplicación identifica el núcleo físico del hilo afectado. Si solo falla el núcleo 3, el modo automático lo ajusta a `-18` con el paso predeterminado, mantiene los demás en `-20` y repite la ronda completa.

| Resultado | Manual | Automático |
| --- | --- | --- |
| Se identifican los núcleos afectados | Avisa y se detiene sin cambiar nada | Ajusta el CO una vez por núcleo físico afectado |
| y-cruncher se cierra sin identificar el núcleo | Avisa y se detiene sin cambiar nada | Ajusta el CO solo en los núcleos de la prueba actual |

**Usa el modo manual para validar la configuración actual.** El automático ajusta el CO y repite la prueba. El paso va de `+1` a `+5` (por defecto `+2`). La prueba termina si no queda margen hasta el límite de `+30`.

![¿Qué núcleos cambian si falla una prueba?](../docs/images/stability-test.png)

### Registro y reanudación

El registro muestra hilos con errores, núcleos físicos correspondientes y ajustes de CO. Los registros se guardan en `logs\` y la configuración y el progreso en `profiles\`.

**Tras un bloqueo o corte de corriente**, vuelve a iniciar sesión en Windows para reanudar la etapa interrumpida. La recuperación corrige un paso todas las entradas de CO activas. Si tomaste el control manual durante la inactividad, conserva tus valores.

<details>
<summary>Registro y reanudación</summary>

![Registro y reanudación](../docs/images/logging.png)

</details>

### Overclocking de memoria DDR5

Consulta SPD, chips, tiempos JEDEC y perfiles EXPO / XMP por ranura. Carga objetivos desde EXPO o importa perfiles de esta aplicación o de Cat-girl memoryOC. Revisa frecuencia, tiempos y voltajes antes de exportar.

![Overclocking de memoria DDR5](../docs/images/memory-oc.png)

**Escribir en la BIOS** requiere una placa compatible con `AMD_ACPI` y activar el modo experto en Ajustes. Reinicia, espera al entrenamiento de memoria y comprueba los valores. Consultar SPD y editar objetivos no requiere el modo experto.

#### Requisitos de alto voltaje del PMIC

Pulsa el estado de alto voltaje ACPI sobre `DRAM VDD`. Basta con **una** de estas condiciones para solicitar voltajes elevados por ACPI.

1. El indicador de alto voltaje EXPO está activo (`SPD[0x347] bit 0 = 1`).
2. El PMIC figura en la lista de dispositivos admitidos por AGESA APCB.
3. En la BIOS, abre `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` y ajusta **ambas opciones**, `VDD Stepping Control` y `VDDQ Stepping Control`, a `10 mV`.

> [!IMPORTANT]
> **El desbloqueo no garantiza que se aplique el voltaje.** Con la opción 3, un PMIC no autorizado por el fabricante de la placa podría rechazarlo. Tras reiniciar, compara las lecturas de `DRAM VDD` y `DRAM VDDQ` de la placa con los objetivos.
>
> Los límites de escritura de `1.65 V` en equipos de escritorio y `1.50 V` en portátiles no son recomendaciones. Si falla la escritura, consulta la [guía de alto voltaje ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<details>
<summary>SPD · Requisitos de alto voltaje del PMIC</summary>

![DDR5 SPD](../docs/images/spd-details.png)
![Requisitos de alto voltaje del PMIC](../docs/images/acpi-hv.png)

</details>

## Compatibilidad

Se necesitan **Windows 10 / 11 x64**, permisos de administrador y un controlador PawnIO operativo. La aplicación detecta las funciones disponibles según la CPU, la placa y la BIOS.

| Función | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO por núcleo, PPT / TDC / EDC | Sí | Sí | Sí |
| Modificar FMax | — | Sí | Sí |
| Curve Shaper | — | — | Sí |
| Clasificación CPPC | Activar CPPC en la BIOS | Sí | Sí |

<a id="qq-group"></a>

## 💬 Comunidad y comentarios

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

Informa de errores o sugiere funciones en [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues). Para hacer preguntas o compartir ajustes y resultados, únete a [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) o busca el número de grupo en QQ.

Indica la versión de la aplicación, CPU, placa, versión de BIOS y pasos para reproducir el problema. Oculta los datos personales de capturas y registros.

## 🔧 Compilar desde el código fuente

<details>
<summary>.NET 8 SDK · PowerShell</summary>

Ejecuta este comando en PowerShell desde la raíz del repositorio.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

El resultado en `publish\` requiere .NET 8 Desktop Runtime. La compilación copia los elementos disponibles en la raíz (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) y omite los ausentes. Descarga una versión publicada para obtener todas las herramientas.

</details>

## 🙏 Autores y agradecimientos

Desarrollo a cargo de [@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)). Overclocking de memoria en colaboración con [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC).

### Componentes de terceros

| Proyecto | Uso |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Acceso a la SMU de Ryzen y sus parámetros |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | Referencia de comandos SMU y estructura de PM Table |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | Proporciona `inpoutx64.dll` |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | Motor de pruebas de estrés © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | Controlador del núcleo para acceder al hardware |

## ⭐ Historial de estrellas

Si AMD Ryzen PBO Studio te ahorra tiempo, dale una estrella en [GitHub](https://github.com/lengmo23/RyzenPboStudio) para que otros usuarios de Ryzen lo descubran.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Historial de estrellas" width="100%">
  </picture>
</a>

## 📄 Licencia

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Distribuido bajo [GPL-3.0](../LICENSE) sin garantía. Los componentes de terceros conservan sus licencias. Consulta los [avisos de terceros](../THIRD-PARTY-NOTICES.txt).
