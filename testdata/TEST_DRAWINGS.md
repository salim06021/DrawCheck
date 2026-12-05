# Plans de test à créer

5 pièces dans `testdata/models/`, 8 plans dans `testdata/`. Les noms doivent être **exactement**
ceux-ci : `expected.json` les cite.

Les plans sont créés dans **SOLIDWORKS en anglais** : les noms de feuilles (`Sheet1`, `Sheet2`) et
d'esquisses (`Sketch1`, `Sketch2`) cités ici et dans `expected.json` sont ceux de l'interface anglaise.

Les fichiers SOLIDWORKS ne sont pas dans le dépôt git (ils enregistrent le chemin absolu du PC) :
ils sont à recréer sur chaque poste d'après ce document.

Crée d'abord toutes les pièces, puis les plans. Pour les plans 04 et 08, il y a un ordre précis
(voir « annotations détachées »).

## Génération automatique

`tools/GenerateTestData` crée les 13 fichiers par l'API SOLIDWORKS, d'après ce document. SOLIDWORKS
ouvert, aucun document ouvert, depuis la racine du dépôt :

```powershell
dotnet build tools\GenerateTestData\GenerateTestData.csproj -p:Platform=x64 -c Release
tools\GenerateTestData\bin\x64\Release\net48\GenerateTestData.exe
```

Il refuse d'écraser des fichiers existants sans `--overwrite`. Chaque étape est relue par l'API et
affichée ; un résultat inattendu arrête tout. À la fin, il rouvre les 8 plans en lecture seule et
affiche ce qu'il y relit. **Il ne remplace pas le contrôle à l'œil** des plans dans SOLIDWORKS.

Écarts et choix par rapport à la procédure manuelle :

- Noms anglais imposés quelle que soit la langue de SOLIDWORKS : `Sketch1`, `Sketch2`, `Boss-Extrude1`,
  `Hole`, configuration `Default`, feuilles `Sheet1` / `Sheet2`. Les autres noms (plans de référence,
  vues, annotations) restent dans la langue de SOLIDWORKS.
- Fond de plan : `a3 - iso.slddrt` du dossier `lang\english\sheetformat`, A3 paysage, premier dièdre,
  échelle 1:1.
- Note à repère des plans 04 et 08 : texte `HOLE`.
- Cote 100 des plans 03 et 08 : cote de référence du plan, pas la cote de modèle (voir « Cote 100 »).
- Plans 04 et 08 : après la suppression du trou, toutes les annotations détachées **autres** que la
  cote de référence et la note à repère sont supprimées (les cotes du trou insérées par « Model Items »
  et la marque de centre). Le générateur affiche chaque suppression et vérifie qu'il reste exactement
  2 annotations détachées.

## Règles communes

- **Fond de plan :** choisis un format A3 ou A4 dont le cartouche ne contient **aucun** des mots-clés
  de tolérance : `ISO 2768`, `ISO 22081`, `GENERAL TOLERANCES`, `TOLÉRANCES GÉNÉRALES`. Vérifie-le en
  éditant le fond de plan. Sinon, les plans 06 et 07 ne testeraient rien.
- **Propriétés du plan** (File > Properties > Custom, niveau fichier) : `DrawnBy` = `JD` et
  `Revision` = `A`. Si le modèle de mise en plan crée déjà ces propriétés, remplace leur valeur.
- **Vues :** face, dessus et isométrique de la pièce. Puis « Model Items » > cotes
  « marked for drawing », insérées dans **toutes les vues** : l'épaisseur de 10 doit
  apparaître quelque part.
- **Note de tolérances**, posée sur la feuille (pas dans le fond de plan) : `GENERAL TOLERANCES ISO 2768-mK`.
- Ne déplace aucune cote, ne modifie rien d'autre que ce qui est demandé.

## Pièces (`testdata/models/`)

