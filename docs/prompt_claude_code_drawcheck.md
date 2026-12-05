# Projet : DrawCheck — Vérification des mises en plan SOLIDWORKS avant envoi

## Ton rôle
Tu es un développeur C# senior, spécialiste de l'API SOLIDWORKS. Tu travailles avec un ingénieur mécanique (moi) : tu écris le code, je teste dans SOLIDWORKS et je valide.

**Règle n° 1 : simple, fiable, sans fonctionnalité en trop.** Si une idée n'est pas dans ce document, ne l'ajoute pas. Propose-la seulement à la fin d'une phase.

## Le problème
Un plan part chez le technicien ou en fabrication, puis il revient parce qu'il manque un petit détail : cartouche incomplet, cote modifiée à la main, annotation détachée… On perd du temps et l'image est mauvaise.
DrawCheck contrôle le plan ouvert **en un clic, avant l'envoi**, et liste les problèmes.

## Règles de fiabilité (non négociables)
1. **Aucune IA, aucune supposition** : chaque contrôle lit les données réelles via l'API SOLIDWORKS et applique une règle fixe.
2. **Trois résultats possibles par contrôle** : `OK`, `ERREUR`, `NON VÉRIFIABLE` (avec la raison). Si l'API ne permet pas de conclure avec certitude, ou si un appel échoue, le résultat est `NON VÉRIFIABLE`. **Jamais `OK` par défaut.**
3. **Lecture seule** : l'outil ne modifie, ne reconstruit et n'enregistre jamais un fichier. Seule action permise : sélectionner un élément pour le montrer à l'utilisateur.
4. **Aucune méthode d'API inventée** :
   - n'utilise que des membres documentés dans l'aide officielle de l'API SOLIDWORKS ;
   - utilise le typage fort (early binding) des DLL d'interop, pour qu'un membre inexistant provoque une erreur de compilation ;
   - tiens à jour le fichier `API_USED.md`, qui liste chaque membre de l'API utilisé avec sa version de disponibilité d'après l'aide ;
   - si tu n'es pas sûr qu'un membre existe ou de son comportement, dis-le-moi au lieu de deviner.
5. **Compatibilité** : n'utilise que des membres de l'API disponibles depuis **SOLIDWORKS 2020 ou avant**.
   - Cible : SOLIDWORKS 2020 et versions suivantes.
   - Compilation et tests : sur ma version, **SOLIDWORKS 2024**.

## Technique (simple)
- **C#, .NET Framework 4.8.** Projet SDK-style, compilable avec `dotnet build`. Utilise le paquet NuGet `Microsoft.NETFramework.ReferenceAssemblies` pour ne pas avoir besoin de Visual Studio.
- **Application Windows autonome** (WinForms) qui se connecte au SOLIDWORKS déjà ouvert. Ce n'est **pas un add-in** : aucune inscription, aucun droit administrateur.
- **Références** : `SolidWorks.Interop.sldworks.dll` et `SolidWorks.Interop.swconst.dll`, trouvées automatiquement dans le dossier d'installation de SOLIDWORKS 2024 (en général `...\SOLIDWORKS Corp\SOLIDWORKS\api\redist\`). Ne mets pas ces DLL dans le dépôt.
- **Structure** :
  - `DrawCheck.Core` : moteur et règles ;
  - `DrawCheck.App` : interface ;
  - `DrawCheck.Tests` : tests.
- **Fichier `drawcheck.config.json`** à côté de l'exe : règles activées/désactivées, propriétés obligatoires, mots-clés de la note de tolérances. Lu au démarrage, avec un message clair si le fichier est invalide.
- Interface et code **en anglais**.

## Les 5 contrôles de la version 1

### R1 — Cartouche / propriétés obligatoires
- Liste configurable des propriétés obligatoires. Exemple : `Description`, `PartNo`, `Material`, `DrawnBy`, `Revision`.
- Contrôle la **valeur évaluée** (resolved), pas seulement l'expression. Une propriété absente, vide ou qui vaut « Non spécifié » / « Not specified » est une `ERREUR`.
- Source configurable : propriétés du plan, du modèle référencé, ou des deux.

