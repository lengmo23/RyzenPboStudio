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

AMD Ryzen PBO Studio permet de régler chaque cœur, de tester les réglages avec y-cruncher et d’identifier le cœur à l’origine d’une erreur. Sur les cartes mères compatibles, l’application affiche également les données des modules DDR5 et permet de préparer les réglages mémoire à appliquer dans le BIOS.

[Premiers pas](#start) · [Réglage par IA](#mcp) · [PBO](#pbo) · [Alignement des tensions](#alignment) · [Tests de stabilité](#stability) · [DDR5](#ddr5)

> [!IMPORTANT]
> Nous avons récemment trouvé une version modifiée de ce projet distribuée sans mention de l’auteur d’origine. Vos améliorations sont les bienvenues et vous pouvez signer vos propres contributions. **Lors de la redistribution, conservez le nom de l’auteur d’origine et les mentions de droit d’auteur.** [Règles de redistribution et exemple d’attribution](#attribution)

<a id="start"></a>

## 📦 Téléchargement et premier lancement

La section **Assets** de [GitHub Releases](https://github.com/lengmo23/RyzenPboStudio/releases/latest) propose deux archives pour la première installation. Toutes deux contiennent l’application, y-cruncher et le programme d’installation de PawnIO.

- **`-net8contained.zip`** inclut .NET 8 et convient également aux systèmes dont la version de .NET est inconnue.
- L’archive **`-lite.zip`**, plus légère, nécessite l’installation préalable de [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0).

L’application utilise `-update.zip` et `-net8patch-*.zip` pour les mises à jour automatiques. Ces archives ne contiennent pas les outils.

Extraire l’intégralité de l’archive et lancer `AMD Ryzen PBO Studio.exe` en tant qu’administrateur. Si l’application le demande, autoriser l’installation du pilote [PawnIO](https://pawnio.eu) fourni. Relever les valeurs actuelles de CO, CS et Fmax avant toute modification.

> [!WARNING]
> La modification des réglages PBO ou mémoire peut entraîner des erreurs de calcul, des écrans bleus, des redémarrages ou des pertes de données. Un échec de l’entraînement mémoire peut empêcher le démarrage du PC. Enregistrer les travaux en cours avant les essais. Avant toute écriture dans le BIOS, vérifier les valeurs cibles et la procédure de récupération de la carte mère.

<a id="mcp"></a>

## 🤖 Réglage par IA via MCP

Depuis la version 4.1.0, AMD Ryzen PBO Studio prend en charge le réglage par IA via MCP. Avec [RyzenPboStudio-MCP](https://github.com/lengmo23/RyzenPboStudio-MCP), les agents IA tels que Claude Code, Codex et Cursor peuvent consulter les mesures, lancer des tests de stabilité, régler le CO, le CS et le PBO et renseigner les valeurs cibles de la mémoire.

1. Pour confier l’**installation** à un agent IA autorisé à exécuter des commandes sur le PC, lui transmettre l’instruction ci-dessous. Pour une installation manuelle, télécharger le paquet depuis [Releases](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest) et suivre le [guide d’installation en anglais](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

   ```text
   Installez RyzenPboStudio-MCP en suivant le guide d’installation du dépôt https://github.com/lengmo23/RyzenPboStudio-MCP
   ```

2. Pour **autoriser l’accès**, activer **Paramètres → Contrôle MCP** dans l’application, puis redémarrer l’agent.
3. Les **opérations confiées à l’agent** peuvent inclure la consultation de l’état du processeur, l’overclocking du processeur ou la préparation des réglages d’overclocking de la mémoire.

Le contrôle MCP est désactivé par défaut et n’accepte que les connexions locales. Chaque écriture peut réduire le CO ou le CS de `5` unités au maximum. Les valeurs PBO sont plafonnées. L’alignement des tensions procède par étapes et peut entraîner une baisse cumulée du CO plus importante. **Seul l’utilisateur peut écrire les réglages mémoire dans le BIOS.** Après un arrêt brutal, un test lancé par l’IA reste suspendu jusqu’à ce que l’utilisateur décide de le reprendre ou de le confier à l’agent.

> [!IMPORTANT]
> **Les recommandations de l’IA nécessitent une vérification.** Les valeurs et les conclusions proposées sont indicatives. La stabilité du système doit être vérifiée en charge et en utilisation courante. En cas d’erreurs, d’écrans bleus ou de redémarrages, rétablir les derniers réglages stables. Vérifier chaque paramètre mémoire avant toute écriture dans le BIOS.

<a id="pbo"></a>

## ✨ Réglage PBO et suivi en temps réel

La vue **Réglage PBO** permet de comparer les cœurs à charge égale. Le bandeau supérieur affiche la puissance, l’intensité et la température. Pour chaque cœur, le panneau du CCD indique la fréquence, la fréquence effective (**EFF**), la valeur du Curve Optimizer (**CO**) et le Core VID.

Les panneaux inférieurs permettent de régler le CO par cœur et de modifier les valeurs PPT, TDC, EDC et Fmax selon les fonctions du processeur. Sur Ryzen 9000, Curve Shaper (**CS**) gère les décalages pour cinq bandes de fréquence et trois plages de température. Chaque panneau peut s’ouvrir dans sa propre fenêtre.

*Les captures d’écran présentent des données d’exemple. Un clic sur une image l’affiche en taille réelle.*

[![Réglages PBO et suivi en temps réel](../docs/images/en/pbo-tuning.png)](../docs/images/en/pbo-tuning.png)

<details>
<summary>Test HTFmax · Effet de la température sur la fréquence maximale</summary>

[**HTFmax**](https://skatterbencher.com/2024/10/01/ryzen-9-9950x-htfmax/) (High-Temperature Fmax) désigne la limite de fréquence en mode boost qui diminue sur certains processeurs Ryzen à mesure que la température augmente. Dans la simulation ci-dessous, la limite actuelle (**Freq Limit**) reste inférieure à la valeur **Fmax** configurée à partir d’environ 64 °C. L’application estime ainsi la température à laquelle la limitation intervient.

Un clic sur **Freq Limit** affiche la courbe de la fréquence maximale en fonction de la température du processeur. Le mode **Enregistrer seulement** relève les mesures sans imposer de charge supplémentaire. L’export au format CSV permet de comparer plusieurs essais.

[![Courbe de test HTFmax](../docs/images/en/htfmax-test.png)](../docs/images/en/htfmax-test.png)

</details>

<details>
<summary>Limite de fréquence par cœur et étalonnage par CCD</summary>

La commande **Limite par cœur**, à côté du nom du CCD, permet d’étalonner la fréquence cible du CCD ou d’ajuster CPPC MaxPerf pour chaque cœur. L’option **Limite au démarrage** réapplique les limites enregistrées à l’ouverture de session.

[![Limites de fréquence par cœur](../docs/images/en/per-core-limit.png)](../docs/images/en/per-core-limit.png)

</details>

<a id="alignment"></a>

## ⚡ Mesure monocœur et alignement des tensions

Dans **Test de stabilité**, la fonction **Boost monocœur** mesure la fréquence, la fréquence effective et le Core VID avec le CO actuel. La fonction **Alignement tension** réduit les écarts de tension à fréquence égale à partir d’une valeur initiale de CO. L’application ajuste le CO directement sur le processeur, puis reporte les résultats dans l’éditeur. **Vérifier la stabilité des valeurs obtenues avant de les enregistrer manuellement.**

[![Boutons de mesure monocœur et d’alignement des tensions à droite du test de stabilité](../docs/images/en/alignment-entry.png)](../docs/images/en/alignment-entry.png)

### Déroulement de l’ajustement automatique du CO

1. L’application attribue le même **CO initial** à tous les cœurs. Le CS reste inchangé. Si le CO initial est négatif, elle mesure d’abord la tension par défaut à CO 0 pour servir de base de comparaison.
2. La **mesure monocœur** relève la fréquence et la tension de chaque cœur. Dans chaque CCD, l’application sélectionne comme référence le cœur qui demande la tension la plus basse à fréquence égale parmi les mieux classés selon le CPPC.
3. Lors de l’**alignement des tensions**, l’application réduit progressivement le CO des cœurs dont la tension dépasse celle de la référence de plus de 5 mV à fréquence égale. Elle mesure à nouveau tous les cœurs du CCD après chaque tour, dans la limite de 8 tours.
4. Lors de l’**alignement des fréquences**, l’application abaisse le CO de tout le CCD de 4 unités par tour jusqu’à ce que la fréquence cesse d’augmenter. Si la fréquence atteint Fmax avant ce point, 3 tours supplémentaires permettent de réduire la tension. L’application augmente ensuite de 2 unités le CO le plus bas mesuré sans erreur, puis mesure à nouveau tous les cœurs. Elle ajuste individuellement les cœurs dont la fréquence est inférieure de plus de 15 MHz à celle du cœur le plus rapide et annule les modifications sans gain.
5. Une même variation du CO a un effet différent sur la tension de chaque cœur. Pour corriger les écarts apparus après l’étape 4, l’application effectue un **nouvel alignement des tensions** en répétant l’étape 3 avec le CO réduit, dans la limite de 4 tours par CCD.

En cas d’erreur de calcul, l’application rétablit le dernier CO mesuré sans erreur sur le cœur concerné et cesse de le réduire pour ce cœur. En cas d’arrêt, les valeurs de CO en vigueur restent appliquées.

<details>
<summary>Alignement des tensions · Graphique et tableau des résultats</summary>

La vue **Graphique** compare les mesures par défaut (CO 0) et finales du CCD sélectionné. La bande verte couvre une plage de ±5 mV autour de la tension du cœur de référence. Dans cet exemple, six des sept autres cœurs se situent dans cette plage. Une erreur de calcul a interrompu le réglage de C05.

[![Alignement de la tension par CCD avec plage cible de ±5 mV et CO par cœur](../docs/images/en/voltage-alignment.png)](../docs/images/en/voltage-alignment.png)

Le **Tableau des résultats** indique la fréquence, la tension, l’écart de tension et le CO final de chaque cœur. Le graphique du dernier alignement terminé reste disponible pendant une mesure monocœur et après l’annulation d’un essai.

[![Mesures par cœur avant et après l’alignement des tensions, avec le CO final et l’état de chaque cœur](../docs/images/en/alignment-table.png)](../docs/images/en/alignment-table.png)

</details>

<a id="stability"></a>

## 🧪 Tests de stabilité et statistiques par cœur

Le mode **Manuel** vérifie les réglages actuels et arrête le test à la première erreur sans modifier le CO. En mode **Auto**, l’application augmente le CO des cœurs concernés et relance le test. Les options **Séquentiel** et **Tous les cœurs** conviennent à une première vérification. Le test peut aussi porter sur certains cœurs, sur un seul CCD ou sur chaque CCD à tour de rôle.

Dans l’onglet **Par cœur**, la sélection d’une ligne affiche l’heure, le test et le tour correspondant à chaque correction du CO. Dans cet exemple, le cœur C05 a généré quatre erreurs et fait l’objet d’une correction de groupe. Cinq augmentations de `+2` ont porté son CO de `−26` à `−16`. Un `?` signale une modification non confirmée.

[![Statistiques par cœur et historique du CO de C05 pendant le test de stabilité](../docs/images/en/stability-test.png)](../docs/images/en/stability-test.png)

<details>
<summary>Journal d’exécution · Correspondance entre erreurs de thread et corrections du CO</summary>

L’heure indiquée dans **Par cœur** permet de retrouver l’événement correspondant dans le **Journal d'exécution**. Dans cet exemple, y-cruncher a signalé une erreur sur le thread logique 10, qui correspond au cœur physique 05 sur ce processeur. Son CO est passé de `−26` à `−24`.

[![Journal d’exécution et historique](../docs/images/en/logging.png)](../docs/images/en/logging.png)

</details>

<details>
<summary>Tests individuels, séquentiels et combinés · Déroulement et durées par défaut</summary>

| Mode | Déroulement et personnalisation | Plan par défaut et durée estimée |
| --- | --- | --- |
| **Individuel** | Sélection de 1 test parmi les 8 tests de charge de y-cruncher (`BKT`, `BBP`, `SFTv4`, `SNT`, `SVT`, `FFTv4`, `N63`, `VT3`) ou de `YC018` (benchmark Pi 5b / 10b sollicitant la mémoire et utilisant tous les cœurs). Le nombre de tours et la durée sont réglables. | `VT3` × 10 tours, 2 min/tour (~20 min). La durée de `YC018` dépend du matériel. |
| **Séquentiel** | Tous les tours d’un test se terminent avant le début du suivant. La liste des tests, le nombre de tours et la durée sont réglables. | `VT3` 20 tours → `BKT` 10 → `SVT` 10, 2 min/tour (~80 min) |
| **Combiné** | Chaque tour enchaîne tous les tests sélectionnés. La liste des tests, le nombre de tours et la durée de chaque test sont réglables. | `VT3 → BKT → SVT` (2 min chacun) × 10 tours (~6 min/tour, ~60 min au total) |

Les durées correspondent à un seul périmètre de test. Les reprises après erreur peuvent allonger la durée totale. En mode CCD par CCD, le programme de test complet se répète sur chaque CCD.

</details>

<details>
<summary>Correction automatique du CO en cas d’erreur</summary>

L’application associe les threads logiques en erreur aux cœurs physiques correspondants. Elle augmente le CO de chaque cœur concerné d’un pas au maximum par tour. Le pas par défaut est de `+2`, réglable de `+1` à `+5`. Le test s’arrête si un cœur en erreur est déjà à `+30` ou si aucun cœur du groupe ne permet une nouvelle augmentation.

| Cas d’erreur | Mode manuel | Mode automatique |
| --- | --- | --- |
| Cœur en erreur identifié | Signalement de l’erreur et arrêt sans modification | Augmentation du CO des seuls cœurs physiques concernés, une fois par cœur et par tour |
| Arrêt brutal de y-cruncher sans cœur identifié | Signalement de l’erreur et arrêt sans modification | Augmentation du CO des seuls cœurs inclus dans le test en cours |

</details>

### Résultats et reprise des tests interrompus

Après la réussite de tous les tours, le fichier `profiles\final_offsets.txt` contient les valeurs finales du CO. Le résultat ne vaut que pour les charges testées. Avant d’activer **Appliquer PBO au démarrage**, vérifier la stabilité du système avec les applications courantes. Les journaux complets se trouvent dans `logs\`, les réglages et la progression des tests dans `profiles\`.

Après un blocage ou une coupure de courant, l’application peut reprendre l’étape interrompue à l’ouverture de session Windows. En règle générale, elle augmente le CO d’un pas sur **tous les cœurs actifs**. Si l’utilisateur a repris le contrôle du CO pendant l’interruption, les valeurs fixées manuellement sont conservées. Pour les tests lancés par l’IA, la reprise dépend de la décision de l’utilisateur.

<a id="ddr5"></a>

## 💾 Overclocking de la mémoire DDR5

Dans **OC Mémoire**, les colonnes **Actuel** et **Cible** permettent de comparer les valeurs avant de modifier la fréquence, les timings, les tensions ou les paramètres de signal. Un tiret indique que la cible est en lecture seule. Dans cet exemple, tREFI affiche `65535` sans champ de saisie.

[![Overclocking DDR5 valeurs actuelles et cibles](../docs/images/en/memory-oc.png)](../docs/images/en/memory-oc.png)

<details>
<summary>Détails SPD · Modules mémoire et profils</summary>

La sélection d’un emplacement affiche les caractéristiques des puces mémoire, les mesures du PMIC, les timings JEDEC et les profils EXPO / XMP. La consultation des données SPD et la modification des cibles restent possibles lorsque le mode expert est désactivé.

[![Détails SPD DDR5 par emplacement](../docs/images/en/spd-details.png)](../docs/images/en/spd-details.png)

</details>

Les valeurs cibles peuvent provenir d’EXPO / XMP ou d’un profil importé depuis AMD Ryzen PBO Studio ou Cat-girl memoryOC. Après vérification, le profil peut être exporté pour en conserver une copie. Sur un PC de bureau, le chargement d’EXPO / XMP fixe également la cible CPU VDDIO à `1.40 V`. Le profil ne précise pas cette tension et certains systèmes risquent de ne pas démarrer avec la valeur par défaut de `1.10 V` de la carte mère.

<details>
<summary>Haute tension DRAM ACPI · Tension maximale et conditions de déverrouillage</summary>

La commande **Haute tension DRAM ACPI**, au-dessus de **DRAM VDD**, indique les conditions que remplit le matériel. Une seule des conditions suivantes suffit pour demander une tension élevée via ACPI.

1. Le bit de haute tension EXPO est activé (`SPD[0x347] bit 0 = 1`).
2. Le PMIC figure dans la liste des composants autorisés par AGESA APCB.
3. Dans le BIOS, sous `AMD Overclocking → Onboard Voltage Control → VDDIO Voltage Control`, **les deux options** `VDD Stepping Control` et `VDDQ Stepping Control` sont réglées sur `10 mV`.

[![Conditions de haute tension ACPI](../docs/images/en/acpi-hv.png)](../docs/images/en/acpi-hv.png)

> [!IMPORTANT]
> **Le déverrouillage ne garantit pas l’application de la tension demandée.** Avec la méthode 3, un PMIC non approuvé par le fabricant de la carte mère peut rejeter la demande. Après redémarrage, comparer les relevés `DRAM VDD` et `DRAM VDDQ` de la carte mère aux valeurs cibles.
>
> Les plafonds d’écriture de `1.65 V` sur ordinateur de bureau et de `1.50 V` sur portable ne constituent pas des recommandations. En cas d’échec de l’écriture, consulter le [guide haute tension ACPI](https://lengmo23.github.io/RyzenPboStudio/en/#acpi-dram-high-voltage).

</details>

La commande **Écrire dans le BIOS** nécessite la prise en charge de `AMD_ACPI` par la carte mère et l’activation de **Paramètres → Mode expert**. Vérifier chaque cible avant de confirmer. Redémarrer le PC, attendre la fin de l’entraînement mémoire et comparer les mesures réelles aux valeurs cibles.

## ✅ Compatibilité

L’application nécessite **Windows 10 / 11 x64** et les droits d’administrateur. Les fonctions disponibles dépendent du processeur, de la carte mère et du BIOS. L’application les détecte au démarrage.

L’application prend en charge la PM Table de la plupart des processeurs Ryzen 5000 / 7000 / 9000 courants. Sur certaines plateformes mobiles, sur les modèles récents ou après une mise à jour d’AGESA, des mesures de puissance, de tension ou de fréquence peuvent manquer ou être incorrectes. Pour faciliter le diagnostic, joindre les journaux de `logs\`, les modèles de processeur et de carte mère et la version du BIOS au signalement sur [GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) ou dans le groupe QQ. Le fichier CSV obtenu via **Journal d'exécution → Exporter la table PM** peut compléter le rapport.

| Fonction | Ryzen 5000 · Zen 3 | Ryzen 7000 · Zen 4 | Ryzen 9000 · Zen 5 |
| --- | :---: | :---: | :---: |
| CO par cœur, PPT / TDC / EDC | Oui | Oui | Oui |
| Modification de Fmax | — | Oui | Oui |
| Curve Shaper | — | — | Oui |
| Classement CPPC | Activation de CPPC dans le BIOS requise | Oui | Oui |

<a id="qq-group"></a>

## 💬 Communauté et signalement des problèmes

[![GitHub Issues](https://img.shields.io/badge/GitHub-Issues-181717?logo=github&logoColor=white)](https://github.com/lengmo23/RyzenPboStudio/issues) [![QQ 1132124359](<https://img.shields.io/badge/QQ-1132124359-12B7F5?logo=qq&logoColor=white>)](https://qm.qq.com/q/H6Pdg4hcS6)

[GitHub Issues](https://github.com/lengmo23/RyzenPboStudio/issues) centralise les signalements de bogues et les demandes de fonctionnalités. Le groupe [QQ **1132124359**](https://qm.qq.com/q/H6Pdg4hcS6) est consacré aux questions techniques, aux réglages et aux résultats des tests. Il est également accessible par recherche de son numéro dans QQ.

### Signalement des problèmes et données de diagnostic

Le [formulaire de signalement en anglais](https://github.com/lengmo23/RyzenPboStudio/issues/new?template=bug_report.yml) permet de transmettre les informations disponibles sur le problème. Indiquer « Unknown » pour les éléments impossibles à confirmer.

- **Environnement** – Versions de l’application et de Windows, modèle et stepping du processeur, modèle de la carte mère, versions du BIOS et d’AGESA.
- **Configuration actuelle** – CO, CS, Fmax, PPT, TDC, EDC, Scalar, BCLK et paramètres mémoire pertinents.
- **Description du problème** – Étapes de reproduction, résultats attendu et observé, date, heure et fréquence d’apparition.
- **Pièces jointes de diagnostic** – Captures d’écran pertinentes, journaux complets de l’incident ou du test concerné, messages d’erreur d’origine et traces de pile des exceptions.
- **Problèmes de suivi ou de compatibilité** – Joindre, si disponible, le fichier CSV généré via **Journal d'exécution → Exporter la table PM**.
- **Problèmes lors des tests de stabilité** – Plan de test, cœurs concernés, statistiques par cœur et historique des corrections du CO.

**Signalement assisté par IA** – L’agent IA rassemble les données de diagnostic pertinentes disponibles ainsi que les messages d’erreur d’origine et leur contexte. Il détaille les étapes de diagnostic et les résultats des vérifications en distinguant les mesures des hypothèses.

Avant tout envoi, vérifier le texte et les pièces jointes. Supprimer les données personnelles, les numéros de série des appareils, les noms de compte et toute autre information sensible. L’agent IA doit présenter à l’utilisateur le contenu du signalement et les pièces jointes prévues, puis obtenir sa confirmation avant de transférer des fichiers ou de soumettre le signalement.

## 🔧 Compilation à partir des sources

<details>
<summary>.NET 8 SDK · PowerShell</summary>

La commande PowerShell suivante s’exécute à la racine du dépôt.

```powershell
dotnet publish .\RyzenPboStudio\RyzenPboStudio.csproj -c Release -r win-x64 `
  --self-contained false -p:DebugType=None -p:DebugSymbols=false `
  -o .\publish
```

L’exécution de la version générée dans `publish\` nécessite .NET 8 Desktop Runtime. La compilation copie les composants présents à la racine (`y-cruncher v0.8.7.9547b\`, `PawnIO_setup.exe`, `dram-presets\`) et ignore les composants absents. Les archives de première installation contiennent tous les outils.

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

Le graphique présente l’évolution du nombre d’étoiles du dépôt AMD Ryzen PBO Studio sur [GitHub](https://github.com/lengmo23/RyzenPboStudio).

<a href="https://www.star-history.com/#lengmo23/RyzenPboStudio&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date&amp;theme=dark">
    <img src="https://api.star-history.com/svg?repos=lengmo23/RyzenPboStudio&amp;type=Date" alt="AMD Ryzen PBO Studio · Historique des étoiles" width="100%">
  </picture>
</a>

<a id="attribution"></a>

## 📄 Licence

Copyright © 2026 [@lengmo23](https://github.com/lengmo23). Distribué sous [GPL-3.0](../LICENSE) sans garantie. Les composants tiers conservent leurs propres licences. Voir les [mentions relatives aux tiers](../THIRD-PARTY-NOTICES.txt).

Conservez les mentions de licence et d’absence de garantie et joignez le texte intégral de la GPL-3.0. Distribuez toute version modifiée sous la GPL-3.0 en indiquant clairement que vous avez modifié le logiciel et à quelle date. Si vous proposez des exécutables en téléchargement, ajoutez sur la même page un lien permettant d’obtenir sans frais supplémentaires le code source complet correspondant à cette version.

Nous vous suggérons de citer le projet dans la fenêtre « À propos » ou les notes de version, par exemple de la manière suivante.

> Ce logiciel est basé sur [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio), développé par [@lengmo23](https://github.com/lengmo23) (冷漠OC).