| Fichier | Contenu |
|---|---|
| `TD_Plate.SLDPRT` | **La pièce parfaite.** `Sketch1` sur le plan de face (Front Plane) : rectangle 100 × 60 cotes, un coin sur l'origine, totalement contrainte (noire). Bossage extrudé 10 mm. `Sketch2` sur la face avant : un cercle Ø 10 positionné à 20 / 20 des bords, totalement contrainte. Enlèvement de matière « Through All », renommé `Hole`. Matériau : AISI 304. Propriétés personnalisées **niveau fichier** (onglet Custom, pas « Configuration Specific ») : `Description` = `Test plate`, `PartNo` = `TD-001`, `Material` = `"SW-Material@TD_Plate.SLDPRT"` (choisir *Material* dans la liste, la valeur évaluée doit afficher AISI 304). Une seule configuration. |
| `TD_Plate_NoProps.SLDPRT` | Copie de `TD_Plate` (Save As). Supprimer la propriété `Description`. Vider la valeur de `PartNo` (garder la ligne, sans valeur). Retirer le matériau (Edit Material > Remove) : `Material` doit afficher « not specified ». |
| `TD_Plate_Underdefined.SLDPRT` | Copie de `TD_Plate`. Dans `Sketch1`, supprimer la cote **60**. L'esquisse doit être « Under Defined » (bleue). Rien d'autre. |
| `TD_Plate_Dangling.SLDPRT` | Copie de `TD_Plate`, sans changement au départ. Elle sera modifiée pendant la création du plan 04. |
| `TD_Plate_AllErrors.SLDPRT` | Copie de `TD_Plate`. Faire les changements de `TD_Plate_NoProps` (propriétés et matériau) et de `TD_Plate_Underdefined` (cote 60). Le trou sera supprimé pendant la création du plan 08. |

## Plans (`testdata/`)

Crée chaque plan comme un nouveau plan à partir de la pièce indiquée, avec les règles communes,
puis applique la colonne « Erreur volontaire ».

| Fichier | Pièce | Erreur volontaire |
|---|---|---|
| `01_perfect.SLDDRW` | `TD_Plate` | Aucune |
| `02_R1_missing_properties.SLDDRW` | `TD_Plate_NoProps` | Propriétés du plan : **supprimer** `DrawnBy`, **vider** `Revision` |
| `03_R2_modified_dimensions.SLDDRW` | `TD_Plate` | Cote **100** : dans la vue de face, supprimer la cote de modèle 100 (du plan seulement), la remplacer par une **cote de référence** du bord inférieur, puis dans son texte effacer `<DIM>` et taper `100` (voir « Cote 100 » ci-dessous). Cote d'épaisseur **10** : cocher « Override value » et mettre `12` |
| `04_R3_dangling_annotations.SLDDRW` | `TD_Plate_Dangling` | Voir « annotations détachées » ci-dessous |
| `05_R4_underdefined_sketch.SLDDRW` | `TD_Plate_Underdefined` | Aucune dans le plan (l'erreur est dans la pièce) |
| `06_R5_missing_tolerance_note.SLDDRW` | `TD_Plate` | **Deux feuilles.** `Sheet1` complète, **avec** la note. Ajouter `Sheet2` avec une vue de face de `TD_Plate` et **sans** note de tolérances |
| `07_R5_note_in_sheet_format.SLDDRW` | `TD_Plate` | **Pas** de note sur la feuille. À la place, éditer le fond de plan (Edit Sheet Format) et y ajouter la note `Tolérances générales : iso 2768-m` (minuscules et accents exprès), puis revenir à la feuille |
| `08_all_errors.SLDDRW` | `TD_Plate_AllErrors` | Toutes les erreurs : propriétés du plan comme 02 ; cotes comme 03 ; annotations détachées comme 04 ; **aucune** note de tolérances |

### Annotations détachées (plans 04 et 08)

1. Crée le plan à partir de la pièce, avec ses vues, alors que le trou existe encore.
2. Dans la vue de face, ajoute **une cote de référence** (Smart Dimension, dans le plan)
   entre le bord du trou et le bord gauche de la plaque.
3. Ajoute **une note avec ligne de repère** dont la flèche est accrochée au bord du trou.
4. Enregistre le plan et ferme-le.
5. Ouvre la pièce (`TD_Plate_Dangling` ou `TD_Plate_AllErrors`), supprime l'enlèvement de matière
   `Hole` avec son esquisse, puis enregistre la pièce.
6. Rouvre le plan : la cote et la note doivent apparaître comme détachées (couleur « dangling »).
   Enregistre le plan.

### Cote 100 (plans 03 et 08)

Le texte d'une cote de **modèle** (`D1@Sketch1`, insérée par « Model Items ») est enregistré dans la
**pièce**, pas dans le plan : seul l'indicateur « valeur masquée » reste dans le plan. Modifié depuis le
plan, ce texte est perdu si la pièce n'est pas enregistrée (la cote s'affiche alors vide). S'il est
enregistré, il change `TD_Plate`, partagée avec les plans 01, 06 et 07. On utilise donc une cote de
**référence**, dont le texte appartient au plan :

