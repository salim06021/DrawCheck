# Reconstruction du source 1.1.1

Décembre 2026 : le source d'origine est perdu (SSD mort). Il a été reconstruit à partir des binaires de
la release 1.1.1 (`DrawCheck.exe`, `DrawCheck.Core.dll`, SHA-256 dans les notes de la Release GitHub `v1.1.1`).

## Méthode

1. Décompilation avec `ilspycmd` 9.1, en lui donnant les DLL d'interop de SOLIDWORKS 2026 (aucun
   avertissement `//IL_` restant).
2. Projets SDK-style net48 / x64 ; `LangVersion` 10.
3. Nombres passés à l'API remplacés par les constantes d'enum SOLIDWORKS (constantes de compilation :
   le code machine ne change pas).
4. Nouveau projet de tests xUnit : 160 tests unitaires, 18 tests d'intégration.

Compilation : 0 erreur, 0 avertissement, sans aucune correction du code décompilé.

## Vérification : le code reconstruit fait-il exactement la même chose que la 1.1.1 ?

### 1. Comparaison du code compilé

Les deux builds (1.1.1 et reconstruit) ont été décompilés de la même façon, une classe par fichier, et comparés.

- `DrawCheck.exe` : identique.
- `DrawCheck.Core.dll` : 36 classes sur 39 identiques. Les 3 autres diffèrent par la façon dont le
  compilateur range les valeurs intermédiaires, sans effet sur le résultat :
  - `ConfigLoader.Parse` / `ReadProperties` : valeurs placées dans des variables locales avant l'appel,
    dans le même ordre d'évaluation (expressions sans effet de bord) ;
  - `DrawingContext.ReadSheets`, `ViewAnnotations.Read` : seuls les noms des variables de boucle diffèrent
    (réutilisation des emplacements locaux).
- Aucune version de C# ne reproduit ces 3 classes à l'octet près : le compilateur d'origine n'était pas
  exactement le même. Mêmes assemblies référencées, même version 1.1.1.

### 2. Mêmes sorties, sans SOLIDWORKS

- **Tests unitaires** : les 160 tests passent sur la DLL reconstruite **et** sur la DLL 1.1.1 d'origine
  (mêmes tests, DLL remplacée). Ils vérifient les messages au caractère près.
- **Entrées aléatoires** : 63 400 appels (graine fixe) sur les deux DLL : texte avec accents,
  espaces Unicode et caractères invalides, fichiers de configuration abîmés, propriétés, cotes, esquisses,
  notes, rapports HTML et CSV dans 5 langues régionales (fr-FR, en-US, de-DE, invariante, ar-SA), noms de
  versions, choix de l'installation SOLIDWORKS. **0 ligne différente**, exceptions comprises.

### 3. Mêmes sorties, dans SOLIDWORKS 2026

Mode dossier (plans ouverts cachés, en lecture seule) sur les 20 plans d'exemple installés avec
SOLIDWORKS 2026 (`C:\Users\Public\Documents\SOLIDWORKS\SOLIDWORKS 2026\samples`, sous-dossiers compris),
avec la configuration livrée. Toutes les lignes de résultat et le rapport HTML ont été comparés, sauf les temps.

- 1.1.1 et reconstruit : **997 lignes identiques**. Deux passages du reconstruit : identiques aussi.
- Couverture : R1, R3, R4, R5 donnent des ERROR, des OK et des UNVERIFIABLE ; R2 donne des OK et
  des UNVERIFIABLE (aucun plan d'exemple n'a de cote modifiée à la main) ; aucun problème de lecture seule.

### Limites

- R2 en ERROR sur un vrai plan n'a pas été comparé (pas de plan d'exemple qui le déclenche) ; couvert
  par la comparaison du code compilé et par les entrées aléatoires de `DimensionCheck`.
- L'interface (`MainForm`, double-clic, export) n'a pas été pilotée ; son code compilé est identique.
- Les 8 plans de test de `TEST_DRAWINGS.md` n'existent pas encore : les tests d'intégration qui les
  utilisent ne peuvent pas passer avant leur création.
- Vérifié avec SOLIDWORKS 2026 uniquement.
