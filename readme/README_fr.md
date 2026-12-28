<div align="center">

# AMD Ryzen PBO Studio

**Réglages et tests de stabilité sous Windows pour AMD Ryzen 5000, 7000 et 9000**

[![Version](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Version&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Téléchargements](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=T%C3%A9l%C3%A9chargements&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licence](https://img.shields.io/badge/Licence-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · **Français** · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[Télécharger la dernière version](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guide d’utilisation](https://lengmo23.github.io/RyzenPboStudio/en/) · [Serveur MCP](https://github.com/lengmo23/RyzenPboStudio-MCP)

</div>

AMD Ryzen PBO Studio permet de régler le Curve Optimizer (CO) par cœur, de suivre les fréquences, la température et la consommation en temps réel et de tester la stabilité avec y-cruncher. Si un thread échoue, l’application identifie le cœur physique et peut corriger son CO puis relancer le test automatiquement.

Vous pouvez aussi consulter les données SPD et les profils EXPO / XMP de la DDR5 et régler la fréquence, les timings et les tensions sur les cartes mères compatibles.

Vous pouvez aussi connecter un agent IA comme Claude Code ou Codex et lui confier les tests et les réglages. Voir [Réglage par IA via MCP](#mcp).

![Réglages PBO et suivi en temps réel](../docs/images/pbo-tuning.png)

## 📦 Téléchargement

Ouvrez [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), développez **Assets** et choisissez le fichier selon son suffixe :

| Suffixe | Quand le choisir | Contenu |
| --- | --- | --- |
| **`-net8contained.zip`** (recommandé) | Installation de .NET 8 incertaine ou lancement direct après extraction | Application + runtime .NET 8 + y-cruncher + installeur PawnIO |
| **`-lite.zip`** | [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) déjà installé, archive plus légère | Application + y-cruncher + installeur PawnIO (sans runtime) |
| **`-update.zip` / `-net8patch-*.zip`** | **Pour les mises à jour automatiques** | Fichiers de mise à jour uniquement (sans y-cruncher ni outils) |

> [!WARNING]
> Modifier le PBO ou la mémoire peut entraîner des erreurs de calcul, des écrans bleus, des redémarrages ou des pertes de données. Un échec de l’entraînement mémoire peut bloquer le démarrage. Enregistrez votre travail. Avant d’écrire dans le BIOS, vérifiez les cibles et la procédure de récupération de la carte mère.

1. **Extrayez toute l’archive** et lancez `AMD Ryzen PBO Studio.exe` en tant qu’administrateur.
2. Si nécessaire, acceptez l’installation du pilote [PawnIO](https://pawnio.eu) fourni. Dans les réglages PBO, vérifiez les fréquences par cœur, le CO et la consommation.
3. Avant le premier test, notez vos valeurs actuelles de CO / CS et Fmax. Passez à **Test de stabilité**, utilisez **Alignement des tensions** si besoin pour générer des valeurs initiales de CO par cœur, ajustez CO / CS, choisissez le mode manuel et tous les cœurs, sélectionnez les tests et lancez-les.
4. Consultez chaque tour dans le journal. Après réussite de tous les tests, les CO finaux figurent dans `profiles\final_offsets.txt`. Seules les charges choisies ont été vérifiées. Essayez vos applications habituelles avant d’activer le PBO automatique au démarrage.

<a id="mcp"></a>

## 🤖 Réglage par IA via MCP

Depuis la version 4.1.0, l’application permet à l’IA de contrôler l’overclocking via MCP. Avec [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP), des agents IA comme Claude Code, Codex et Cursor peuvent lire les capteurs, lancer des tests de stabilité, régler CO / CS / PBO et remplir les valeurs cibles de la mémoire.

1. **Installer** : envoyez ce texte à un agent IA capable d’exécuter des commandes sur votre PC, il installera tout lui-même. Pour une installation manuelle, téléchargez le paquet depuis [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) et suivez le [guide d’installation (en anglais)](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Installe RyzenPboStudio-MCP pour moi en suivant le guide d’installation du dépôt: https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. **Autoriser l’accès** : activez **Paramètres → Contrôle MCP** dans l’application, puis redémarrez l’agent.
3. **Commencer** : dites à l’agent ce que vous voulez, par exemple « Montre-moi l’état actuel de mon CPU », « Overclocke mon CPU » ou « Overclocke ma mémoire ».

Le contrôle MCP est désactivé par défaut et n’accepte que les connexions depuis ce PC. Chaque écriture abaisse CO ou CS de `5` au maximum, et les valeurs PBO sont plafonnées. L’alignement des tensions abaisse CO pas à pas et peut aller plus loin. **Vous seul pouvez écrire les réglages mémoire dans le BIOS.** Si un plantage interrompt un test lancé par l’IA, il ne reprend pas tout seul : vous choisissez de le continuer ou de le confier à l’IA.

> [!IMPORTANT]
> **L’IA n’a pas toujours raison.** Ses valeurs et ses conclusions sont données à titre indicatif. Fiez-vous à la stabilité réelle de votre PC lors des tests de stress et au quotidien. En cas d’erreurs, d’écrans bleus ou de redémarrages, revenez aux derniers réglages stables, et vérifiez vous-même chaque valeur avant d’écrire les réglages mémoire dans le BIOS.

## ✨ Fonctionnalités

### Réglage et suivi par cœur

- **Réglage PBO** — Modifiez le CO par cœur, PPT, TDC, EDC et Fmax si disponible. Sur Ryzen 9000, Curve Shaper (CS) propose cinq plages de fréquences et trois plages de températures. Les cartes CO, CS et PBO peuvent chacune s’ouvrir dans une fenêtre séparée.
- **Mesure individuelle** — Relevez la fréquence, la fréquence effective et le Core VID de chaque cœur.
- **Alignement des tensions** — **Fonctionnalité clé.** Compare les tensions à fréquence égale avec un cœur de référence par CCD et renseigne des valeurs de CO suggérées dans l’éditeur. Les résultats ne sont pas enregistrés automatiquement ; validez toujours la stabilité du CO par un test de charge après l’alignement.
- **Test HTFmax et limites par cœur** — Suivez le plafond de fréquence quand la température monte et limitez chaque cœur séparément.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/htfmax-test.png" width="390" alt="Courbe de test HTFmax"><br><b>Test HTFmax</b> : Suit le plafond de fréquence à mesure que la température augmente, avec mode enregistrement seul et export CSV.</td>
<td width="50%" valign="top"><img src="../docs/images/per-core-limit.png" width="390" alt="Limites de fréquence par cœur"><br><b>Limites par cœur</b> : Calibre ou ajuste CPPC MaxPerf par cœur et par CCD, avec application optionnelle au démarrage.</td>
</tr>
</table>

#### Les 5 étapes de l’alignement des tensions

Après un clic sur le bouton d’alignement des tensions et le choix du CO de départ, le programme exécute automatiquement ces étapes :

1. **Fixer le CO de départ**: Tous les cœurs reçoivent le même CO de départ. CS reste inchangé.
2. **Mesure monocœur**: La fréquence et la tension de chaque cœur sont mesurées. Dans chaque CCD, parmi les meilleurs cœurs CPPC, celui qui demande la tension la plus basse à fréquence égale devient le cœur de référence.
3. **Alignement de tension**: Les tensions sont comparées à fréquence égale. Sur les cœurs dépassant la référence de plus de 5 mV, le CO est abaissé par paliers et le CCD est remesuré après chaque tour, jusqu’à 8 tours.
4. **Alignement de fréquence**: Le CO de tout le CCD est abaissé par tours de 4 crans jusqu’à ce que la fréquence ne monte plus. Si Fmax est atteinte avant, 3 tours de plus réduisent la tension. Le CO est ensuite remonté de 2 crans depuis la valeur la plus basse mesurée correctement. Tous les cœurs sont remesurés, et ceux situés à plus de 15 MHz sous le plus rapide sont affinés. Les changements sans gain sont annulés.
5. **Réalignement de tension**: Un cran de CO ne modifie pas la tension de la même façon sur chaque cœur ; les tensions s’écartent donc de nouveau après l’étape 4. L’étape 3 est répétée avec le CO abaissé, jusqu’à 4 tours par CCD.

Un cœur en erreur de calcul revient à son dernier CO sans erreur et n’est plus abaissé. En cas d’arrêt, le CO du moment est conservé.

### Tests de charge par cœur ou CCD

Testez tous les cœurs, une sélection, un CCD ou chaque CCD à tour de rôle. Le mode **Séquentiel** est recommandé.

| Mode | Déroulement et personnalisation | Plan par défaut et durée estimée |
| --- | --- | --- |
| **Individuel** | Choisissez 1 test parmi les 8 tests de charge y-cruncher (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) ou `YC018` (benchmark Pi 5b / 10b intensif en mémoire, toujours tous cœurs), avec tours et durée réglables. | `VT3` × 10 tours, 2 min/tour (~20 min) ; `YC018` dépend du matériel |
| **Séquentiel (conseillé pour débuter)** | Termine tous les tours de chaque test dans l’ordre ; liste, tours et durée sont personnalisables. | `VT3` 20 tours → `BKT` 10 → `SVT` 10, 2 min/tour (~80 min) |
| **Combiné** | Enchaîne les tests sélectionnés à chaque tour ; sélection, nombre de tours et durée sont personnalisables. | `VT3 → BKT → SVT` (2 min chacun) × 10 tours (~6 min/tour, ~60 min au total) |

Estimations pour une seule sélection ; la durée réelle peut augmenter en cas d’erreurs et de reprises. En mode CCD par CCD, la séquence complète se répète sur chaque CCD.

#### Gestion des erreurs et correction automatique du CO

Lorsqu’une erreur est signalée par y-cruncher, l’application associe le thread logique fautif à son cœur physique. En mode automatique, seul le CO des cœurs physiques concernés est relevé du pas configuré, les autres cœurs restent inchangés et le tour en cours est relancé.

| Cas d’erreur | Mode manuel | Mode automatique |
| --- | --- | --- |
| Cœur fautif identifié | Signale l’erreur et s’arrête sans rien modifier | Corrige uniquement les cœurs physiques concernés (dédupliqués, une fois par cœur et par tour) |
| Arrêt brutal de y-cruncher sans cœur identifié | Signale l’erreur et s’arrête sans rien modifier | Corrige uniquement les cœurs du périmètre testé ; les autres restent inchangés |

Le mode manuel vérifie la stabilité de réglages existants ; le mode automatique fait converger automatiquement le CO par cœur. Le pas va de `+1` à `+5` (par défaut `+2`), avec un plafond à `+30` ; le test s’arrête automatiquement lorsqu’aucune correction n’est plus possible.

### Journal et reprise

Le journal relie les threads en erreur aux cœurs physiques et détaille les corrections du CO. Les journaux se trouvent dans `logs\`, les réglages et la progression dans `profiles\`.

**En cas de blocage du système ou de coupure de courant pendant un test, l’application se relance automatiquement après votre reconnexion à Windows et reprend l’étape interrompue.** Par défaut, la reprise corrige d’un pas tous les emplacements CO actifs ; si vous avez repris la main manuellement, vos valeurs manuelles sont conservées.

<table>
<tr>
<td width="50%" valign="top"><img src="../docs/images/stability-test.png" width="390" alt="Modes de test de stabilité, sélection des cœurs et options CO"><br><b>Test de stabilité</b> : Choisissez des tests individuels, séquentiels ou combinés, le périmètre de cœurs, la mesure individuelle et l’alignement des tensions.</td>
<td width="50%" valign="top"><img src="../docs/images/logging.png" width="390" alt="Journal d’exécution et historique"><br><b>Journal</b> : Enregistre chaque tour, les threads fautifs associés aux cœurs physiques et chaque correction automatique du CO.</td>
</tr>
</table>

### Overclocking de la DDR5

Consultez le SPD, les puces, les timings JEDEC et les profils EXPO / XMP par emplacement. Chargez les cibles depuis EXPO ou importez un profil de cette application ou de Cat-girl memoryOC. Vérifiez fréquence, timings et tensions avant l’export. Sur PC de bureau, le remplissage depuis EXPO / XMP règle aussi CPU VDDIO sur 1,40 V : le profil ne le définit pas, et la valeur par défaut de la carte mère (1,10 V) peut empêcher le démarrage.

Le bouton **Écrire dans le BIOS** est verrouillé par défaut et se débloque en activant le mode expert dans les paramètres (carte mère compatible `AMD_ACPI` requise). Vérifiez les valeurs après redémarrage et entraînement mémoire. La consultation du SPD et la modification des cibles ne nécessitent pas le mode expert.

#### Conditions de haute tension du PMIC

Cliquez sur l’état haute tension ACPI au-dessus de `DRAM VDD`. **Une seule** condition suffit pour autoriser les demandes de haute tension via ACPI.

1. Drapeau haute tension EXPO (`SPD[0x347] bit 0 = 1`).
2. Le PMIC figure dans la liste des composants autorisés par AGESA APCB.
3. Dans le BIOS, ouvrez `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` et réglez **les deux options** `VDD Stepping Control` et `VDDQ Stepping Control` sur `10 mV`.

> [!IMPORTANT]
> **Le déverrouillage ne garantit pas la tension effective.** Avec la méthode 3, un PMIC non approuvé par le fabricant de la carte mère peut rejeter la demande. Après redémarrage, comparez les relevés `DRAM VDD` et `DRAM VDDQ` de la carte mère aux cibles.
>
> Les plafonds d’écriture de `1.65 V` sur PC fixe et `1.50 V` sur portable ne sont pas des valeurs conseillées. En cas d’échec, consultez le [guide haute tension ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<table>
<tr>
<td width="33%" valign="top"><img src="../docs/images/memory-oc.png" width="260" alt="Overclocking DDR5 valeurs actuelles et cibles"><br><b>OC mémoire</b> : Comparez les valeurs actuelles et cibles (fréquence, timings, tensions, signaux) avant d’écrire dans le BIOS.</td>
<td width="33%" valign="top"><img src="../docs/images/spd-details.png" width="260" alt="Détails SPD DDR5 par emplacement"><br><b>Détails SPD</b> : Consultez les puces, capteurs PMIC, timings JEDEC et profils EXPO / XMP par emplacement.</td>
<td width="33%" valign="top"><img src="../docs/images/acpi-hv.png" width="260" alt="Conditions de haute tension ACPI"><br><b>Haute tension ACPI</b> : Vérifiez le plafond de tension actif et l’état des trois conditions de déverrouillage.</td>
</tr>
</table>

## Compatibilité

Nécessite **Windows 10 / 11 x64** et les droits d’administrateur. Les fonctions disponibles dépendent du processeur, de la carte mère et du BIOS, selon la détection au lancement.

Les tables PM Table de la plupart des processeurs Ryzen 5000 / 7000 / 9000 courants sont prises en charge. Si certaines plateformes mobiles, nouveaux modèles ou versions récentes d’AGESA présentent des relevés de puissance, tension ou fréquence manquants ou erronés, partagez les journaux de `logs\` avec votre processeur, carte mère et version de BIOS sur [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) ou dans le groupe QQ pour adaptation. Vous pouvez aussi joindre le CSV obtenu avec **Journal d'exécution → Exporter la table PM**.

| Fonction | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO par cœur, PPT / TDC / EDC | Oui | Oui | Oui |
| Modifier Fmax | — | Oui | Oui |
| Curve Shaper | — | — | Oui |
| Classement CPPC | Activer CPPC dans le BIOS | Oui | Oui |

<a id="qq-group"></a>

## 💬 Communauté et retours

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

Signalez un bogue ou proposez une fonction sur [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues). Pour poser des questions et partager vos réglages et résultats, rejoignez [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) ou recherchez le numéro du groupe dans QQ.

Précisez la version de l’application, le processeur, la carte mère, la version du BIOS et les étapes de reproduction. Masquez les données personnelles sur les captures et dans les journaux.

## 🔧 Compilation à partir des sources

<details>
<summary>.NET 8 SDK · PowerShell</summary>

Dans PowerShell, exécutez cette commande à la racine du dépôt.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

Le résultat dans `publish\` nécessite .NET 8 Desktop Runtime. La compilation copie les éléments présents à la racine (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) et ignore les absents. Téléchargez une version publiée pour obtenir tous les outils.

</details>

## 🙏 Auteurs et remerciements

Développé par [@lengmo23](https://github.com/lengmo23) ([冷漠OC](https://v.douyin.com/6VGnQBTxwIQ/)). Overclocking mémoire en collaboration avec [@纯爱出演小猪](https://v.douyin.com/yMpmAidKqdY/) (Cat-girl-memoryOC).

### Composants tiers

| Projet | Rôle |
| --- | --- |
| [ZenStates-Core](https://github.com/irusanov/ZenStates-Core) | Accès au SMU Ryzen et à ses paramètres |
| [SMUDebugTool](https://github.com/irusanov/SMUDebugTool) | Référence des commandes SMU et de la structure PM Table |
| [ryzen-smu-cli](https://github.com/rawhide-kobayashi/ryzen-smu-cli) | Fournit `inpoutx64.dll` |
| [y-cruncher](https://www.numberworld.org/y-cruncher/) | Moteur de test de charge © Alexander J. Yee |
| [PawnIO](https://pawnio.eu) | Pilote noyau pour l’accès au matériel |

## ⭐ Historique des étoiles

Si AMD Ryzen PBO Studio vous fait gagner du temps, ajoutez une étoile sur [GitHub](https://github.com/lengmo23/RyzenPboStudio) pour le faire découvrir à d’autres utilisateurs de Ryzen.

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Historique des étoiles" width="100%">
  </picture>
</a>

## 📄 Licence

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Distribué sous [GPL-3.0](../LICENSE) sans garantie. Les composants tiers conservent leurs propres licences. Voir les [mentions relatives aux tiers](../THIRD-PARTY-NOTICES.txt).
