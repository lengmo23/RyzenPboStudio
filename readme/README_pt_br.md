<div align="center">

# AMD Ryzen PBO Studio

**Ajustes e testes de estabilidade no Windows para AMD Ryzen 5000, 7000 e 9000**

[![Versão](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Vers%C3%A3o&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=Downloads&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licença](https://img.shields.io/badge/Licen%C3%A7a-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · [Français](README_fr.md) · **Português (Brasil)** · [Русский](README_ru.md)

[Baixar a versão mais recente](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guia de uso](https://lengmo23.github.io/RyzenPboStudio/en/)

</div>

Com o AMD Ryzen PBO Studio, você ajusta o Curve Optimizer (CO) por núcleo, monitora frequências, temperatura e consumo em tempo real e testa a estabilidade com o y-cruncher. Se uma thread falhar, o aplicativo identifica o núcleo físico e pode ajustar o CO e repetir o teste automaticamente.

Também é possível consultar dados SPD e perfis EXPO / XMP da memória DDR5 e ajustar frequência, temporizações e tensões em placas-mãe compatíveis.

![Ajustes do PBO e monitoramento em tempo real](../docs/images/pbo-tuning.png)

## 📦 Download e primeira execução

Em [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), abra **Assets** e escolha o arquivo pelo sufixo. Ambos incluem o y-cruncher e o instalador do PawnIO.

| Seu computador | Pacote |
| --- | --- |
| Não sabe se tem o .NET 8 ou prefere executar após extrair | **`-net8contained.zip`** inclui o ambiente de execução |
| [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) já instalado | **`-lite.zip`** download menor |

O aplicativo usa `update` e `net8patch` nas atualizações automáticas.

> [!WARNING]
> Alterar o PBO ou a memória pode causar erros de cálculo, telas azuis, reinicializações ou perda de dados. Uma falha no treinamento da memória pode impedir a inicialização. Salve seu trabalho e confira os valores e o procedimento de recuperação da placa-mãe antes de gravar na BIOS.

1. **Extraia tudo** em uma pasta com permissão de gravação, mantendo `tools` e `lang`. Execute `AMD Ryzen PBO Studio.exe` como administrador.
2. Se solicitado, aceite instalar o driver [PawnIO](https://pawnio.eu) incluído. Nos ajustes do PBO, confira frequências por núcleo, CO e consumo.
3. Mantenha os valores atuais. No teste de estabilidade, selecione o modo manual e todos os núcleos, escolha os testes e inicie a execução.
4. Confira as rodadas no registro. Após aprovação em todos os testes, consulte os valores finais de CO em `profiles\final_offsets.txt`. O resultado vale apenas para as cargas escolhidas. Teste seus aplicativos de uso diário antes de aplicar o PBO automaticamente na inicialização.

## ✨ Recursos

### Ajustes e monitoramento por núcleo

- **Ajustes do PBO** — Edite o CO por núcleo, PPT, TDC, EDC e FMax quando disponível. No Ryzen 9000, o Curve Shaper (CS) oferece cinco faixas de frequência e três de temperatura.
- **Medição individual** — Leia frequência, frequência efetiva, VID e Core VID de cada núcleo sem alterar parâmetros.
- **Alinhamento de tensão** — O aplicativo compara tensões na mesma frequência com um núcleo de referência por CCD e sugere valores de CO no editor. Valide sob carga e salve manualmente.
- **Teste HTFmax e limites por núcleo** — Acompanhe o teto de frequência com o aumento da temperatura e limite cada núcleo separadamente.

<details>
<summary>Teste HTFmax e limites por núcleo</summary>

![HTFmax](../docs/images/htfmax-test.png)
![Teste HTFmax e limites por núcleo](../docs/images/per-core-limit.png)

</details>

### Testes de estresse por núcleo ou CCD

Teste todos os núcleos, uma seleção, um CCD ou cada CCD em sequência. Para começar, use o **teste sequencial** com os valores padrão.

| Modo | Execução | Duração padrão |
| --- | --- | --- |
| **Individual** | Escolha um ou mais testes e defina o número e a duração das rodadas. | 2 min por teste em cada rodada |
| **Sequencial (recomendado para iniciantes)** | Complete 20 rodadas de VT3, depois 10 de BKT e 10 de SVT. | 2 min por rodada, cerca de 80 min no total |
| **Combinado** | Execute VT3 → BKT → SVT em cada uma das 10 rodadas. | 2 min por teste, cerca de 6 min por rodada e 60 min no total |

Estimativas para uma seleção, sem transições nem novas tentativas. Ao testar os CCDs separadamente, cada um executa a sequência completa.

#### Quais núcleos mudam quando o teste falha?

Imagine que o Curve Optimizer (CO) esteja em `-20` em todos os núcleos. Na rodada 8, o y-cruncher aponta um erro. O aplicativo identifica o núcleo físico da thread afetada. Se apenas o núcleo 3 falhar, o modo automático muda seu CO para `-18` com o passo padrão, mantém os demais em `-20` e repete a rodada inteira.

| Resultado | Manual | Automático |
| --- | --- | --- |
| Núcleos identificados | Avisa e para sem alterar os parâmetros | Ajusta o CO uma vez por núcleo físico afetado |
| O y-cruncher fecha sem identificar o núcleo | Avisa e para sem alterar os parâmetros | Ajusta o CO apenas nos núcleos do teste atual |

**Use o modo manual para validar os ajustes atuais.** O automático corrige o CO e testa novamente. O passo vai de `+1` a `+5` (padrão `+2`). O teste para quando o limite de `+30` impede novos ajustes.

![Quais núcleos mudam quando o teste falha?](../docs/images/stability-test.png)

### Registros e retomada

O registro mostra threads com erro, núcleos físicos correspondentes e ajustes de CO. Os registros ficam em `logs\` e as configurações e o progresso em `profiles\`.

**Após travamento do sistema ou falta de energia**, entre no Windows para retomar a etapa interrompida. A recuperação ajusta em um passo todas as entradas de CO ativas. Se você assumiu o controle manual enquanto o aplicativo estava ocioso, seus valores são mantidos.

<details>
<summary>Registros e retomada</summary>

![Registros e retomada](../docs/images/logging.png)

</details>

### Overclock de memória DDR5

Confira SPD, chips, temporizações JEDEC e perfis EXPO / XMP por slot. Use os valores do EXPO ou importe perfis deste aplicativo ou do Cat-girl memoryOC. Confira frequência, temporizações e tensões antes de exportar.

![Overclock de memória DDR5](../docs/images/memory-oc.png)

**Gravar na BIOS** exige suporte a `AMD_ACPI` na placa-mãe e modo especialista nas configurações. Reinicie, aguarde o treinamento da memória e confira os valores. Consultar o SPD e editar metas dispensa o modo especialista.

#### Requisitos de alta tensão do PMIC

Clique no status de alta tensão ACPI acima de `DRAM VDD`. Basta atender a **uma** das condições para solicitar alta tensão via ACPI.

1. O indicador de alta tensão EXPO está ativo (`SPD[0x347] bit 0 = 1`).
2. O PMIC consta na lista de permissões do AGESA APCB.
3. Na BIOS, abra `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` e defina **as duas opções** `VDD Stepping Control` e `VDDQ Stepping Control` como `10 mV`.

> [!IMPORTANT]
> **O desbloqueio não garante a aplicação da tensão.** Com a opção 3, um PMIC fora da lista do fabricante da placa-mãe pode rejeitar a solicitação. Após reiniciar, compare as leituras de `DRAM VDD` e `DRAM VDDQ` da placa com os valores definidos.
>
> Os limites de gravação de `1.65 V` em desktops e `1.50 V` em notebooks não são recomendações. Se a gravação falhar, consulte o [guia de alta tensão ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<details>
<summary>SPD · Requisitos de alta tensão do PMIC</summary>

![DDR5 SPD](../docs/images/spd-details.png)
![Requisitos de alta tensão do PMIC](../docs/images/acpi-hv.png)

</details>

## Compatibilidade

Requer **Windows 10 / 11 x64**, privilégios de administrador e driver PawnIO funcional. O aplicativo detecta os recursos disponíveis conforme a CPU, a placa-mãe e a BIOS.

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
