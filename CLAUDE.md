# CLAUDE.md — DrawCheck

Contrôle d'une mise en plan SOLIDWORKS (`.slddrw`) avant envoi : la mise en plan active ou tout un dossier,
**en lecture seule**. Application WinForms autonome (pas un add-in), C#, .NET Framework 4.8.
Utilisateur : ingénieur mécanique ; il teste dans SOLIDWORKS, Claude écrit le code.

## Origine du code (important)

Le source d'origine a été perdu (SSD mort, décembre 2026). **Tout `src/` est une décompilation ILSpy
(`ilspycmd` 9.1) de la release 1.1.1**, faite sans les DLL d'interop SOLIDWORKS sous la main. Conséquences :

- Noms de variables locales génériques (`val`, `num`, `text`…), commentaires d'origine perdus.
- Constantes SOLIDWORKS en dur : enums affichés en nombres (`GetText(3)`, `GetType() != 4`,
  `(swAnnotationType_e)x - 1 switch { 3 => … }`). Lignes `//IL_…` = endroits où ILSpy manquait les types.
  Certains de ces endroits **ne compileront pas** tels quels (ex. `ViewAnnotations.TypeName`).
- **À faire dès que SOLIDWORKS est installé** : redécompiler avec les références pour retrouver les
  noms d'enums, puis comparer et reporter :
  `ilspycmd -p -o <tmp> -r "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist" -r release-1.1.1 release-1.1.1\DrawCheck.Core.dll`
- Référence de comportement : les binaires d'origine sont dans `release-1.1.1/` (ignoré par git).
  Un comportement différent du code reconstruit par rapport à la 1.1.1 = bug de reconstruction.

## Arborescence

```
DrawCheck.sln              plateformes x64 uniquement
Directory.Build.props      net48, x64, version 1.1.1, références interop SOLIDWORKS (Private=false)
src/DrawCheck.Core/        moteur : ConfigLoader, CheckEngine + IRule, DrawingRun, FolderRun/FolderCheck,
                           HtmlReport, FolderCsv, Selection, SolidWorksLocator, SwConnection
src/DrawCheck.Core/Rules/  R1TitleBlockProperties … R5ToleranceNote
src/DrawCheck.App/         Program (enregistre le résolveur d'interop, puis MainForm), MainForm,
                           drawcheck.config.json (copié à côté de l'exe)
testdata/TEST_DRAWINGS.md  les 8 plans de test (SOLIDWORKS anglais) et leurs résultats attendus
docs/prompt_claude_code_drawcheck.md  spécification d'origine (rôle, règles, phases) : la relire
release-1.1.1/             binaires d'origine, hors git ; sauvegardés dans la Release GitHub v1.1.1
```

## Règles R1–R5

R1 propriétés obligatoires du cartouche (source `drawing` / `model` / `both`) · R2 cotes modifiées à
la main (texte sans `<DIM>` ou valeur forcée) · R3 annotations détachées · R4 esquisses pas totalement
contraintes · R5 note de tolérances générales (mots-clés, casse et accents ignorés).

## Build

Prérequis : .NET 8 SDK et SOLIDWORKS 2024 installé (les DLL d'interop sont prises dans
`$(SolidWorksDir)\api\redist`, par défaut `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS`).

```powershell
dotnet build DrawCheck.sln -p:Platform=x64
dotnet build DrawCheck.sln -p:Platform=x64 -p:SolidWorksDir="D:\SOLIDWORKS"
```

**Pas encore compilé depuis la reconstruction.** Le projet de tests n'existe plus (voir « Manquant »).

À l'exécution, `SolidWorksLocator` lit `HKLM\SOFTWARE\SolidWorks\SOLIDWORKS yyyy\Setup` (2020+) et
charge l'interop depuis `api\redist`. Lancer DrawCheck avec les mêmes droits que SOLIDWORKS.

## Manquant (perdu avec le SSD)

- `tests/DrawCheck.Tests` : 143 tests unitaires + 18 tests d'intégration. Framework : **xUnit**,
  adaptateur VSTest `xunit.runner.visualstudio` 2.8.2. Les tests SOLIDWORKS ont le trait
  `Category=SolidWorks` et sont dans **une seule collection** (exécution séquentielle : en parallèle
  ils se gênent dans SOLIDWORKS).
- `testdata/expected.json` (à refaire d'après le tableau « Résultats attendus » de `TEST_DRAWINGS.md`),
  ainsi que les plans et pièces de test (à recréer dans SOLIDWORKS ; ils restent hors git).
- `API_USED.md` (liste des membres de l'API avec leur version), `docs/images/` (captures du README).

## Règles de travail (spécification d'origine)

- Simple, fiable, sans fonctionnalité en trop ; proposer les idées en fin de phase.
- Aucune IA dans la détection. Trois résultats : OK / ERROR / UNVERIFIABLE, **jamais OK par défaut**.
- Lecture seule stricte : la seule action permise est d'activer une feuille et de sélectionner un élément.
- Uniquement des membres documentés de l'API SOLIDWORKS, disponibles depuis 2020, en early binding ;
  tenir `API_USED.md` à jour ; en cas de doute sur un membre, le dire plutôt que deviner.
- Interface et code en anglais. Pas de DLL SOLIDWORKS, d'exe ni de fichier SOLIDWORKS dans git.
