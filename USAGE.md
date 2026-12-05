# DrawCheck 1.1.3 — mode d'emploi

DrawCheck contrôle la mise en plan SOLIDWORKS ouverte, ou tous les plans d'un dossier, avant envoi.
Il ne modifie, ne reconstruit et n'enregistre jamais un fichier.

## Installation

- Windows 10 ou 11, SOLIDWORKS **2020 ou plus récent**, .NET Framework 4.8 (déjà présent sous Windows 10/11).
- Copier le dossier `DrawCheck` (exe, DLL, `drawcheck.config.json`) où vous voulez. Aucune installation,
  aucun droit administrateur. Aucun fichier SOLIDWORKS n'est fourni : DrawCheck utilise les DLL d'interop
  de la version de SOLIDWORKS installée sur le poste (trouvée dans le registre).
- Lancer DrawCheck avec les **mêmes droits** que SOLIDWORKS : si l'un est lancé « en tant
  qu'administrateur » et pas l'autre, la connexion échoue.

## Utilisation

1. Ouvrir le plan dans SOLIDWORKS et en faire la fenêtre active.
2. Lancer `DrawCheck.exe`, cliquer **Check active drawing**.
3. Lire le résumé en haut (« 3 errors, 1 unverifiable »), puis les résultats par contrôle :
   🟢 **OK** · 🔴 **ERROR** : à corriger · 🟠 **UNVERIFIABLE** : DrawCheck n'a pas pu conclure, la raison est écrite. À vérifier à la main.
4. **Double-clic** sur une ligne : DrawCheck active la feuille et sélectionne la cote, l'annotation ou
   la vue dans SOLIDWORKS.
5. **Export report** : une page HTML (plan, date, version de SOLIDWORKS, tous les résultats), à joindre à l'envoi.

Après une correction dans SOLIDWORKS, cliquer à nouveau **Check active drawing**.

## Contrôler un dossier entier (avant une mise en fabrication)

1. Cocher ou décocher **Include subfolders** (coché par défaut), puis cliquer **Check folder…** et choisir le dossier.
2. Chaque plan `.slddrw` (sauf les fichiers temporaires `~$…`) est ouvert **caché, en lecture seule**, contrôlé,
   puis refermé sans enregistrement. Un plan que vous avez déjà ouvert est contrôlé tel quel et reste ouvert.
3. La barre montre « 12 / 50 – nom du plan ». **Cancel** arrête après le plan en cours.
4. Résultat : le total en haut (« 50 drawings: 38 OK, 9 with errors, 3 unverifiable »), le temps total et
   moyen, puis un tableau (plan, statut 🟢🔴🟠, erreurs, non vérifiables, règles en erreur).
   **Clic** sur une ligne : le détail en dessous. **Double-clic** : le plan s'ouvre dans SOLIDWORKS ;
   utiliser alors **Check active drawing** pour sélectionner ses éléments.
5. **Export report** enregistre deux fichiers de même nom : `.html` (récapitulatif + détail de chaque plan)
   et `.csv` (une ligne par plan ; séparateur de liste et symbole décimal pris dans les réglages régionaux de Windows, donc il s'ouvre en colonnes dans Excel ; accents en UTF-8).
6. À la fin, DrawCheck vérifie qu'il n'a laissé aucun document ouvert et qu'aucun plan n'est marqué
   « à enregistrer » ; sinon une fenêtre d'avertissement le dit.

Un plan qui ne s'ouvre pas ou qui fait échouer SOLIDWORKS donne une ligne 🟠 avec la raison ; le contrôle
continue avec les suivants. Pendant le contrôle d'un dossier, ne pas ouvrir de plans dans SOLIDWORKS.

## Les 5 contrôles

| | Contrôle | ERROR quand… |
|---|---|---|
| R1 | Propriétés obligatoires (cartouche) | la propriété est absente, vide (après évaluation) ou vaut « Not specified » / « Non spécifié » |
| R2 | Cotes modifiées à la main | le texte de la cote ne contient plus `<DIM>`, ou la valeur est forcée (« Remplacer la valeur ») |
| R3 | Annotations détachées | une cote ou une annotation est détachée (« dangling ») |
| R4 | Esquisses des pièces | une esquisse d'une pièce du plan n'est pas totalement contrainte |
| R5 | Note de tolérances générales | aucune note de la feuille (fond de plan compris) ne contient un des mots-clés |

Si la pièce n'est pas chargée (plan ouvert en mode mise en plan détaillée), DrawCheck l'ouvre
**cachée et en lecture seule**, la contrôle, puis la referme sans l'enregistrer.

## Configuration : `drawcheck.config.json`

Le fichier est à côté de `DrawCheck.exe` et lu au démarrage. Après une modification, relancer
DrawCheck. S'il est invalide, DrawCheck affiche quelle clé corriger et refuse de contrôler.

```json
{
  "R1": {
    "enabled": true,
    "properties": [
      { "name": "Description", "source": "model" },
      { "name": "DrawnBy",     "source": "drawing" },
      { "name": "Revision",    "source": "both" }
    ]
  },
  "R2": { "enabled": true },
  "R3": { "enabled": true },
  "R4": { "enabled": false },
  "R5": { "enabled": true, "keywords": [ "ISO 2768", "GENERAL TOLERANCES", "TOLÉRANCES GÉNÉRALES" ] }
}
```

- **Activer / désactiver un contrôle** : `"enabled": true` ou `false`. Les 5 contrôles doivent être listés.
- **R1, `source`** : `"drawing"` = propriétés du plan, `"model"` = propriétés de la pièce ou de
  l'assemblage montré (celui des propriétés de feuille s'il y en a plusieurs), `"both"` = remplie dans les deux.
- **R5, `keywords`** : majuscules et accents ignorés (`iso 2768` trouve `ISO 2768`).
- Une clé mal orthographiée, une propriété en double ou une liste vide d'un contrôle actif est refusée :
  une faute de frappe ne peut pas désactiver un contrôle en silence.

## Limites connues

- R1 : si une propriété est définie à la fois au niveau fichier et dans la configuration avec des valeurs
  différentes → UNVERIFIABLE (DrawCheck ne sait pas laquelle le cartouche affiche).
- R2 : les annotations de perçage → UNVERIFIABLE pour le texte (non lisible par l'API) ; la valeur forcée
  reste contrôlée. Valeurs forcées affichées en mm pour les longueurs, en nombre brut pour les angles.
- R4 : une vue d'**assemblage** → UNVERIFIABLE ; les pièces de l'assemblage ne sont pas parcourues.
- R5 : seul le texte des **notes** est lu, pas celui des blocs ni des tableaux.
- Dossier : SOLIDWORKS ne peut pas ouvrir deux documents de même nom en même temps ; un plan dont un
  homonyme est déjà ouvert → 🟠 « a document with the same name is already open ».
- Dossier : SOLIDWORKS échoue à lire les annotations d'une vue qui contient une **tolérance géométrique**
  quand le plan est ouvert **caché** (erreur `0x80010105`, vu avec SOLIDWORKS 2026) → R3 🟠 pour cette vue
  (nommée), R5 🟠 seulement si aucune note de tolérances n'est trouvée ailleurs sur la feuille ; R2 reste
  contrôlé. L'ouvrir (double-clic) et utiliser **Check active drawing**. Le premier échec de ce type dans
  une session SOLIDWORKS peut prendre plusieurs minutes.
