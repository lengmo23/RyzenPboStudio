<div align="center">

# AMD Ryzen PBO Studio

**Ajustes e testes de estabilidade no Windows para AMD Ryzen 5000, 7000 e 9000**

[![Versão](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Vers%C3%A3o&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Downloads&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licença](https://img.shields.io/badge/Licen%C3%A7a-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · **Português (Brasil)** · [Русский](README_ru.md)

[Versão mais recente](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guia de uso](https://lengmo23.github.io/RyzenPboStudio/en/) · [Servidor MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

O AMD Ryzen PBO Studio permite ajustar cada núcleo, testar a estabilidade das configurações com o y-cruncher e identificar o núcleo associado a uma falha. Em placas-mãe compatíveis, o aplicativo também permite consultar os dados dos módulos DDR5 e preparar os ajustes de memória para a BIOS.

[Primeiros passos](#start) · [Ajuste com IA](#mcp) · [PBO](#pbo) · [Alinhamento de tensão](#alignment) · [Testes de estabilidade](#stability) · [DDR5](#ddr5)

> [!IMPORTANT]
> Recentemente, encontramos uma versão modificada que usava o código deste projeto sem mencionar o autor original. Melhorias são bem-vindas e você pode assinar suas próprias alterações. **Ao redistribuir o software, mantenha o crédito ao autor original e os avisos de direitos autorais.** [Orientações para redistribuição e exemplo de atribuição](#attribution)

<a id="start"></a>

## 📦 Download e primeira execução

A seção **Assets** do [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) oferece dois pacotes para a primeira instalação. Ambos incluem o aplicativo, o y-cruncher e o instalador do PawnIO.

- **`-net8contained.zip`** inclui o .NET 8 e é indicado quando a versão do runtime instalado é desconhecida.
- **`-lite.zip`** ocupa menos espaço e requer a instalação prévia do [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0).

O aplicativo usa `-update.zip` e `-net8patch-*.zip` nas atualizações automáticas. Esses pacotes não incluem as ferramentas.

A primeira execução requer a extração de todo o conteúdo do arquivo e a abertura de `AMD Ryzen PBO Studio.exe` como administrador. Se o driver [PawnIO](https://pawnio.eu) estiver ausente, o aplicativo solicitará autorização para instalar a cópia incluída no pacote. Recomenda-se anotar os valores atuais de CO, CS e Fmax antes de alterá-los.

> [!WARNING]
> Alterar o PBO ou os parâmetros de memória pode causar erros de cálculo, telas azuis, reinicializações ou perda de dados. Uma falha no treinamento da memória pode impedir a inicialização. É necessário salvar o trabalho em andamento antes dos testes. Antes de gravar na BIOS, é preciso verificar os valores-alvo e consultar o procedimento de recuperação da placa-mãe.

<a id="mcp"></a>

## 🤖 Ajuste com IA via MCP

Desde a versão 4.1.0, o aplicativo admite o controle de overclock via MCP. Com o [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP), agentes de IA como Claude Code, Codex e Cursor podem ler os sensores, executar testes de estabilidade, ajustar CO / CS / PBO e preencher os valores-alvo da memória.

1. Para a **instalação automática**, um agente de IA com permissão para executar comandos locais pode usar a instrução a seguir. A instalação manual utiliza o pacote disponível em [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) e segue as etapas do [guia de instalação (em inglês)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Instale o RyzenPboStudio-MCP conforme o guia de instalação do repositório https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. A **autorização de acesso** requer a ativação de **Configurações → Controle MCP** no aplicativo e a reinicialização do agente.
3. As **operações disponíveis** incluem a consulta ao estado atual da CPU e o overclock da CPU e da memória.

O controle MCP permanece desativado por padrão e aceita apenas conexões locais. Cada gravação pode reduzir o CO ou o CS em até `5`. Os valores de PBO têm limites máximos. O alinhamento de tensão reduz o CO em etapas e pode resultar em uma redução total maior. **Somente o usuário pode gravar os ajustes de memória na BIOS.** Se um travamento interromper um teste iniciado pela IA, o aplicativo aguarda a decisão do usuário de retomar o teste ou devolver o controle ao agente.

> [!IMPORTANT]
> **As recomendações da IA são apenas uma referência e podem conter erros.** A estabilidade deve ser verificada em testes de estresse e nos aplicativos de uso cotidiano. Em caso de erros, telas azuis ou reinicializações, é necessário restaurar a última configuração estável. O usuário deve revisar cada parâmetro de memória antes de gravar na BIOS.

<a id="pbo"></a>

## ✨ Ajuste por núcleo e monitoramento da CPU

A página **Ajuste de PBO** permite comparar os núcleos sob a mesma carga. A barra superior mostra potência, corrente e temperatura. O painel de cada CCD exibe a frequência, a frequência efetiva (**EFF**), o valor do Curve Optimizer (**CO**) e o Core VID de cada núcleo.

Os cartões inferiores permitem ajustar o CO por núcleo e alterar PPT, TDC, EDC e Fmax conforme o suporte do processador. Nos Ryzen 9000, o Curve Shaper (**CS**) permite definir compensações para cinco faixas de frequência e três faixas de temperatura. Cada cartão pode ser aberto em uma janela independente.

*As capturas de tela apresentam dados de exemplo. Cada imagem contém um link para a versão em tamanho original.*

[![Ajustes do PBO e monitoramento em tempo real](../docs/images/en/pbo-tuning.png)](../docs/images/en/pbo-tuning.png)

<details>
<summary>Teste HTFmax · Relação entre temperatura e limite de frequência</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/) (High-Temperature Fmax) é o limite da frequência de boost que, em alguns modelos Ryzen, diminui à medida que a temperatura da CPU aumenta. Na curva simulada, **Freq Limit** permanece abaixo de **Fmax** a partir de aproximadamente 64 °C. O aplicativo usa esse ponto para estimar a temperatura de início da limitação.

A opção **Freq Limit** exibe o gráfico da frequência máxima em função da temperatura da CPU. O modo **Somente registrar** coleta as leituras sem aplicar carga adicional. A exportação em CSV permite comparar os resultados de diferentes testes.

[![Curva do teste HTFmax](../docs/images/en/htfmax-test.png)](../docs/images/en/htfmax-test.png)

</details>

<details>
<summary>Limite por núcleo · Calibração e ajuste da frequência máxima</summary>

A opção **Limite por núcleo**, ao lado do nome do CCD, permite calibrar a frequência-alvo do CCD ou fazer o ajuste fino do CPPC MaxPerf de cada núcleo. **Aplicar limite ao iniciar** reaplica os limites salvos no início da sessão do Windows.

[![Limites de frequência por núcleo](../docs/images/en/per-core-limit.png)](../docs/images/en/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ Medição por núcleo e alinhamento de tensão

Em **Teste de estabilidade**, **Boost single-core** mede a frequência, a frequência efetiva e o Core VID com o CO atual. **Alinhar tensão** usa o CO inicial selecionado para reduzir as diferenças de tensão na mesma frequência. Durante o processo, o aplicativo altera o CO diretamente na CPU e, ao final, preenche o editor com os resultados. **É necessário verificar a estabilidade dos valores antes de salvá-los manualmente.**

[![Botões de medição por núcleo e alinhamento de tensão à direita do teste de estabilidade](../docs/images/en/alignment-entry.png)](../docs/images/en/alignment-entry.png)

### Procedimento de ajuste automático do CO

1. **CO inicial**. O aplicativo atribui o mesmo CO inicial a todos os núcleos e mantém o CS inalterado. Se o CO inicial for negativo, antes ele mede a tensão padrão com CO 0 como base de comparação.
2. **Medição por núcleo**. O aplicativo mede a frequência e a tensão de cada núcleo. Entre os núcleos com a maior pontuação CPPC de cada CCD, seleciona como referência o que exige a menor tensão na mesma frequência.
3. **Alinhamento de tensão**. Para uma mesma frequência, o aplicativo reduz gradualmente o CO dos núcleos cuja tensão excede a referência em mais de 5 mV. Após cada rodada, repete a medição do CCD, até o limite de 8 rodadas.
4. **Alinhamento de frequência**. O aplicativo reduz o CO de todo o CCD em 4 passos por rodada até que a frequência pare de aumentar. Se a frequência atingir o Fmax antes disso, o aplicativo executa mais 3 rodadas para reduzir a tensão. Em seguida, aumenta o CO em 2 passos a partir do menor valor medido sem erros. Após medir novamente todos os núcleos, ajusta os que estão mais de 15 MHz abaixo do mais rápido e reverte as alterações sem ganho de frequência.
5. **Realinhamento de tensão**. O efeito de cada passo de CO sobre a tensão varia entre os núcleos. Para corrigir as diferenças após a etapa 4, o aplicativo repete a etapa 3 com o CO reduzido, até o limite de 4 rodadas por CCD.

Em caso de erro de cálculo, o aplicativo restaura o último CO sem erros do núcleo afetado e suspende novas reduções nesse núcleo. A interrupção manual mantém o CO em vigor naquele momento.

<details>
<summary>Gráfico de alinhamento de tensão e tabela de resultados</summary>

A opção **Gráfico** compara as medições padrão (CO 0) e finais do CCD selecionado. A faixa verde indica a margem de ±5 mV em relação ao núcleo de referência. No exemplo, seis dos outros sete núcleos ficaram nessa faixa. Um erro de cálculo interrompeu o ajuste do C05.

[![Alinhamento por CCD com faixa de ±5 mV e CO por núcleo](../docs/images/en/voltage-alignment.png)](../docs/images/en/voltage-alignment.png)

A **Tabela de resultados** mostra a frequência, a tensão, a diferença de tensão e o CO final de cada núcleo. O gráfico do último alinhamento concluído continua disponível durante o Boost single-core e após o cancelamento de um novo alinhamento.

[![Medições por núcleo antes e depois do alinhamento de tensão, com CO final e status](../docs/images/en/alignment-table.png)](../docs/images/en/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 Testes de estabilidade e estatísticas por núcleo

O modo **Manual** verifica as configurações atuais e interrompe o teste em caso de erro, sem alterar o CO. No modo **Auto**, o aplicativo aumenta o CO dos núcleos afetados e repete o teste. Para o primeiro teste, recomenda-se a combinação de **Sequencial** e **Todos os núcleos**. Também é possível testar apenas os núcleos selecionados, um único CCD ou cada CCD por vez.

Em **Por núcleo**, a linha selecionada mostra o horário, o teste e a rodada de cada alteração do CO. No exemplo, o C05 registrou quatro erros locais e um ajuste em grupo. Com cinco incrementos de `+2`, o CO passou de `−26` para `−16`. O símbolo `?` indica uma alteração sem confirmação.

[![Estatísticas e histórico do CO do C05 no teste de estabilidade](../docs/images/en/stability-test.png)](../docs/images/en/stability-test.png)

<details>
<summary>Log de execução · Relação entre erros nas threads e ajustes do CO</summary>

O horário indicado em **Por núcleo** permite localizar o evento correspondente no **Log de execução**. No exemplo, o y-cruncher registrou uma falha na thread lógica 10, que nessa CPU corresponde ao núcleo físico 05. O CO desse núcleo passou de `−26` para `−24`.

[![Registro de execução e histórico](../docs/images/en/logging.png)](../docs/images/en/logging.png)

</details>

<details>
<summary>Testes único, sequencial e combinado · Duração padrão</summary>

| Modo | Execução e personalização | Plano padrão e tempo estimado |
| --- | --- | --- |
| **Teste único** | Seleção de 1 dos 8 testes de estresse do y-cruncher (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) ou de `YC018` (benchmark Pi 5b / 10b com uso intensivo de memória, sempre em todos os núcleos). O número de rodadas e a duração são configuráveis. | `VT3` × 10 rodadas, 2 min/rodada (~20 min). A duração de `YC018` depende do hardware. |
| **Sequencial (recomendado para o primeiro teste)** | O aplicativo conclui todas as rodadas de cada teste antes de iniciar o seguinte. A lista de testes, as rodadas e a duração são configuráveis. | `VT3` 20 rodadas → `BKT` 10 → `SVT` 10, 2 min/rodada (~80 min) |
| **Combinado** | Cada rodada inclui todos os testes selecionados em sequência. A seleção de testes, as rodadas e a duração são configuráveis. | `VT3 → BKT → SVT` (2 min cada) × 10 rodadas (~6 min/rodada, ~60 min no total) |

As estimativas correspondem a uma única seleção de núcleos. Novas tentativas após erros podem prolongar o teste. Nos testes por CCD, a sequência completa se repete em cada CCD.

</details>

<details>
<summary>Correção automática do CO em caso de erro</summary>

O aplicativo identifica o núcleo físico de cada thread lógica que falhou. O CO de cada núcleo afetado aumenta no máximo um passo por rodada. O passo padrão é `+2`, ajustável de `+1` a `+5`. O teste é interrompido se um núcleo com falha já estiver em `+30` ou se nenhum núcleo do grupo tiver margem para outro aumento.

| Caso de falha | Modo manual | Modo automático |
| --- | --- | --- |
| Núcleo com falha identificado | Notificação e interrupção sem alteração dos parâmetros | Aumento do CO apenas nos núcleos físicos afetados, uma vez por núcleo a cada rodada |
| Encerramento inesperado do y-cruncher sem identificação do núcleo | Notificação e interrupção sem alteração dos parâmetros | Aumento do CO limitado aos núcleos incluídos no teste atual |

</details>

### Resultados e testes interrompidos

Após a aprovação em todas as rodadas, os valores finais de CO ficam disponíveis em `profiles\final_offsets.txt`. O resultado abrange apenas as cargas testadas. Recomenda-se verificar a estabilidade nos aplicativos de uso cotidiano antes de ativar a aplicação automática do PBO na inicialização. O aplicativo salva os logs completos em `logs\` e as configurações e o progresso dos testes em `profiles\`.

Após um travamento ou uma queda de energia, o aplicativo pode retomar a etapa interrompida no próximo início de sessão do Windows. Por padrão, a recuperação aumenta o CO em um passo em **todos os núcleos habilitados**. Se o usuário assumiu o controle manual do CO durante a interrupção, o aplicativo mantém os valores definidos manualmente. A retomada de testes iniciados pela IA depende da decisão do usuário.

<a id="ddr5"></a>

## 💾 Overclock de memória DDR5

Em **OC de memória**, as colunas **Atual** e **Alvo** permitem comparar os valores antes de alterar a frequência, as temporizações, as tensões ou os parâmetros de sinal. Um traço indica que o valor-alvo é somente leitura. No exemplo, o tREFI exibe `65535` e não possui campo de edição.

[![Overclock DDR5 valores atuais e metas](../docs/images/en/memory-oc.png)](../docs/images/en/memory-oc.png)

<details>
<summary>Detalhes SPD · Módulos e perfis de memória</summary>

A seleção de um slot exibe os chips de memória, as leituras do PMIC, as temporizações JEDEC e os perfis EXPO / XMP do módulo. A consulta ao SPD e a edição dos valores-alvo estão disponíveis mesmo com o modo avançado desativado.

[![Detalhes SPD DDR5 por slot](../docs/images/en/spd-details.png)](../docs/images/en/spd-details.png)

</details>

Os valores-alvo podem ser carregados do EXPO / XMP ou importados de um perfil deste aplicativo ou do Cat-girl memoryOC. Após a revisão dos valores, a exportação do perfil permite conservar uma cópia. Em desktops, o carregamento do EXPO / XMP também preenche o campo CPU VDDIO com `1.40 V`. O perfil omite esse parâmetro e alguns sistemas podem não iniciar com a tensão padrão de `1.10 V` da placa-mãe.

<details>
<summary>Alta tensão DRAM ACPI · Limite de tensão e condições de desbloqueio</summary>

A opção **Alta tensão DRAM ACPI**, acima de **DRAM VDD**, indica as condições atendidas pelo hardware. Basta atender a uma das condições a seguir para solicitar alta tensão via ACPI.

1. O indicador de alta tensão do EXPO está ativo (`SPD[0x347] bit 0 = 1`).
2. O PMIC consta na lista de permissões do AGESA APCB.
3. No menu da BIOS `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`, **as duas opções** `VDD Stepping Control` e `VDDQ Stepping Control` estão configuradas para `10 mV`.

[![Requisitos de alta tensão ACPI](../docs/images/en/acpi-hv.png)](../docs/images/en/acpi-hv.png)

> [!IMPORTANT]
> **O desbloqueio não garante a aplicação da tensão solicitada.** Com a opção 3, um PMIC fora da lista do fabricante da placa-mãe pode rejeitar a solicitação. Após a reinicialização, é necessário comparar as leituras de `DRAM VDD` e `DRAM VDDQ` da placa com os valores-alvo.
>
> Os limites de gravação de `1.65 V` em desktops e `1.50 V` em notebooks não representam valores recomendados. O [guia de alta tensão ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage) descreve o procedimento em caso de falha na gravação.

</details>

A opção **Gravar na BIOS** requer uma placa-mãe compatível com `AMD_ACPI` e a ativação de **Configurações → Modo avançado**. Cada valor-alvo deve ser revisado antes da confirmação. Após reiniciar o PC, é necessário aguardar o fim do treinamento da memória e comparar as leituras reais com os valores-alvo.

## ✅ Compatibilidade

Requer **Windows 10 / 11 x64** e privilégios de administrador. Os recursos disponíveis dependem da CPU, da placa-mãe e da BIOS, conforme detectados em tempo de execução.

O aplicativo reconhece as PM Tables da maioria dos processadores Ryzen 5000 / 7000 / 9000. Em algumas plataformas móveis, modelos recentes ou versões novas do AGESA, as leituras de consumo, tensão ou frequência podem estar ausentes ou incorretas. Ao relatar essas ocorrências no [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) ou no grupo do QQ, recomenda-se anexar os arquivos de `logs\` e informar os modelos da CPU e da placa-mãe e a versão da BIOS. O relatório também pode incluir o CSV gerado em **Log de execução → Exportar PM Table**.

| Recurso | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO por núcleo, PPT / TDC / EDC | Sim | Sim | Sim |
| Alteração do Fmax | — | Sim | Sim |
| Curve Shaper | — | — | Sim |
| Classificação CPPC | Requer CPPC habilitado na BIOS | Sim | Sim |

<a id="qq-group"></a>

## 💬 Comunidade e sugestões

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

O [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) centraliza os relatos de erros e as sugestões de recursos. O grupo [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) é destinado a dúvidas técnicas e ao compartilhamento de ajustes e resultados de testes. Também é possível localizar o grupo pelo número no QQ.

### Relato de problemas e informações de diagnóstico

Envie as informações disponíveis sobre a falha pelo [formulário de relato de problemas em inglês](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml). Marque como desconhecidos os dados que não puder confirmar.

- **Ambiente de execução** — Versões do aplicativo e do Windows, modelo e Stepping da CPU, modelo da placa-mãe e versões da BIOS e do AGESA.
- **Configuração atual** — CO, CS, Fmax, PPT, TDC, EDC, Scalar, BCLK e parâmetros de memória relevantes.
- **Descrição da falha** — Etapas para reproduzi-la, resultado esperado e resultado observado, data, horário e frequência das ocorrências.
- **Anexos de diagnóstico** — Capturas de tela relevantes, log completo da falha ou do teste, mensagens de erro originais e rastreamentos de pilha das exceções.
- **Problemas de monitoramento ou compatibilidade** — Se disponível, anexe o CSV gerado em **Log de execução → Exportar PM Table**.
- **Problemas nos testes de estabilidade** — Plano de testes, núcleos incluídos, estatísticas por núcleo e histórico de correções do CO após as falhas.

Nos **relatos com auxílio de IA**, o agente deve reunir e organizar os dados de diagnóstico disponíveis, as mensagens de erro originais e o contexto de cada ocorrência. Deve listar as etapas da investigação e os resultados das verificações, distinguindo as observações e medições das hipóteses.

Antes do envio, revise o texto e os anexos e remova dados pessoais, números de série dos dispositivos, nomes de usuário e outras informações sensíveis. O agente de IA deve apresentar todo o conteúdo ao usuário e obter sua confirmação antes de carregar arquivos ou enviar o relato.

## 🔧 Compilação a partir do código-fonte

<details>
<summary>.NET 8 SDK · PowerShell</summary>

O comando a seguir deve ser executado no PowerShell a partir da raiz do repositório.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

A versão gerada em `publish\` requer o .NET 8 Desktop Runtime. A compilação copia os recursos disponíveis na raiz do repositório (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) e ignora os ausentes. Os pacotes de instalação publicados incluem todas as ferramentas.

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

O gráfico apresenta a evolução do número de estrelas do repositório do AMD Ryzen PBO Studio no [GitHub](https://github.com/lengmo23/RyzenPboStudio).

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Histórico de estrelas" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 Licença

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Distribuído sob a licença [GPL-3.0](../LICENSE), sem garantia. Os componentes de terceiros mantêm as licenças especificadas nos [avisos de terceiros](../THIRD-PARTY-NOTICES.txt).

Preserve os avisos de licença e de ausência de garantia e inclua o texto integral da GPL-3.0. Distribua as versões modificadas sob a GPL-3.0 e informe em destaque que você modificou o software e em que data. Se oferecer executáveis para download, inclua na mesma página um link para obter o código-fonte completo correspondente à versão distribuída, sem custo adicional.

Sugerimos incluir um crédito como este na janela “Sobre” ou nas notas da versão.

> Este software é baseado no [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio), desenvolvido por [@lengmo23](https://github.com/lengmo23) (冷漠OC).