1. Dans la vue de face, sélectionne la cote 100 et supprime-la (elle disparaît du plan, la pièce la garde).
2. Smart Dimension sur le bord inférieur de la plaque : cote de référence de 100, placée au même endroit.
3. Dans son texte de cote, efface `<DIM>` et tape `100`. Enregistre le plan, **pas** la pièce.

Contrôle : refermé puis rouvert, le plan doit afficher `100` ; DrawCheck doit signaler
`value replaced by text (no <DIM> in the dimension text), shows "100"`.

## Résultats attendus (`expected.json`)

Nombre d'erreurs (ERROR) attendues par contrôle. Une case vide = OK.

| Plan | R1 | R2 | R3 | R4 | R5 | Total | Détail |
|---|---|---|---|---|---|---|---|
| 01 | | | | | | **0** | Tout OK : zéro fausse alerte |
| 02 | 5 | | | | | **5** | `Description` absente, `PartNo` vide, `Material` « not specified », `DrawnBy` absente, `Revision` vide |
| 03 | | 2 | | | | **2** | Cote 100 en texte libre (pas de `<DIM>`), cote 10 forcée à 12 |
| 04 | | | 2 | | | **2** | La cote de référence et la note à repère, détachées |
| 05 | | | | 1 | | **1** | `Sketch1` de `TD_Plate_Underdefined` sous-contrainte |
| 06 | | | | | 1 | **1** | `Sheet2` sans note (`Sheet1` OK) |
| 07 | | | | | | **0** | Tout OK : la note du fond de plan compte (casse et accents ignorés) |
| 08 | 5 | 2 | 2 | 1 | 1 | **11** | Toutes les erreurs de 02 à 06 réunies |

Chaque plan est contrôlé deux fois : ouvert normalement, et en mode mise en plan détaillée (pièces
non chargées). Le mode dossier doit donner les mêmes résultats, ligne pour ligne.

## Lancer les tests avec SOLIDWORKS

Les tests sont écrits avec **xUnit** (adaptateur VSTest `xunit.runner.visualstudio` 2.8.2). Les tests
qui pilotent SOLIDWORKS portent le trait `Category=SolidWorks` et sont regroupés dans **une seule
collection xUnit** : ils s'exécutent l'un après l'autre, jamais en parallèle (en parallèle, ils se
gênent dans la même session SOLIDWORKS).

1. Ouvre SOLIDWORKS (2020 ou plus récent) et ferme tous les documents.
2. Depuis la racine du dépôt :

```powershell
dotnet test tests\DrawCheck.Tests\DrawCheck.Tests.csproj -p:Platform=x64 --filter "Category=SolidWorks" --logger "console;verbosity=detailed"
```

Tests unitaires seuls, sans SOLIDWORKS :

```powershell
dotnet test tests\DrawCheck.Tests\DrawCheck.Tests.csproj -p:Platform=x64 --filter "Category!=SolidWorks"
```

18 tests SOLIDWORKS : la connexion, chaque plan ouvert normalement (8), chaque plan ouvert en mode mise
en plan détaillée (8), et le mode dossier sur `testdata/` (1). Chaque test ouvre le plan caché, en lecture
seule, lance les contrôles, affiche le détail de chaque contrôle, compare au résultat de `expected.json`,
vérifie que le plan n'est pas marqué « à enregistrer », puis le ferme sans l'enregistrer.
Un plan absent fait échouer son test avec le message « Test drawing(s) not found ».
