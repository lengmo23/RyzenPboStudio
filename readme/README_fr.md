<div align="center">

# AMD Ryzen PBO Studio

**Réglages et tests de stabilité sous Windows pour AMD Ryzen 5000, 7000 et 9000**

[![Version](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio?label=Version&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio/releases/latest)
[![Téléchargements](https://img.shields.io/github/downloads/lengmo23/RyzenPboStudio/total?label=T%C3%A9l%C3%A9chargements&color=2ea44f)](https://github.com/lengmo23/RyzenPboStudio/releases)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![Licence](https://img.shields.io/badge/Licence-GPL--3.0-A42E2B)](../LICENSE)

[English](../README.md) · [简体中文](README_zh_cn.md) · [繁體中文](README_zh_tw.md) · [日本語](README_ja.md) · [한국어](README_ko.md) · [Deutsch](README_de.md) · [Español](README_es.md) · **Français** · [Português (Brasil)](README_pt_br.md) · [Русский](README_ru.md)

[Télécharger la dernière version](https://github.com/lengmo23/RyzenPboStudio/releases/latest) · [Guide d’utilisation](https://lengmo23.github.io/RyzenPboStudio/en/)

</div>

AMD Ryzen PBO Studio permet de régler le Curve Optimizer (CO) par cœur, de suivre les fréquences, la température et la consommation en temps réel et de tester la stabilité avec y-cruncher. Si un thread échoue, l’application identifie le cœur physique et peut corriger son CO puis relancer le test automatiquement.

Vous pouvez aussi consulter les données SPD et les profils EXPO / XMP de la DDR5 et régler la fréquence, les timings et les tensions sur les cartes mères compatibles.

![Réglages PBO et suivi en temps réel](../docs/images/pbo-tuning.png)

## 📦 Téléchargement et premier lancement

Dans **Assets** sur [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest), choisissez le fichier selon son suffixe. Les deux archives contiennent y-cruncher et le programme d’installation de PawnIO.

| Votre PC | Archive |
| --- | --- |
| Installation de .NET 8 incertaine ou démarrage direct après extraction | **`-net8contained.zip`** environnement d’exécution inclus |
| [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) déjà installé | **`-lite.zip`** plus légère |

`update` et `net8patch` servent aux mises à jour automatiques.

> [!WARNING]
> Modifier le PBO ou la mémoire peut entraîner des erreurs de calcul, des écrans bleus, des redémarrages ou des pertes de données. Un échec de l’entraînement mémoire peut bloquer le démarrage. Enregistrez votre travail. Avant d’écrire dans le BIOS, vérifiez les cibles et la procédure de récupération de la carte mère.

1. **Extrayez toute l’archive**, y compris `tools` et `lang`, dans un dossier accessible en écriture. Lancez `AMD Ryzen PBO Studio.exe` en tant qu’administrateur.
2. Si nécessaire, acceptez l’installation du pilote [PawnIO](https://pawnio.eu) fourni. Dans les réglages PBO, vérifiez les fréquences par cœur, le CO et la consommation.
3. Gardez les valeurs actuelles. Dans le test de stabilité, choisissez le mode manuel et tous les cœurs, sélectionnez les tests et lancez-les.
4. Consultez chaque tour dans le journal. Après réussite de tous les tests, les CO finaux figurent dans `profiles\final_offsets.txt`. Seules les charges choisies ont été vérifiées. Essayez vos applications habituelles avant d’activer le PBO automatique au démarrage.

## ✨ Fonctionnalités

### Réglage et suivi par cœur

- **Réglage PBO** — Modifiez le CO par cœur, PPT, TDC, EDC et FMax si disponible. Sur Ryzen 9000, Curve Shaper (CS) propose cinq plages de fréquences et trois plages de températures.
- **Mesure individuelle** — Relevez la fréquence, la fréquence effective, le VID et le Core VID de chaque cœur sans modifier les réglages.
- **Alignement des tensions** — L’application compare les tensions à fréquence égale avec un cœur de référence par CCD et propose des CO dans l’éditeur. Validez-les sous charge et enregistrez-les manuellement.
- **Test HTFmax et limites par cœur** — Suivez le plafond de fréquence quand la température monte et limitez chaque cœur séparément.

<details>
<summary>Test HTFmax et limites par cœur</summary>

![HTFmax](../docs/images/htfmax-test.png)
![Test HTFmax et limites par cœur](../docs/images/per-core-limit.png)

</details>

### Tests de charge par cœur ou CCD

Testez tous les cœurs, une sélection, un CCD ou chaque CCD à tour de rôle. Pour débuter, utilisez le **test séquentiel** par défaut.

| Mode | Déroulement | Durée par défaut |
| --- | --- | --- |
| **Individuel** | Cochez un ou plusieurs tests et réglez le nombre et la durée des tours. | 2 min par test et par tour |
| **Séquentiel (conseillé pour débuter)** | Terminez 20 tours de VT3, puis 10 de BKT et 10 de SVT. | 2 min par tour, environ 80 min au total |
| **Combiné** | Chaque tour enchaîne VT3 → BKT → SVT, sur 10 tours. | 2 min par test, environ 6 min par tour et 60 min au total |

Estimations pour une sélection, hors transitions et reprises. En mode CCD par CCD, la séquence complète se répète sur chaque CCD.

#### Quels cœurs sont ajustés en cas d’erreur ?

Supposons que le Curve Optimizer (CO) soit réglé sur `-20` pour tous les cœurs. Au 8ᵉ tour, y-cruncher signale une erreur. L’application identifie le cœur physique associé au thread en cause. Si seul le cœur 3 échoue, le mode automatique le passe à `-18` avec le pas par défaut, laisse les autres à `-20` et relance le tour complet.

| Résultat | Mode manuel | Mode automatique |
| --- | --- | --- |
| Cœurs fautifs identifiés | Signale l’erreur et s’arrête sans rien modifier | Corrige le CO une fois par cœur physique concerné |
| Arrêt brutal de y-cruncher sans identification du cœur | Signale l’erreur et s’arrête sans rien modifier | Corrige le CO uniquement pour les cœurs du test en cours |

**Utilisez le mode manuel pour valider vos réglages.** Le mode automatique corrige le CO et relance le test. Le pas va de `+1` à `+5` (par défaut `+2`). Le test s’arrête si la limite de `+30` empêche toute correction.

![Quels cœurs sont ajustés en cas d’erreur ?](../docs/images/stability-test.png)

### Journal et reprise

Le journal relie les threads en erreur aux cœurs physiques et détaille les corrections du CO. Les journaux se trouvent dans `logs\`, les réglages et la progression dans `profiles\`.

**Après un blocage du système ou une coupure de courant**, reconnectez-vous à Windows pour reprendre l’étape interrompue. La reprise corrige d’un pas toutes les entrées CO actives, sauf si vous avez repris la main au repos. Vos valeurs sont alors conservées.

<details>
<summary>Journal et reprise</summary>

![Journal et reprise](../docs/images/logging.png)

</details>

### Overclocking de la DDR5

Consultez le SPD, les puces, les timings JEDEC et les profils EXPO / XMP par emplacement. Chargez les cibles depuis EXPO ou importez un profil de cette application ou de Cat-girl memoryOC. Vérifiez fréquence, timings et tensions avant l’export.

![Overclocking de la DDR5](../docs/images/memory-oc.png)

**L’écriture dans le BIOS** nécessite une carte mère compatible `AMD_ACPI` et le mode expert dans les paramètres. Vérifiez les valeurs après redémarrage et entraînement mémoire. La consultation du SPD et la modification des cibles restent possibles sans mode expert.

#### Conditions de haute tension du PMIC

Cliquez sur l’état haute tension ACPI au-dessus de `DRAM VDD`. **Une seule** condition suffit pour autoriser les demandes de haute tension via ACPI.

1. Le drapeau haute tension EXPO est actif (`SPD[0x347] bit 0 = 1`).
2. Le PMIC figure dans la liste des composants autorisés par AGESA APCB.
3. Dans le BIOS, ouvrez `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control` et réglez **les deux options** `VDD Stepping Control` et `VDDQ Stepping Control` sur `10 mV`.

> [!IMPORTANT]
> **Le déverrouillage ne garantit pas la tension effective.** Avec la méthode 3, un PMIC non approuvé par le fabricant de la carte mère peut rejeter la demande. Après redémarrage, comparez les relevés `DRAM VDD` et `DRAM VDDQ` de la carte mère aux cibles.
>
> Les plafonds d’écriture de `1.65 V` sur PC fixe et `1.50 V` sur portable ne sont pas des valeurs conseillées. En cas d’échec, consultez le [guide haute tension ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

<details>
<summary>SPD · Conditions de haute tension du PMIC</summary>

![DDR5 SPD](../docs/images/spd-details.png)
![Conditions de haute tension du PMIC](../docs/images/acpi-hv.png)

</details>

## Compatibilité

Il faut **Windows 10 / 11 x64**, les droits d’administrateur et un pilote PawnIO opérationnel. Les fonctions détectées dépendent du processeur, de la carte mère et du BIOS.

| Fonction | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO par cœur, PPT / TDC / EDC | Oui | Oui | Oui |
| Modifier FMax | — | Oui | Oui |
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
