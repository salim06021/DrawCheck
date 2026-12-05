# Plans de test à créer

5 pièces dans `testdata/models/`, 8 plans dans `testdata/`. Les noms doivent être **exactement**
ceux-ci : `expected.json` les cite.

Crée d'abord toutes les pièces, puis les plans. Pour les plans 04 et 08, il y a un ordre précis
(voir « annotations détachées »).

## Règles communes

- **Fond de plan :** choisis un format A3 ou A4 dont le cartouche ne contient **aucun** des mots-clés
  de tolérance : `ISO 2768`, `ISO 22081`, `GENERAL TOLERANCES`, `TOLÉRANCES GÉNÉRALES`. Vérifie-le en
  éditant le fond de plan. Sinon, les plans 06 et 07 ne testeraient rien.
- **Propriétés du plan** (Fichier > Propriétés > Personnalisé, niveau fichier) : `DrawnBy` = `JD` et
  `Revision` = `A`. Si le modèle de mise en plan crée déjà ces propriétés, remplace leur valeur.
- **Vues :** face, dessus et isométrique de la pièce. Puis « Éléments du modèle » > cotes
  « marquées pour la mise en plan », insérées dans **toutes les vues** : l'épaisseur de 10 doit
  apparaître quelque part.
- **Note de tolérances**, posée sur la feuille (pas dans le fond de plan) : `GENERAL TOLERANCES ISO 2768-mK`.
- Ne déplace aucune cote, ne modifie rien d'autre que ce qui est demandé.

## Pièces (`testdata/models/`)

| Fichier | Contenu |
|---|---|
| `TD_Plate.SLDPRT` | **La pièce parfaite.** Esquisse1 sur le plan de face : rectangle 100 × 60 cotes, un coin sur l'origine, totalement contrainte (noire). Bossage extrudé 10 mm. Esquisse2 sur la face avant : un cercle Ø 10 positionné à 20 / 20 des bords, totalement contrainte. Enlèvement de matière « à travers tout », renommé `Hole`. Matériau : AISI 304. Propriétés personnalisées **niveau fichier** (onglet Personnalisé, pas « Spécifique à la configuration ») : `Description` = `Test plate`, `PartNo` = `TD-001`, `Material` = `"SW-Material@TD_Plate.SLDPRT"` (choisir *Material* dans la liste, la valeur évaluée doit afficher AISI 304). Une seule configuration. |
| `TD_Plate_NoProps.SLDPRT` | Copie de `TD_Plate` (Enregistrer sous). Supprimer la propriété `Description`. Vider la valeur de `PartNo` (garder la ligne, sans valeur). Retirer le matériau (Éditer le matériau > Retirer) : `Material` doit afficher « non spécifié » / « not specified ». |
| `TD_Plate_Underdefined.SLDPRT` | Copie de `TD_Plate`. Dans Esquisse1, supprimer la cote **60**. L'esquisse doit être « Sous-contrainte » (bleue). Rien d'autre. |
| `TD_Plate_Dangling.SLDPRT` | Copie de `TD_Plate`, sans changement au départ. Elle sera modifiée pendant la création du plan 04. |
| `TD_Plate_AllErrors.SLDPRT` | Copie de `TD_Plate`. Faire les changements de `TD_Plate_NoProps` (propriétés et matériau) et de `TD_Plate_Underdefined` (cote 60). Le trou sera supprimé pendant la création du plan 08. |

## Plans (`testdata/`)

Crée chaque plan comme un nouveau plan à partir de la pièce indiquée, avec les règles communes,
puis applique la colonne « Erreur volontaire ».

| Fichier | Pièce | Erreur volontaire | Résultat attendu |
|---|---|---|---|
| `01_perfect.SLDDRW` | `TD_Plate` | Aucune | Tout OK |
| `02_R1_missing_properties.SLDDRW` | `TD_Plate_NoProps` | Propriétés du plan : **supprimer** `DrawnBy`, **vider** `Revision` | R1 ERREUR, 5 erreurs : Description absente, PartNo vide, Material non spécifié, DrawnBy absente, Revision vide |
| `03_R2_modified_dimensions.SLDDRW` | `TD_Plate` | Cote **100** : dans le texte de cote, effacer `<DIM>` et taper `100` à la main. Cote d'épaisseur **10** : cocher « Remplacer la valeur » (Override value) et mettre `12` | R2 ERREUR, 2 erreurs |
| `04_R3_dangling_annotations.SLDDRW` | `TD_Plate_Dangling` | Voir « annotations détachées » ci-dessous | R3 ERREUR, 2 erreurs |
| `05_R4_underdefined_sketch.SLDDRW` | `TD_Plate_Underdefined` | Aucune dans le plan (l'erreur est dans la pièce) | R4 ERREUR, 1 erreur (Esquisse1) |
| `06_R5_missing_tolerance_note.SLDDRW` | `TD_Plate` | **Deux feuilles.** Feuille1 complète, avec la note. Ajouter Feuille2 avec une vue de face de `TD_Plate` et **sans** note de tolérances | R5 ERREUR, 1 erreur (Feuille2) |
| `07_R5_note_in_sheet_format.SLDDRW` | `TD_Plate` | **Pas** de note sur la feuille. À la place, éditer le fond de plan et y ajouter la note `Tolérances générales : iso 2768-m` (minuscules et accents exprès), puis revenir à la feuille | R5 OK (la note du fond de plan compte) |
| `08_all_errors.SLDDRW` | `TD_Plate_AllErrors` | Toutes les erreurs : propriétés du plan comme 02 ; cotes comme 03 ; annotations détachées comme 04 ; **aucune** note de tolérances | R1 5, R2 2, R3 2, R4 1, R5 1 erreurs |

### Annotations détachées (plans 04 et 08)

1. Crée le plan à partir de la pièce, avec ses vues, alors que le trou existe encore.
2. Dans la vue de face, ajoute **une cote de référence** (outil Cotation intelligente, dans le plan)
   entre le bord du trou et le bord gauche de la plaque.
3. Ajoute **une note avec ligne de repère** dont la flèche est accrochée au bord du trou.
4. Enregistre le plan et ferme-le.
5. Ouvre la pièce (`TD_Plate_Dangling` ou `TD_Plate_AllErrors`), supprime l'enlèvement de matière
   `Hole` avec son esquisse, puis enregistre la pièce.
6. Rouvre le plan : la cote et la note doivent apparaître comme détachées (couleur « dangling »).
   Enregistre le plan.

## Lancer le programme de test

1. Ouvre SOLIDWORKS 2024 et ferme tous les documents.
2. Lance :

```powershell
& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test "C:\Users\User\Desktop\claude\DrawCheck\tests\DrawCheck.Tests\DrawCheck.Tests.csproj" -p:Platform=x64 --filter "Category=SolidWorks" --logger "console;verbosity=detailed"
```

Le programme ouvre chaque plan en lecture seule, lance les contrôles, affiche le détail de chaque
contrôle, compare au résultat de `expected.json`, puis ferme le plan sans l'enregistrer.
Les contrôles pas encore écrits (R2 à R5 en phase 1) sont signalés « not implemented yet, skipped ».
