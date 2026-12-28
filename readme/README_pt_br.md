<div align="center">

# AMD Ryzen PBO Studio

**Ajustes e testes de estabilidade no Windows para AMD Ryzen 5000, 7000 e 9000**

[![Versão](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Vers%C3%A3o&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Downloads&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licença](https://img.shields.io/badge/Licen%C3%A7a-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · **Português (Brasil)** · [Русский](README_ru.md)

[Baixar a versão mais recente](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guia de uso](https://lengmo23.github.io/RyzenPboStudio/en/) · [Servidor MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

Com o AMD Ryzen PBO Studio, você ajusta o Curve Optimizer (CO) por núcleo, monitora frequências, temperatura e consumo em tempo real e testa a estabilidade com o y-cruncher. Se uma thread falhar, o aplicativo identifica o núcleo físico e pode ajustar o CO e repetir o teste automaticamente.

Também é possível consultar dados SPD e perfis EXPO / XMP da memória DDR5 e ajustar frequência, temporizações e tensões em placas-mãe compatíveis.

Você também pode conectar um agente de IA, como o Claude Code ou o Codex, e deixar que ele teste e ajuste por você. Veja [Ajuste com IA via MCP](#mcp).

![Ajustes do PBO e monitoramento em tempo real](../docs/images/pbo-tuning.png)

## 📦 Download

Abra [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), expanda **Assets** e escolha o arquivo pelo sufixo:

| Sufixo | Quando escolher | Conteúdo |
| --- | --- | --- |
| **`-net8contained.zip`** (recomendado) | Não sabe se tem .NET 8 ou prefere extrair e executar | Aplicativo + runtime .NET 8 + y-cruncher + instalador PawnIO |
| **`-lite.zip`** | [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) já instalado, download menor | Aplicativo + y-cruncher + instalador PawnIO (sem runtime) |
| **`-update.zip` / `-net8patch-*.zip`** | **Para atualizações automáticas** | Apenas arquivos de atualização (sem y-cruncher nem ferramentas) |

> [!WARNING]
> Alterar o PBO ou a memória pode causar erros de cálculo, telas azuis, reinicializações ou perda de dados. Uma falha no treinamento da memória pode impedir a inicialização. Salve seu trabalho e confira os valores e o procedimento de recuperação da placa-mãe antes de gravar na BIOS.

1. **Extraia todo o arquivo** e execute `AMD Ryzen PBO Studio.exe` como administrador.
2. Se solicitado, aceite instalar o driver [PawnIO](https://pawnio.eu) incluído. Nos ajustes do PBO, confira frequências por núcleo, CO e consumo.
3. Antes do primeiro teste, anote seus valores atuais de CO / CS e FMax. Vá para **Teste de estabilidade**, clique em **Alinhamento de tensão** se quiser gerar valores iniciais de CO por núcleo, ajuste CO / CS, selecione o modo manual e todos os núcleos, escolha os testes e inicie a execução.
4. Confira as rodadas no registro. Após aprovação em todos os testes, consulte os valores finais de CO em `profiles\final_offsets.txt`. O resultado vale apenas para as cargas escolhidas. Teste seus aplicativos de uso diário antes de aplicar o PBO automaticamente na inicialização.

<a id="mcp"></a>

## 🤖 Ajuste com IA via MCP

A partir da versão 4.1.0, o aplicativo permite que a IA controle o overclock via MCP. Com o [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP), agentes de IA como Claude Code, Codex e Cursor podem ler os sensores, executar testes de estabilidade, ajustar CO / CS / PBO e preencher os valores-alvo da memória para você.

1. **Instalar**: envie este texto a um agente de IA que possa executar comandos no seu PC, e ele instala tudo sozinho. Para instalar manualmente, baixe o pacote em [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) e siga o [guia de instalação (em inglês)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Instale o RyzenPboStudio-MCP para mim seguindo o guia de instalação do repositório: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **Permitir acesso**: ative **Configurações → Controle MCP** no aplicativo e reinicie o agente.
3. **Começar**: diga ao agente o que você quer, por exemplo “Mostre o estado atual da minha CPU”, “Faça overclock da minha CPU” ou “Faça overclock da minha memória”.

O controle MCP vem desativado por padrão e só aceita conexões deste PC. Cada gravação reduz CO ou CS em no máximo `5`, e os valores de PBO têm limite. O alinhamento de tensão reduz o CO passo a passo e pode ir além disso. **Só você pode gravar as configurações de memória na BIOS.** Se um travamento interromper um teste iniciado pela IA, ele não é retomado sozinho: você escolhe entre continuar ou deixar com a IA.

> [!IMPORTANT]
> **A IA nem sempre está certa.** Os valores e as conclusões dela servem apenas de referência. Baseie-se na estabilidade real do seu PC nos testes de estresse e no uso diário. Se surgirem erros, telas azuis ou reinicializações, volte às últimas configurações estáveis e confira você mesmo cada valor antes de gravar as configurações de memória na BIOS.

## ✨ Recursos

### Ajustes e monitoramento por núcleo

- **Ajustes do PBO** — Edite o CO por núcleo, PPT, TDC, EDC e FMax quando disponível. No Ryzen 9000, o Curve Shaper (CS) oferece cinco faixas de frequência e três de temperatura. Os cartões de CO, CS e PBO podem ser abertos cada um em sua própria janela.
- **Medição individual** — Leia frequência, frequência efetiva e Core VID de cada núcleo.
- **Alinhamento de tensão** — **Recurso principal.** Compara tensões na mesma frequência com um núcleo de referência por CCD e preenche sugestões de CO no editor. Os valores não são salvos automaticamente; valide sempre a estabilidade do CO em testes de estresse após o alinhamento.
- **Teste HTFmax e limites por núcleo** — Acompanhe o teto de frequência com o aumento da temperatura e limite cada núcleo separadamente.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="Curva do teste HTFmax"><br><b>Teste HTFmax</b>: Acompanha o teto de frequência conforme a temperatura sobe, com modo somente registro e exportação CSV.</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="Limites de frequência por núcleo"><br><b>Limites por núcleo</b>: Calibra ou ajusta CPPC MaxPerf por núcleo em cada CCD, com aplicação opcional na inicialização.</td>
</tr>
</table>

#### As 5 etapas do alinhamento de tensão

Depois de clicar no botão de alinhamento de tensão e escolher o CO inicial, o programa executa estas etapas automaticamente:

1. **Definir o CO inicial**: Todos os núcleos recebem o mesmo CO inicial. O CS não muda.
2. **Medição single-core**: A frequência e a tensão de cada núcleo são medidas. Em cada CCD, entre os núcleos de maior CPPC, o que precisa de menos tensão na mesma frequência vira o núcleo de referência.
3. **Alinhamento de tensão**: As tensões são comparadas na mesma frequência. Nos núcleos mais de 5 mV acima da referência, o CO é reduzido passo a passo e o CCD é medido de novo após cada rodada, até 8 rodadas.
4. **Alinhamento de frequência**: O CO de todo o CCD é reduzido em rodadas de 4 passos até a frequência parar de subir. Se o FMax for atingido antes, são feitas mais 3 rodadas para baixar a tensão. Depois o CO sobe 2 passos a partir do menor valor medido corretamente. Todos os núcleos são medidos de novo, e os que ficam mais de 15 MHz abaixo do mais rápido recebem ajuste fino. Mudanças sem ganho são desfeitas.
5. **Realinhamento de tensão**: Cada passo de CO altera a tensão de forma diferente em cada núcleo, por isso as tensões voltam a se afastar após a etapa 4. A etapa 3 é repetida com o CO reduzido, até 4 rodadas por CCD.

Um núcleo com erro de cálculo volta ao último CO sem erros e deixa de ser reduzido. Se você interromper o processo, o CO daquele momento é mantido.

### Testes de estresse por núcleo ou CCD

Teste todos os núcleos, uma seleção, um CCD ou cada CCD em sequência. Recomenda-se o modo **Sequencial**.

| Modo | Execução e personalização | Plano padrão e tempo estimado |
| --- | --- | --- |
| **Individual** | Escolha 1 item entre os 8 testes de estresse do y-cruncher (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) ou `YC018` (benchmark Pi 5b / 10b focado em memória, sempre todos os núcleos), com rodadas e duração personalizáveis. | `VT3` × 10 rodadas, 2 min/rodada (~20 min); `YC018` varia conforme o hardware |
| **Sequencial (recomendado para iniciantes)** | Conclui todas as rodadas de cada teste em ordem; lista, rodadas e duração são personalizáveis. | `VT3` 20 rodadas → `BKT` 10 → `SVT` 10, 2 min/rodada (~80 min) |
| **Combinado** | Executa os testes selecionados em sequência a cada rodada; testes, rodadas e duração são personalizáveis. | `VT3 → BKT → SVT` (2 min cada) × 10 rodadas (~6 min/rodada, ~60 min no total) |

Estimativas para uma única seleção; o tempo real pode aumentar caso erros exijam novas tentativas. Ao testar os CCDs separadamente, cada um executa a sequência completa.

#### Tratamento de erros e recuo automático do CO

Quando o y-cruncher relata um erro, o aplicativo mapeia a thread lógica com falha para o núcleo físico correspondente. No modo automático, apenas o CO dos núcleos físicos afetados recua pelo passo configurado, os demais permanecem inalterados e a rodada atual é executada novamente.

| Caso de falha | Modo manual | Modo automático |
| --- | --- | --- |
| Núcleo com falha identificado | Avisa e para sem alterar parâmetros | Recua apenas os núcleos físicos afetados (sem duplicar, uma vez por núcleo na rodada) |
| O y-cruncher fecha sem identificar núcleo | Avisa e para sem alterar parâmetros | Recua apenas os núcleos no escopo do teste atual; os demais permanecem inalterados |

O modo manual valida a estabilidade das configurações atuais; o modo automático converge o CO por núcleo automaticamente. O passo vai de `+1` a `+5` (padrão `+2`), com limite de `+30`; quando não há mais margem de recuo, o teste para automaticamente.

### Registros e retomada

O registro mostra threads com erro, núcleos físicos correspondentes e ajustes de CO. Os registros ficam em `logs\` e as configurações e o progresso em `profiles\`.

**Se ocorrer travamento do sistema ou queda de energia durante o teste, o aplicativo reinicia automaticamente após entrar no Windows e retoma a etapa interrompida.** Por padrão, a recuperação recua um passo em todos os slots de CO ativos; se você assumiu o controle manualmente, seus valores manuais são mantidos.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="Modos do teste de estabilidade, escopo e opções de CO"><br><b>Teste de estabilidade</b>: Escolha testes individuais, sequenciais ou combinados, escopo de núcleos, medição individual e alinhamento de tensão.</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="Registro de execução e histórico"><br><b>Registro</b>: Registra cada rodada, threads com erro mapeadas para núcleos físicos e cada recuo automático de CO.</td>
</tr>
</table>

### Overclock de memória DDR5

Confira SPD, chips, temporizações JEDEC e perfis EXPO / XMP por slot. Use os valores do EXPO ou importe perfis deste aplicativo ou do Cat-girl memoryOC. Confira frequência, temporizações e tensões antes de exportar. Em desktops, preencher a partir do EXPO / XMP também define CPU VDDIO em 1,40 V: o perfil não traz esse valor, e o padrão de 1,10 V da placa-mãe pode impedir a inicialização.

O botão **Gravar na BIOS** vem bloqueado por padrão e requer ativar o modo especialista nas configurações (além de suporte a `AMD_ACPI` na placa-mãe). Reinicie, aguarde o treinamento da memória e confira os valores. Consultar o SPD e editar metas dispensa o modo especialista.

#### Requisitos de alta tensão do PMIC

Clique no status de alta tensão ACPI acima de `DRAM VDD`. Basta atender a **uma** das condições para solicitar alta tensão via ACPI.

1. Indicador de alta tensão EXPO (`SPD[0x347] bit 0 = 1`).
2. O PMIC consta na lista de permissões do AGESA APCB.
3. Na BIOS, abra `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` e defina **as duas opções** `VDD Stepping Control` e `VDDQ Stepping Control` como `10 mV`.

> [!IMPORTANT]
> **O desbloqueio não garante a aplicação da tensão.** Com a opção 3, um PMIC fora da lista do fabricante da placa-mãe pode rejeitar a solicitação. Após reiniciar, compare as leituras de `DRAM VDD` e `DRAM VDDQ` da placa com os valores definidos.
>
> Os limites de gravação de `1.65 V` em desktops e `1.50 V` em notebooks não são recomendações. Se a gravação falhar, consulte o [guia de alta tensão ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="Overclock DDR5 valores atuais e metas"><br><b>OC de memória</b>: Compare valores atuais e metas de frequência, temporizações, tensões e sinalização antes de gravar na BIOS.</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="Detalhes SPD DDR5 por slot"><br><b>Detalhes SPD</b>: Verifique chips, sensores PMIC, temporizações JEDEC e perfis EXPO / XMP por slot.</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="Requisitos de alta tensão ACPI"><br><b>Alta tensão ACPI</b>: Confira o teto de tensão ativo e o status das três condições de desbloqueio.</td>
</tr>
</table>

## Compatibilidade

Requer **Windows 10 / 11 x64** e privilégios de administrador. Os recursos disponíveis dependem da CPU, da placa-mãe e da BIOS, conforme detectados em tempo de execução.

As PM Tables da maioria dos processadores Ryzen 5000 / 7000 / 9000 convencionais já são compatíveis. Caso certas plataformas móveis, modelos mais novos ou versões recentes de AGESA apresentem leituras ausentes ou incorretas de consumo, tensão ou frequência, envie os arquivos de `logs\` junto com sua CPU, placa-mãe e versão da BIOS pelo [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) ou grupo QQ para adaptação. Você também pode anexar o CSV de **Log de execução → Exportar PM Table**.

| Recurso | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO por núcleo, PPT / TDC / EDC | Sim | Sim | Sim |
| Alterar FMax | — | Sim | Sim |
| Curve Shaper | — | — | Sim |
| Classificação CPPC | Ativar CPPC na BIOS | Sim | Sim |

<a id="qq-group"></a>

## 💬 Comunidade e sugestões

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

Relate erros ou sugira recursos em [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues). Para tirar dúvidas e compartilhar ajustes e resultados, entre no grupo [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) ou procure o número do grupo no QQ.

Informe a versão do aplicativo, CPU, placa-mãe, versão da BIOS e passos para reproduzir o problema. Oculte dados pessoais em capturas e registros.

## 🔧 Compilar a partir do código-fonte

<details>
<summary>.NET 8 SDK · PowerShell</summary>

Execute no PowerShell na raiz do repositório.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

A saída em `publish\` requer .NET 8 Desktop Runtime. A compilação copia os itens disponíveis na raiz (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) e ignora os ausentes. Baixe uma versão publicada para obter todas as ferramentas.

</details>

## 🙏 Autores e agradecimentos

Desenvolvido por [@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)). Overclock de memória em colaboração com [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC).

### Componentes de terceiros

| Projeto | Função |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Acesso à SMU Ryzen e aos parâmetros |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | Referência de comandos SMU e estrutura da PM Table |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | Fornece `inpoutx64.dll` |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | Mecanismo de teste de estresse © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | Driver de kernel para acesso ao hardware |

## ⭐ Histórico de estrelas

Se o AMD Ryzen PBO Studio economizou seu tempo, dê uma estrela no [GitHub](https://github.com/lengmo23/RyzenPboStudio) para ajudar outros usuários Ryzen a encontrá-lo.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Histórico de estrelas" width="100%">
  </picture>
</a>

## 📄 Licença

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Distribuído sob [GPL-3.0](../LICENSE) sem garantia. Componentes de terceiros mantêm suas próprias licenças. Consulte os [avisos de terceiros](../THIRD-PARTY-NOTICES.txt).
