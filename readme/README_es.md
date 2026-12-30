<div align="center">

# AMD Ryzen PBO Studio

**Ajustes y pruebas de estabilidad en Windows para AMD Ryzen 5000, 7000 y 9000**

[![Versión](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Versi%C3%B3n&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Descargas](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Descargas&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licencia](https://img.shields.io/badge/Licencia-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · **Español** · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[Última versión](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guía de uso](https://lengmo23.github.io/RyzenPboStudio/en/) · [Servidor MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio permite ajustar cada núcleo, verificar la estabilidad de la configuración con y-cruncher e identificar el núcleo asociado a un error. En placas base compatibles también permite consultar los datos de los módulos DDR5 y preparar los ajustes de memoria para la BIOS.

[Primeros pasos](#start) · [Ajuste con IA](#mcp) · [PBO](#pbo) · [Alineación de voltaje](#alignment) · [Pruebas de estabilidad](#stability) · [DDR5](#ddr5)

> [!IMPORTANT]
> Recientemente hemos encontrado una versión modificada que utiliza el código de este proyecto sin mencionar al autor original. Agradecemos las mejoras y puedes firmar tus propios cambios. **Al redistribuir el software, conserva el nombre del autor original y los avisos de derechos de autor.** [Guía de redistribución y ejemplo de atribución](#attribution)

<a id="start"></a>

## 📦 Descarga y primer inicio

La sección **Assets** de [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) ofrece dos paquetes de instalación inicial. Ambos incluyen la aplicación, y-cruncher y el instalador de PawnIO.

- **`-net8contained.zip`** incluye .NET 8 y se recomienda si se desconoce la versión del entorno de ejecución instalado.
- **`-lite.zip`** ocupa menos espacio y requiere la instalación previa de [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0).

La aplicación usa `-update.zip` y `-net8patch-*.zip` para las actualizaciones automáticas. Estos paquetes no incluyen las herramientas.

La primera ejecución requiere extraer todo el contenido del archivo y ejecutar `AMD Ryzen PBO Studio.exe` como administrador. Si falta el controlador [PawnIO](https://pawnio.eu), la aplicación solicita autorización para instalar la copia incluida. Conviene anotar los valores actuales de CO, CS y Fmax antes de modificarlos.

> [!WARNING]
> Modificar PBO o los parámetros de memoria puede provocar errores de cálculo, pantallas azules, reinicios o pérdida de datos. Un fallo en el entrenamiento de la memoria puede impedir el arranque. Antes de las pruebas se debe guardar el trabajo pendiente. Antes de escribir en la BIOS se deben verificar los valores objetivo y consultar el procedimiento de recuperación de la placa base.

<a id="mcp"></a>

## 🤖 Ajuste con IA mediante MCP

Desde la versión 4.1.0, la aplicación admite el control del overclocking mediante MCP. Con [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP), agentes de IA como Claude Code, Codex y Cursor pueden leer los sensores, ejecutar pruebas de estabilidad, ajustar CO / CS / PBO y rellenar los valores objetivo de la memoria.

1. Para la **instalación automática**, un agente de IA con permiso para ejecutar comandos locales puede utilizar la siguiente instrucción. La instalación manual se realiza con el paquete de [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) siguiendo la [guía de instalación (en inglés)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Instale RyzenPboStudio-MCP según la guía de instalación del repositorio https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. La **autorización de acceso** requiere activar **Ajustes → Control MCP** en la aplicación y reiniciar el agente.
3. Las **operaciones disponibles** incluyen la consulta del estado actual de la CPU y el overclocking de la CPU y de la memoria.

El control MCP está desactivado de forma predeterminada y solo acepta conexiones locales. Cada escritura puede reducir el CO o el CS en un máximo de `5`. Los parámetros de PBO tienen límites superiores. Durante la alineación de voltaje, la reducción acumulada del CO en varias etapas puede superar el límite de una sola escritura. **Solo el usuario puede escribir los ajustes de memoria en la BIOS.** Si un bloqueo interrumpe una prueba iniciada por la IA, la aplicación espera a que el usuario decida si desea reanudarla o devolver el control al agente.

> [!IMPORTANT]
> **Las recomendaciones de la IA son orientativas y pueden contener errores.** La estabilidad debe verificarse mediante pruebas de estrés y con las aplicaciones de uso habitual. Ante errores, pantallas azules o reinicios, se debe restaurar la última configuración estable. El usuario debe revisar cada parámetro de memoria antes de escribir en la BIOS.

<a id="pbo"></a>

## ✨ Ajuste por núcleo y monitorización de la CPU

La página **Ajuste PBO** permite comparar los núcleos bajo la misma carga. La barra superior muestra la potencia, la corriente y la temperatura. El panel de cada CCD indica la frecuencia, la frecuencia efectiva (**EFF**), el valor de Curve Optimizer (**CO**) y el Core VID de cada núcleo.

Las tarjetas inferiores permiten ajustar el CO por núcleo y modificar PPT, TDC, EDC y Fmax según la compatibilidad del procesador. En los Ryzen 9000, Curve Shaper (**CS**) admite compensaciones para cinco bandas de frecuencia y tres intervalos de temperatura. Cada tarjeta puede abrirse en una ventana independiente.

*Las capturas muestran datos de ejemplo. Cada imagen enlaza a la versión a tamaño completo.*

[![Ajustes de PBO y monitorización en tiempo real](../docs/images/en/pbo-tuning.png)](../docs/images/en/pbo-tuning.png)

<details>
<summary>Prueba HTFmax · Relación entre temperatura y límite de frecuencia</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/) (High-Temperature Fmax) es el límite de la frecuencia de boost que en algunos modelos Ryzen disminuye al subir la temperatura de la CPU. En la curva simulada, **Freq Limit** se mantiene por debajo de **Fmax** a partir de unos 64 °C. La aplicación toma ese punto como inicio estimado de la limitación.

Al seleccionar **Freq Limit** se abre el gráfico de frecuencia máxima en función de la temperatura de la CPU. El modo **Solo registrar** registra las lecturas sin añadir carga a la CPU. La exportación a CSV permite comparar los resultados de distintas pruebas.

[![Curva de prueba HTFmax](../docs/images/en/htfmax-test.png)](../docs/images/en/htfmax-test.png)

</details>

<details>
<summary>Límite por núcleo · Calibración y ajuste de la frecuencia máxima</summary>

La opción **Límite por núcleo**, situada junto al nombre del CCD, permite calibrar la frecuencia objetivo del CCD o ajustar con precisión el CPPC MaxPerf de cada núcleo. **Aplicar límite al iniciar** restablece los límites guardados al iniciar sesión.

[![Límites de frecuencia por núcleo](../docs/images/en/per-core-limit.png)](../docs/images/en/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ Medición mononúcleo y alineación de voltaje

En **Prueba de estabilidad**, **Boost mononúcleo** mide la frecuencia, la frecuencia efectiva y el Core VID con el CO actual. **Alinear voltaje** parte del CO inicial seleccionado para reducir las diferencias de voltaje a igual frecuencia. La aplicación modifica el CO directamente en la CPU durante el proceso y transfiere los valores finales al editor. **Es necesario comprobar su estabilidad antes de guardarlos manualmente.**

[![Botones de prueba de un solo núcleo y alineación de voltaje a la derecha de la prueba de estabilidad](../docs/images/en/alignment-entry.png)](../docs/images/en/alignment-entry.png)

### Procedimiento de ajuste automático del CO

1. **CO inicial**. La aplicación asigna el mismo CO inicial a todos los núcleos y mantiene el CS sin cambios. Si el CO inicial es negativo, antes mide el voltaje predeterminado con CO 0 como referencia para la comparación.
2. **Medición mononúcleo**. La aplicación mide la frecuencia y el voltaje de cada núcleo. Entre los núcleos con mayor puntuación CPPC de cada CCD, selecciona como referencia el que requiere menos voltaje a igual frecuencia.
3. **Alineación de voltaje**. A igual frecuencia, la aplicación reduce gradualmente el CO de los núcleos cuyo voltaje supera en más de 5 mV el de referencia. Tras cada ronda vuelve a medir el CCD, hasta un máximo de 8 rondas.
4. **Alineación de frecuencia**. El CO del CCD se reduce en 4 pasos por ronda hasta que la frecuencia deja de aumentar. Si se alcanza antes Fmax, se ejecutan 3 rondas adicionales para reducir el voltaje. A continuación, la aplicación aumenta el CO en 2 pasos desde el valor más bajo medido sin errores. Tras repetir la medición de todos los núcleos, ajusta los que quedan más de 15 MHz por debajo del más rápido y revierte los cambios que no aportan mejoras.
5. **Realineación de voltaje**. El efecto de un paso de CO sobre el voltaje varía según el núcleo. Para corregir las diferencias que aparecen tras el paso 4, la aplicación repite el paso 3 con el CO reducido, hasta un máximo de 4 rondas por CCD.

Si se produce un error de cálculo, la aplicación restablece el último CO sin errores del núcleo afectado y suspende las reducciones posteriores en ese núcleo. La interrupción manual conserva el CO vigente en ese momento.

<details>
<summary>Gráfico de alineación de voltaje y tabla de resultados</summary>

La vista **Gráfico** compara las mediciones predeterminadas (CO 0) y finales del CCD seleccionado. La franja verde indica un margen de ±5 mV respecto al núcleo de referencia. En el ejemplo, seis de los otros siete núcleos quedan dentro de ese margen. El ajuste de C05 se detuvo por un error de cálculo.

[![Alineación por CCD con un margen de ±5 mV y CO por núcleo](../docs/images/en/voltage-alignment.png)](../docs/images/en/voltage-alignment.png)

La **Tabla de resultados** muestra la frecuencia, el voltaje, la diferencia de voltaje y el CO final de cada núcleo. El gráfico de la última alineación completada sigue disponible durante la medición con Boost mononúcleo y tras cancelar otra alineación.

[![Mediciones por núcleo antes y después de alinear el voltaje, con el CO final y el estado](../docs/images/en/alignment-table.png)](../docs/images/en/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 Pruebas de estabilidad y estadísticas por núcleo

El modo **Manual** verifica la configuración actual y detiene la prueba en caso de error sin modificar el CO. En modo **Auto**, la aplicación aumenta el CO de los núcleos afectados y repite la prueba. Para la primera prueba se recomienda la combinación **Secuencial** y **Todos los núcleos**. También se puede limitar la prueba a una selección de núcleos, a un CCD o a cada CCD por turnos.

En **Por núcleo**, la fila seleccionada muestra la hora, la prueba y la ronda de cada cambio de CO. En el ejemplo, C05 registró cuatro fallos propios y un ajuste de grupo. Con cinco incrementos de `+2`, su CO pasó de `−26` a `−16`. El símbolo `?` indica un cambio sin confirmar.

[![Estadísticas e historial de CO de C05 en una prueba de estabilidad](../docs/images/en/stability-test.png)](../docs/images/en/stability-test.png)

<details>
<summary>Registro de ejecución · Correspondencia entre errores de hilo y ajustes de CO</summary>

La hora indicada en **Por núcleo** permite localizar el evento correspondiente en **Registro de ejecución**. En el ejemplo, y-cruncher notificó un fallo en el hilo lógico 10, que en esta CPU corresponde al núcleo físico 05. El CO de ese núcleo pasó de `−26` a `−24`.

[![Registro de ejecución e historial](../docs/images/en/logging.png)](../docs/images/en/logging.png)

</details>

<details>
<summary>Pruebas individuales, secuenciales y combinadas · Duración predeterminada</summary>

| Modo | Ejecución y personalización | Plan predeterminado y tiempo estimado |
| --- | --- | --- |
| **Prueba única** | Selección de 1 de las 8 pruebas de estrés de y-cruncher (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) o de `YC018` (prueba Pi 5b / 10b con uso intensivo de memoria, siempre en todos los núcleos). Las rondas y la duración son configurables. | `VT3` × 10 rondas, 2 min/ronda (~20 min). La duración de `YC018` depende del equipo. |
| **Secuencial (recomendada para la primera prueba)** | La aplicación completa todas las rondas de cada prueba antes de pasar a la siguiente. La lista de pruebas, las rondas y la duración son configurables. | `VT3` 20 rondas → `BKT` 10 → `SVT` 10, 2 min/ronda (~80 min) |
| **Combinada** | Cada ronda incluye todas las pruebas seleccionadas en secuencia. La selección de pruebas, las rondas y la duración son configurables. | `VT3 → BKT → SVT` (2 min por prueba) × 10 rondas (~6 min/ronda, ~60 min en total) |

Las estimaciones corresponden a una sola selección de núcleos. Los reintentos por error pueden prolongar la prueba. En las pruebas por CCD, la secuencia completa se repite en cada CCD.

</details>

<details>
<summary>Corrección automática del CO ante errores</summary>

La aplicación identifica el núcleo físico de cada hilo lógico que falla. El CO de cada núcleo afectado aumenta como máximo un paso por ronda. El paso predeterminado es `+2`, configurable de `+1` a `+5`. La prueba se detiene si un núcleo con errores ya está en `+30` o si ningún núcleo del grupo admite otro incremento.

| Caso de fallo | Modo manual | Modo automático |
| --- | --- | --- |
| Núcleo con error identificado | Notificación y parada sin cambios en los parámetros | Aumento del CO solo en los núcleos físicos afectados, una vez por núcleo y ronda |
| Cierre inesperado de y-cruncher sin identificar el núcleo | Notificación y parada sin cambios en los parámetros | Aumento del CO limitado a los núcleos incluidos en la prueba actual |

</details>

### Resultados y pruebas interrumpidas

Una vez superadas todas las rondas, los valores finales de CO quedan disponibles en `profiles\final_offsets.txt`. El resultado solo cubre las cargas evaluadas. Antes de activar la aplicación automática de PBO al inicio, se recomienda comprobar la estabilidad con las aplicaciones habituales. Los registros completos se guardan en `logs\` y la configuración y el progreso de las pruebas en `profiles\`.

Tras un bloqueo o un corte de corriente, la aplicación puede reanudar la etapa interrumpida al iniciar sesión en Windows. Por defecto, la recuperación aumenta un paso el CO de **todos los núcleos habilitados**. Si el usuario asumió el control manual del CO mientras la prueba estaba detenida, se conservan los valores manuales. Las pruebas iniciadas por la IA requieren una decisión del usuario antes de continuar.

<a id="ddr5"></a>

## 💾 Overclocking de memoria DDR5

Las columnas **Actual** y **Objetivo** de **OC de memoria** permiten comparar los valores antes de modificar la frecuencia, los tiempos, los voltajes o los parámetros de señal. Un guion indica que el valor objetivo es de solo lectura. En el ejemplo, tREFI muestra `65535` y carece de campo de edición.

[![Overclocking DDR5 valores actuales y objetivo](../docs/images/en/memory-oc.png)](../docs/images/en/memory-oc.png)

<details>
<summary>Detalles SPD · Módulos y perfiles de memoria</summary>

La selección de una ranura muestra los chips de memoria, las lecturas del PMIC, los tiempos JEDEC y los perfiles EXPO / XMP del módulo. La consulta del SPD y la edición de los valores objetivo están disponibles incluso con el modo experto desactivado.

[![Detalles SPD DDR5 por ranura](../docs/images/en/spd-details.png)](../docs/images/en/spd-details.png)

</details>

Los valores objetivo pueden cargarse desde EXPO / XMP o importarse desde un perfil de esta aplicación o de Cat-girl memoryOC. Tras revisar los valores, se puede exportar el perfil para conservar una copia. En equipos de sobremesa, la carga de EXPO / XMP también asigna `1.40 V` al campo CPU VDDIO. El perfil omite este parámetro y algunos equipos podrían no arrancar con el valor predeterminado de `1.10 V` de la placa base.

<details>
<summary>Alto voltaje DRAM ACPI · Límite de voltaje y condiciones de desbloqueo</summary>

La opción **Alto voltaje DRAM ACPI**, situada encima de **DRAM VDD**, indica qué condiciones cumple el equipo. Basta con que se cumpla una de las siguientes para solicitar un voltaje alto por ACPI.

1. El indicador de alto voltaje de EXPO está activo (`SPD[0x347] bit 0 = 1`).
2. El PMIC figura en la lista de dispositivos admitidos por AGESA APCB.
3. En el menú de la BIOS `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`, **ambas opciones**, `VDD Stepping Control` y `VDDQ Stepping Control`, están configuradas en `10 mV`.

[![Requisitos de alto voltaje ACPI](../docs/images/en/acpi-hv.png)](../docs/images/en/acpi-hv.png)

> [!IMPORTANT]
> **El desbloqueo no garantiza que se aplique el voltaje solicitado.** Con la opción 3, un PMIC que no figure en la lista del fabricante de la placa base podría rechazar la solicitud. Tras reiniciar, se deben comparar las lecturas de `DRAM VDD` y `DRAM VDDQ` de la placa con los valores objetivo.
>
> Los límites de escritura de `1.65 V` en equipos de sobremesa y `1.50 V` en portátiles no constituyen valores recomendados. La [guía de alto voltaje ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage) describe el procedimiento en caso de fallo de escritura.

</details>

**Escribir en BIOS** requiere una placa base compatible con `AMD_ACPI` y la activación de **Ajustes → Modo experto**. Antes de confirmar se debe revisar cada valor objetivo. Tras reiniciar el equipo, es necesario esperar a que finalice el entrenamiento de la memoria y comparar las lecturas reales con los valores objetivo.

## ✅ Compatibilidad

Se necesitan **Windows 10 / 11 x64** y permisos de administrador. Las funciones disponibles dependen de la CPU, la placa base y la BIOS, según la detección en tiempo de ejecución.

La aplicación reconoce las PM Table de la mayoría de los procesadores Ryzen 5000 / 7000 / 9000. En algunas plataformas móviles, modelos recientes o versiones nuevas de AGESA, las lecturas de consumo, voltaje o frecuencia pueden faltar o ser incorrectas. Para informar de estas incidencias en [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) o en el grupo de QQ, se recomienda adjuntar los archivos de `logs\` e indicar los modelos de CPU y placa base y la versión de la BIOS. También se puede adjuntar el CSV de **Registro de ejecución → Exportar PM Table**.

| Función | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO por núcleo, PPT / TDC / EDC | Sí | Sí | Sí |
| Modificación de Fmax | — | Sí | Sí |
| Curve Shaper | — | — | Sí |
| Clasificación CPPC | Requiere CPPC activo en la BIOS | Sí | Sí |

<a id="qq-group"></a>

## 💬 Comunidad y comentarios

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

[GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) centraliza los informes de errores y las propuestas de funciones. El grupo [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) permite consultar dudas técnicas y compartir ajustes y resultados de pruebas. El grupo también se puede localizar por su número en QQ.

### Notificación de incidencias e información de diagnóstico

Envíe la información disponible sobre el fallo mediante el [formulario de incidencias en inglés](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml). Marque como desconocidos los datos que no pueda confirmar.

- **Entorno de ejecución** — Versiones de la aplicación y de Windows, modelo y Stepping de la CPU, modelo de la placa base y versiones de la BIOS y de AGESA.
- **Configuración actual** — CO, CS, Fmax, PPT, TDC, EDC, Scalar, BCLK y parámetros de memoria pertinentes.
- **Descripción del fallo** — Pasos para reproducirlo, resultado esperado y resultado observado, fecha, hora y frecuencia de aparición.
- **Archivos de diagnóstico** — Capturas de pantalla pertinentes, registro completo del fallo o de la prueba, mensajes de error originales y trazas de pila de las excepciones.
- **Problemas de monitorización o compatibilidad** — Si está disponible, adjunte el CSV generado en **Registro de ejecución → Exportar PM Table**.
- **Problemas en las pruebas de estabilidad** — Plan de pruebas, núcleos incluidos, estadísticas por núcleo e historial de correcciones del CO tras los fallos.

En los **informes asistidos por IA**, el agente debe recopilar y organizar los datos de diagnóstico disponibles, los mensajes de error originales y su contexto. Debe enumerar las comprobaciones realizadas y sus resultados, distinguiendo las observaciones y mediciones de las hipótesis.

Antes del envío, revise el informe y los archivos adjuntos y elimine los datos personales, los números de serie de los dispositivos, los nombres de usuario y cualquier otra información sensible. El agente de IA debe mostrar al usuario el contenido completo y obtener su confirmación antes de subir archivos o enviar el informe.

## 🔧 Compilación desde el código fuente

<details>
<summary>.NET 8 SDK · PowerShell</summary>

El siguiente comando se ejecuta en PowerShell desde la raíz del repositorio.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

La compilación en `publish\` requiere .NET 8 Desktop Runtime. El proceso copia los recursos disponibles en la raíz del repositorio (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) y omite los ausentes. Los paquetes de instalación publicados incluyen todas las herramientas.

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

El gráfico muestra la evolución del número de estrellas del repositorio de AMD Ryzen PBO Studio en [GitHub](https://github.com/lengmo23/RyzenPboStudio).

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Historial de estrellas" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 Licencia

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Distribuido bajo [GPL-3.0](../LICENSE) sin garantía. Los componentes de terceros conservan sus propias licencias, recogidas en los [avisos de terceros](../THIRD-PARTY-NOTICES.txt).

Conserva los avisos de licencia y de ausencia de garantía e incluye el texto íntegro de la GPL-3.0. Distribuye las versiones modificadas bajo la GPL-3.0 e indica de forma visible que has modificado el software y en qué fecha. Si ofreces archivos ejecutables, incluye en la página de descarga un enlace al código fuente completo correspondiente a esa versión, disponible sin coste adicional.

Sugerimos incluir una mención como la siguiente en «Acerca de» o en las notas de la versión.

> Este software se basa en [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio), desarrollado por [@lengmo23](https://github.com/lengmo23) (冷漠OC).
