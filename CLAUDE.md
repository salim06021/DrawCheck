# CLAUDE.md — DrawCheck

Contrôle d'une mise en plan SOLIDWORKS (`.slddrw`) avant envoi : la mise en plan active ou tout un dossier,
**en lecture seule**. Application WinForms autonome (pas un add-in), C#, .NET Framework 4.8.
Utilisateur : ingénieur mécanique ; il teste dans SOLIDWORKS, Claude écrit le code.

## Origine du code (important)

Le source d'origine a été perdu (SSD mort, décembre 2026). **`src/` est une décompilation ILSpy de la
release 1.1.1** (`ilspycmd` 9.1, avec les DLL d'interop de SOLIDWORKS 2026), puis :

- les nombres passés à l'API ont été remplacés par les constantes d'enum SOLIDWORKS (`(int)swNote`…) ;
  ce sont des constantes de compilation, le code machine ne change pas ;
- noms de variables locales génériques (`num`, `text`…) et commentaires d'origine perdus : à
  renommer au fil des modifications, pas en masse.

**Équivalence vérifiée avec la 1.1.1** (détail et méthode : [docs/RECONSTRUCTION.md](docs/RECONSTRUCTION.md)) :
le code décompilé du nouveau build est identique à celui de la 1.1.1 (exe identique ; dans la DLL, 3 classes
diffèrent uniquement par des variables intermédiaires du compilateur) ; mêmes sorties sur les tests unitaires,
sur 63 400 entrées aléatoires et sur les 20 plans d'exemple de SOLIDWORKS 2026.

Référence de comportement : binaires d'origine dans `release-1.1.1/` (hors git ; zip dans la Release
GitHub `v1.1.1`). Un comportement différent de la 1.1.1 sans changement voulu = bug.

## Arborescence

```
DrawCheck.sln              plateformes x64 uniquement
Directory.Build.props      net48, x64, C# 10, version 1.1.2, références interop SOLIDWORKS (Private=false)
src/DrawCheck.Core/        moteur : ConfigLoader, CheckEngine + IRule, DrawingRun, FolderRun/FolderCheck,
                           HtmlReport, FolderCsv, Selection, SolidWorksLocator, SwConnection
src/DrawCheck.Core/Rules/  R1TitleBlockProperties … R5ToleranceNote
src/DrawCheck.App/         Program (enregistre le résolveur d'interop, puis MainForm), MainForm,
                           drawcheck.config.json (copié à côté de l'exe)
tests/DrawCheck.Tests/     xUnit : tests unitaires + SolidWorks/ (tests d'intégration)
tools/GenerateTestData/    outil de dev : crée les pièces et plans de testdata/ par l'API (jamais livré)
testdata/                  TEST_DRAWINGS.md (plans à créer, SOLIDWORKS anglais), expected.json
API_USED.md                membres de l'API SOLIDWORKS appelés, avec leur disponibilité d'après l'aide
docs/                      spécification d'origine (à relire), RECONSTRUCTION.md
release-1.1.1/             binaires d'origine, hors git
```

## Règles R1–R5

R1 propriétés obligatoires du cartouche (source `drawing` / `model` / `both`) · R2 cotes modifiées à
la main (texte sans `<DIM>` ou valeur forcée) · R3 annotations détachées · R4 esquisses pas totalement
contraintes · R5 note de tolérances générales (mots-clés, casse et accents ignorés).

## Build et tests

Prérequis : .NET 8 SDK et SOLIDWORKS 2020+ installé (interop prise dans `$(SolidWorksDir)\api\redist`,
par défaut `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS`). Poste actuel : **SOLIDWORKS 2026** (interop 34.2 ;
la 1.1.1 avait été compilée avec la 2024, interop 32.1). `LangVersion` reste à 10 : c'est la version
qui reproduit la 1.1.1 (pas d'attribut `RefSafetyRules`).

```powershell
dotnet build DrawCheck.sln -p:Platform=x64 -c Release
dotnet test tests\DrawCheck.Tests\DrawCheck.Tests.csproj -p:Platform=x64 --filter "Category!=SolidWorks"
dotnet test tests\DrawCheck.Tests\DrawCheck.Tests.csproj -p:Platform=x64 --filter "Category=SolidWorks"
```

- Tests unitaires (160) : sans SOLIDWORKS, mais il faut l'interop pour compiler. Le projet de tests copie
  l'interop à côté de ses DLL (`Private=true`) ; l'appli, elle, ne la livre jamais.
- Tests d'intégration (18, trait `Category=SolidWorks`, une seule collection xUnit, séquentielle) :
  SOLIDWORKS ouvert, aucun document ouvert. 8 plans × (ouvert normalement + mode mise en plan détaillée)
  + mode dossier + connexion. **Ils échouent tant que les plans de `testdata/` n'ont pas été créés**
  d'après `TEST_DRAWINGS.md` (hors git) : `tools\GenerateTestData` les crée (section « Génération
  automatique » de `TEST_DRAWINGS.md`), puis contrôle à l'œil dans SOLIDWORKS.

À l'exécution, `SolidWorksLocator` lit `HKLM\SOFTWARE\SolidWorks\SOLIDWORKS yyyy\Setup` (2020+) et
charge l'interop depuis `api\redist`. Lancer DrawCheck avec les mêmes droits que SOLIDWORKS.

## Manquant (perdu avec le SSD)

- Les plans et pièces de test (`testdata/*.SLDDRW`, `testdata/models/`) : à recréer avec
  `tools\GenerateTestData` (ou à la main), puis à contrôler à l'œil.

Les captures du README (`docs/images/`) ont été refaites avec la 1.1.2 (plan 08, mode dossier sur `testdata/`).

## Règles de travail (spécification d'origine)

- Simple, fiable, sans fonctionnalité en trop ; proposer les idées en fin de phase.
- Aucune IA dans la détection. Trois résultats : OK / ERROR / UNVERIFIABLE, **jamais OK par défaut**.
- Lecture seule stricte : la seule action permise est d'activer une feuille et de sélectionner un élément.
- Uniquement des membres documentés de l'API SOLIDWORKS, disponibles depuis 2020, en early binding ;
  tenir `API_USED.md` à jour (liste tirée du code compilé, disponibilité tirée de l'aide installée
  `api\sldworksapi.chm` ; procédure en fin de fichier) ; en cas de doute sur un membre, le dire plutôt que deviner.
- Interface et code en anglais. Pas de DLL SOLIDWORKS, d'exe ni de fichier SOLIDWORKS dans git.
