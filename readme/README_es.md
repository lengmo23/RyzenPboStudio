<div align="center">

# AMD Ryzen PBO Studio

**Ajustes y pruebas de estabilidad en Windows para AMD Ryzen 5000, 7000 y 9000**

[![Versión](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Versi%C3%B3n&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Descargas](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Descargas&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licencia](https://img.shields.io/badge/Licencia-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · **Español** · [Français](README_fr.md) · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[Descargar la última versión](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guía de uso](https://lengmo23.github.io/RyzenPboStudio/en/) · [Servidor MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio permite ajustar Curve Optimizer (CO) por núcleo, supervisar frecuencias, temperatura y consumo en tiempo real y comprobar la estabilidad con y-cruncher. Si falla un hilo, la aplicación identifica el núcleo físico y puede corregir su CO y repetir la prueba automáticamente.

También puedes consultar datos SPD y perfiles EXPO / XMP de la memoria DDR5 y ajustar frecuencias, tiempos y voltajes en placas compatibles.

También puedes conectar un agente de IA como Claude Code o Codex para que haga las pruebas y los ajustes por ti. Consulta [Ajuste con IA mediante MCP](#mcp).

![Ajustes de PBO y monitorización en tiempo real](../docs/images/pbo-tuning.png)

## 📦 Descarga

Abre [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), despliega **Assets** y elige el archivo por su sufijo:

| Sufijo | Cuándo elegirlo | Contenido |
| --- | --- | --- |
| **`-net8contained.zip`** (recomendado) | No sabes si tienes .NET 8 o prefieres extraer y ejecutar | Aplicación + entorno .NET 8 + y-cruncher + instalador PawnIO |
| **`-lite.zip`** | [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) ya instalado, descarga más pequeña | Aplicación + y-cruncher + instalador PawnIO (sin entorno .NET 8) |
| **`-update.zip` / `-net8patch-*.zip`** | **Para actualizaciones automáticas** | Solo archivos de actualización (sin y-cruncher ni herramientas) |

> [!WARNING]
> Modificar PBO o la memoria puede causar errores de cálculo, pantallazos azules, reinicios o pérdida de datos. Si falla el entrenamiento de memoria, el equipo podría no arrancar. Guarda tu trabajo y comprueba los valores y el procedimiento de recuperación de la placa antes de escribir en la BIOS.

1. **Extrae todo el archivo** y ejecuta `AMD Ryzen PBO Studio.exe` como administrador.
2. Si se solicita, acepta instalar el controlador [PawnIO](https://pawnio.eu) incluido. En los ajustes de PBO, comprueba frecuencias por núcleo, CO y consumo.
3. Antes de la primera prueba, anota tus valores actuales de CO / CS y FMax. Cambia a **Prueba de estabilidad**, usa **Alineación de voltaje** si deseas generar valores iniciales de CO por núcleo, ajusta CO / CS, selecciona el modo manual y todos los núcleos, elige las pruebas e inicia el proceso.
4. Consulta cada ronda en el registro. Al superar todas las pruebas encontrarás los valores finales de CO en `profiles\final_offsets.txt`. El resultado solo cubre las cargas elegidas. Prueba también tus aplicaciones habituales antes de aplicar PBO automáticamente al inicio.

<a id="mcp"></a>

## 🤖 Ajuste con IA mediante MCP

Desde la versión 4.1.0, la aplicación permite que la IA controle el overclocking mediante MCP. Con [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP), agentes de IA como Claude Code, Codex y Cursor pueden leer los sensores, ejecutar pruebas de estabilidad, ajustar CO / CS / PBO y rellenar los valores objetivo de la memoria.

1. **Instalar**: envía este texto a un agente de IA que pueda ejecutar comandos en tu PC y lo instalará todo por su cuenta. Para instalarlo a mano, descarga el paquete desde [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) y sigue la [guía de instalación (en inglés)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Instálame RyzenPboStudio-MCP siguiendo la guía de instalación del repositorio: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **Dar acceso**: activa **Ajustes → Control MCP** en la aplicación y reinicia el agente.
3. **Empezar**: dile al agente qué quieres, por ejemplo «Muéstrame el estado actual de mi CPU», «Haz overclock a mi CPU» o «Haz overclock a mi memoria».

El control MCP está desactivado de forma predeterminada y solo acepta conexiones desde este PC. Cada escritura baja CO o CS en `5` como máximo y los valores de PBO tienen un límite. La alineación de voltaje baja CO paso a paso y puede llegar más lejos. **Solo tú puedes escribir los ajustes de memoria en la BIOS.** Si un bloqueo interrumpe una prueba iniciada por la IA, no se reanuda sola: tú eliges si continuarla o dejarla a la IA.

> [!IMPORTANT]
> **La IA no siempre acierta.** Sus valores y conclusiones son solo orientativos. Guíate por la estabilidad real de tu PC en las pruebas de estrés y en el uso diario. Si aparecen errores, pantallas azules o reinicios, vuelve a los últimos ajustes estables, y revisa tú mismo cada valor antes de escribir los ajustes de memoria en la BIOS.

## ✨ Funciones

### Ajuste y monitorización por núcleo

- **PBO** — Ajusta CO por núcleo, PPT, TDC, EDC y FMax si está disponible. En Ryzen 9000, Curve Shaper (CS) admite cinco bandas de frecuencia y tres intervalos de temperatura. Las tarjetas de CO, CS y PBO se pueden abrir cada una en su propia ventana.
- **Medición individual** — Consulta frecuencia, frecuencia efectiva y Core VID de cada núcleo.
- **Alineación de voltaje** — **Función principal.** Compara el voltaje a igual frecuencia con un núcleo de referencia por CCD y rellena valores sugeridos de CO en el editor. No se guarda automáticamente; valida siempre la estabilidad del CO mediante pruebas de estrés tras alinear el voltaje.
- **Prueba HTFmax y límites por núcleo** — Observa cómo varía el límite de frecuencia con la temperatura y fija máximos individuales.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="Curva de prueba HTFmax"><br><b>Prueba HTFmax</b>: Registra el techo de frecuencia al subir la temperatura, con modo solo registro y exportación CSV.</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="Límites de frecuencia por núcleo"><br><b>Límites por núcleo</b>: Calibra o ajusta CPPC MaxPerf por núcleo y CCD, con aplicación opcional al inicio.</td>
</tr>
</table>

#### Los 5 pasos de la alineación de voltaje

Tras pulsar el botón de alineación de voltaje y elegir el CO inicial, el programa ejecuta estos pasos automáticamente:

1. **Fijar el CO inicial**: Todos los núcleos reciben el mismo CO inicial. CS no cambia.
2. **Medición mononúcleo**: Se miden la frecuencia y el voltaje de cada núcleo. En cada CCD, entre los núcleos con mayor CPPC, el que necesita menos voltaje a igual frecuencia pasa a ser el núcleo de referencia.
3. **Alineación de voltaje**: Los voltajes se comparan a igual frecuencia. En los núcleos que superan al de referencia en más de 5 mV, el CO se reduce paso a paso y el CCD se vuelve a medir tras cada ronda, hasta 8 rondas.
4. **Alineación de frecuencia**: El CO se reduce en todo el CCD en rondas de 4 pasos hasta que la frecuencia deja de subir. Si antes se alcanza FMax, se hacen 3 rondas más para bajar el voltaje. Después se sube 2 pasos desde el valor más bajo medido correctamente. Se vuelven a medir todos los núcleos y se ajustan los que quedan más de 15 MHz por debajo del más rápido. Los cambios sin mejora se deshacen.
5. **Realineación de voltaje**: Cada paso de CO cambia el voltaje de forma distinta en cada núcleo, por lo que los voltajes vuelven a separarse tras el paso 4. El paso 3 se repite con el CO reducido, hasta 4 rondas por CCD.

Un núcleo con error de cálculo vuelve a su último CO sin errores y deja de reducirse. Si detienes el proceso, se conserva el CO de ese momento.

### Pruebas de estrés por núcleo o CCD

Prueba todos los núcleos, una selección, un CCD o cada CCD por separado. Se recomienda el modo **Secuencial**.

| Modo | Ejecución y personalización | Plan predeterminado y tiempo estimado |
| --- | --- | --- |
| **Individual** | Elige 1 prueba entre las 8 de estrés de y-cruncher (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) o `YC018` (benchmark Pi 5b / 10b intensivo en memoria, siempre en todos los núcleos), con rondas y duración personalizables. | `VT3` × 10 rondas, 2 min/ronda (~20 min); `YC018` depende del equipo |
| **Secuencial (para principiantes)** | Completa todas las rondas de cada prueba en orden; lista, rondas y duración son personalizables. | `VT3` 20 rondas → `BKT` 10 → `SVT` 10, 2 min/ronda (~80 min) |
| **Combinada** | Ejecuta en cada ronda las pruebas seleccionadas en secuencia; pruebas, rondas y duración son personalizables. | `VT3 → BKT → SVT` (2 min c/u) × 10 rondas (~6 min/ronda, ~60 min en total) |

Los tiempos corresponden a una sola selección; la duración real puede aumentar si los errores provocan reintentos. Al probar los CCD por separado, se repite todo el proceso en cada uno.

#### Manejo de errores y ajuste automático de CO

Cuando y-cruncher informa un error, la aplicación asigna el hilo lógico afectado a su núcleo físico correspondiente. En modo automático, solo se retrocede el CO de los núcleos físicos afectados según el paso configurado, el resto permanece sin cambios y se vuelve a ejecutar la ronda actual.

| Caso de fallo | Modo manual | Modo automático |
| --- | --- | --- |
| Núcleo con error identificado | Avisa y se detiene sin cambiar parámetros | Retrocede solo los núcleos físicos afectados (sin duplicados, una vez por núcleo y ronda) |
| Cierre inesperado de y-cruncher sin identificar núcleo | Avisa y se detiene sin cambiar parámetros | Retrocede solo los núcleos dentro del alcance actual; los externos no cambian |

El modo manual sirve para validar configuraciones existentes; el modo automático converge el CO por núcleo de forma automática. El paso admite de `+1` a `+5` (por defecto `+2`), con un límite superior de `+30`; si no queda margen de ajuste, la prueba se detiene automáticamente.

### Registro y reanudación

El registro muestra hilos con errores, núcleos físicos correspondientes y ajustes de CO. Los registros se guardan en `logs\` y la configuración y el progreso en `profiles\`.

**Si se produce un bloqueo del sistema o un corte de corriente durante la prueba, la aplicación se relanza automáticamente al volver a iniciar sesión en Windows y reanuda la etapa interrumpida.** De forma predeterminada, retrocede un paso todas las ranuras de CO activas; si tomaste el control manualmente, conserva tus valores manuales.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="Modos de prueba de estabilidad, alcance y opciones de CO"><br><b>Prueba de estabilidad</b>: Configura pruebas individuales, secuenciales o combinadas, alcance por núcleo, medición individual y alineación de voltaje.</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="Registro de ejecución e historial"><br><b>Registro</b>: Muestra cada ronda, los hilos con error mapeados a núcleos físicos y cada ajuste automático de CO.</td>
</tr>
</table>

### Overclocking de memoria DDR5

Consulta SPD, chips, tiempos JEDEC y perfiles EXPO / XMP por ranura. Carga objetivos desde EXPO o importa perfiles de esta aplicación o de Cat-girl memoryOC. Revisa frecuencia, tiempos y voltajes antes de exportar. En equipos de sobremesa, al rellenar desde EXPO / XMP también se fija CPU VDDIO en 1,40 V: el perfil no lo define y, con el valor predeterminado de la placa (1,10 V), el PC puede no arrancar.

El botón **Escribir en la BIOS** está bloqueado de forma predeterminada y requiere activar el modo experto en Ajustes (además de soporte `AMD_ACPI` en la placa). Reinicia, espera al entrenamiento de memoria y comprueba los valores. Consultar SPD y editar objetivos no requiere el modo experto.

#### Requisitos de alto voltaje del PMIC

Pulsa el estado de alto voltaje ACPI sobre `DRAM VDD`. Basta con **una** de estas condiciones para solicitar voltajes elevados por ACPI.

1. Indicador de alto voltaje EXPO (`SPD[0x347] bit 0 = 1`).
2. El PMIC figura en la lista de dispositivos admitidos por AGESA APCB.
3. En la BIOS, abre `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` y ajusta **ambas opciones**, `VDD Stepping Control` y `VDDQ Stepping Control`, a `10 mV`.

> [!IMPORTANT]
> **El desbloqueo no garantiza que se aplique el voltaje.** Con la opción 3, un PMIC no autorizado por el fabricante de la placa podría rechazarlo. Tras reiniciar, compara las lecturas de `DRAM VDD` y `DRAM VDDQ` de la placa con los objetivos.
>
> Los límites de escritura de `1.65 V` en equipos de escritorio y `1.50 V` en portátiles no son recomendaciones. Si falla la escritura, consulta la [guía de alto voltaje ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="Overclocking DDR5 valores actuales y objetivo"><br><b>OC de memoria</b>: Compara valores actuales y objetivo de frecuencia, tiempos, voltajes y señalización antes de escribir en la BIOS.</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="Detalles SPD DDR5 por ranura"><br><b>Detalles SPD</b>: Consulta chips, sensores PMIC, tiempos JEDEC y perfiles EXPO / XMP por ranura.</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="Requisitos de alto voltaje ACPI"><br><b>Alto voltaje ACPI</b>: Comprueba el límite activo de voltaje y el estado de las tres condiciones de desbloqueo.</td>
</tr>
</table>

## Compatibilidad

Se necesitan **Windows 10 / 11 x64** y permisos de administrador. Las funciones disponibles dependen de la CPU, la placa base y la BIOS, según la detección en tiempo de ejecución.

Las tablas PM Table de la mayoría de los procesadores Ryzen 5000 / 7000 / 9000 están soportadas. Si en ciertas plataformas móviles, modelos nuevos o versiones recientes de AGESA faltan o son incorrectas las lecturas de consumo, voltaje o frecuencia, comparte los registros de `logs\` junto con tu CPU, placa base y versión de BIOS en [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) o en el grupo de QQ para su adaptación. También puedes adjuntar el CSV de **Registro de ejecución → Exportar PM Table**.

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