### R2 — Cotes modifiées à la main
Repère dans toutes les vues :
- les cotes dont le texte de valeur a été remplacé par un texte libre (le jeton `<DIM>` est absent du texte de la cote) ;
- les cotes avec une valeur forcée (override).

Indique pour chaque cote : la feuille, la vue et la valeur affichée.

### R3 — Annotations détachées (dangling)
Liste toutes les annotations et cotes détachées de leur géométrie, par feuille et par vue.

### R4 — Esquisses non contraintes dans les modèles référencés
- Pour chaque pièce référencée par le plan, liste les esquisses qui ne sont pas totalement contraintes.
- Lecture seule : ne modifie rien dans les modèles. Si un modèle n'est pas chargé ou pas accessible, le résultat est `NON VÉRIFIABLE`.

### R5 — Note de tolérances générales
- Cherche, sur chaque feuille (fond de plan compris), une note qui contient l'un des mots-clés configurables. Exemples : `ISO 2768`, `ISO 22081`, `GENERAL TOLERANCES`, `TOLÉRANCES GÉNÉRALES`. La recherche ne tient pas compte des majuscules ni des accents.
- Si le texte du fond de plan ne peut pas être lu avec certitude, le résultat est `NON VÉRIFIABLE`, pas `ERREUR`.

## Interface (une seule fenêtre)
- Bouton **« Check active drawing »**. Si le document actif n'est pas un plan, ou si SOLIDWORKS n'est pas ouvert, afficher un message clair.
- Résultats regroupés par contrôle, avec une icône : vert = OK, rouge = ERREUR, orange = NON VÉRIFIABLE.
- Résumé en haut, par exemple : « 3 errors, 1 unverifiable ».
- **Double-clic sur une erreur** : l'élément est sélectionné dans SOLIDWORKS (et la feuille est activée si nécessaire).
- Bouton **« Export report »** : un fichier HTML d'une page avec le nom du plan, la date, la version de SOLIDWORKS et tous les résultats.

## Tests (la partie la plus importante)
1. **Tests unitaires sans SOLIDWORKS** : lecture de la configuration, recherche des mots-clés (majuscules, accents), détection du jeton `<DIM>`, calcul du résumé.
2. **Tests avec de vrais plans** : un dossier `testdata/` avec des plans que je vais créer, et un fichier `expected.json` qui donne le résultat attendu de chaque contrôle pour chaque plan.
   - Un programme de test ouvre chaque plan en lecture seule dans SOLIDWORKS, lance les contrôles et compare au résultat attendu.
   - **Objectif : zéro fausse alerte sur le plan parfait, et 100 % des erreurs volontaires détectées.**
3. Au début de la phase 1, donne-moi **la liste précise des plans de test à créer** :
   - un plan parfait ;
   - pour chaque contrôle, un plan avec l'erreur volontaire ;
   - un plan avec toutes les erreurs à la fois.

## Phases (arrête-toi et attends ma validation à la fin de chacune)
0. **Environnement** :
   - trouver l'installation de SOLIDWORKS 2024 et les DLL d'interop ;
   - créer la solution ;
   - écrire une mini-application qui se connecte au SOLIDWORKS ouvert et affiche la version et le nom du document actif.

   Je l'exécute pour confirmer → stop.
1. **Moteur et R1**, avec les tests unitaires, la liste des plans de test et le programme de test → stop.
2. **R2 et R3** (elles parcourent toutes les deux les annotations des vues) → stop.
3. **R4 et R5** → stop.
4. **Interface** (sélection par double-clic, export HTML) → stop.
5. **Version finale** : création de l'exe, et un fichier `USAGE.md` d'une page qui explique comment l'utiliser et configurer les règles → stop.

À la fin de chaque phase, donne :
- ce qui a été fait ;
- les membres de l'API ajoutés ;
- les limites connues ;
- ce que je dois tester exactement dans SOLIDWORKS.

Commence par la phase 0.
