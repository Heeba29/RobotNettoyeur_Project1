# Robot nettoyeur – Projet 12 (Unity 6000.6.5f1)

Un robot aspirateur nettoie un loft meublé en ne percevant que ses capteurs
(pare-chocs, rayons vers l'avant, rayons vers le bas pour le vide).
Quatre stratégies de nettoyage sont écrites derrière une interface `ICleaningStrategy`
et comparées : part du sol nettoyée, temps, batterie.

Dépôt : https://github.com/Heeba29/RobotNettoyeur_Project1

## Lancer le projet
1. Cloner le dépôt : `git clone https://github.com/Heeba29/RobotNettoyeur_Project1.git`
2. Ouvrir le dossier avec Unity Hub, version **6000.6.5f1** (le premier import du loft est long).
3. Ouvrir la scène `Assets/Scenes/RobotNettoyeur.unity`
   (sinon menu **Robot Nettoyeur → Créer et ouvrir la scène**).
4. Appuyer sur **Play**. La maison, le robot, la grille et le panneau se construisent seuls.

## Contrôles (panneau à gauche, à la souris)
| Contrôle | Effet |
|---|---|
| Scène : Loft / Salle vide / Escalier | Choisit la scène (loft réel, salle carrée 4×4 m, salle avec escalier) |
| Stratégie | RandomBounce, Spiral, WallFollow ou Rows |
| Graine | Nombre qui rend les choix aléatoires reproductibles |
| Curseur timeScale | Accélère le temps simulé, de ×1 à ×20 |
| Essai unique (10 min) | Une stratégie, une graine, 10 minutes simulées |
| Expérience complète (20 essais) | 4 stratégies × 5 graines, écrit `results.csv` |
| Arrêter | Interrompt l'essai en cours |
| Vue : dessus / suivi | Caméra de dessus ou caméra qui suit le robot |
| Afficher toit/étage | Réaffiche le toit et la mezzanine |
| Boutons « Points de test » | Lancent les tests d'acceptation (résultat OK ou ÉCHEC dans le panneau) |

## Comment jouer
1. Choisir **Loft**, une stratégie, une graine et un timeScale (×10 pour regarder).
2. Cliquer sur **Essai unique** : le robot part de la base (disque vert).
3. La couche marron est la saleté : elle disparaît sous la brosse. Le panneau affiche l'état,
   la couverture en %, la batterie, la distance, les retours à la base et les chutes.
4. Sous 15 % de batterie, le robot rentre à la base, se recharge, retourne à son point d'arrêt et reprend.
5. **Expérience complète** (environ 10 min à ×20) produit le fichier `results.csv`
   (une ligne par essai : stratégie, graine, couverture, temps, batterie, plus quelques colonnes en plus).

## Architecture
- `Assets/RobotNettoyeur/Strategies/` : interface `ICleaningStrategy`, `SensorReadings` et les 4 stratégies.
  Assembly séparé sans référence à Unity : une stratégie ne peut lire que les capteurs.
- `Assets/RobotNettoyeur/Scripts/` : `RobotController` (état, réflexe anti-chute prioritaire),
  `RobotSensors`, `RobotBattery`, `TrailGraph` + `DockReturn` (retour à la base),
  `CoverageGrid` (cases de 10 cm), `SimulationManager` (essais, expérience, CSV, tests), `SimulationPanel`.
- `Assets/Resources/Models/` : `LoftHouse.fbx` et `VacuumCleaner.fbx`.

## Bugs connus
- **Test « Couverture salle vide » en échec** : 5,44 % mesuré pour 6,49 % attendu (1,05 point d'écart, tolérance 1 point).
  Le calcul à la main est fait en surface continue (brosse de 36 cm) alors que la grille a des cases de 10 cm :
  36 cm de brosse = 3 cases = 30 cm de largeur comptée.
- Le loft ne contient pas d'escalier identifiable : l'escalier (fosse de 1×2 m, 8 marches) est ajouté par code.
- Le toit et la mezzanine sont masqués en vue de dessus (ils sont fusionnés avec les murs dans le FBX).
- Les murs ne sont pas dessinés en vue de dessus : la forme de la maison se lit grâce à la couche de saleté.
- À timeScale ×5, l'expérience complète dure environ 40 min réelles (environ 10 min à ×20).
- À REMPLIR : autres problèmes constatés.

## Résultats
Moyennes sur 5 graines, 10 minutes simulées, scène Loft (à reprendre dans `results.csv`) :

| Stratégie | Couverture moyenne (%) | Batterie finale (%) | Retours à la base |
|---|---|---|---|
| RandomBounce | À REMPLIR | À REMPLIR | À REMPLIR |
| Spiral | À REMPLIR | À REMPLIR | À REMPLIR |
| WallFollow | À REMPLIR | À REMPLIR | À REMPLIR |
| Rows | À REMPLIR | À REMPLIR | À REMPLIR |

## Points de test
| Point de test | Résultat | Explication |
|---|---|---|
| Le robot ne tombe jamais dans l'escalier, quelle que soit la stratégie | À REMPLIR (bouton « Escalier ») | Le réflexe anti-chute est prioritaire sur la stratégie et sur le retour à la base |
| Couverture d'une salle carrée vide = calcul à la main, à 1 % près | ÉCHEC (5,44 % mesuré, 6,49 % attendu) | Le calcul est en surface continue, la grille compte des cases de 10 cm (voir Bugs connus) |
| Les stratégies ne lisent que les capteurs | OK | Assembly séparé sans référence à Unity : elles ne reçoivent que `SensorReadings` |
| La même graine donne le même trajet et la même couverture | OK | Graine 7, deux passages : 417 / 417 cases et 14,23 m / 14,23 m |
| Sous 15 % de batterie le robot atteint la base, jamais à 0 % loin d'elle | À REMPLIR (bouton « Batterie < 15 % ») | Retour sur le plus court chemin de la trajectoire mémorisée, plus un retour anticipé si l'autonomie est juste |
| À timeScale 5, résultats comparables à timeScale 1, à 2 % près | À REMPLIR (bouton « timeScale 1 vs 5 ») | La logique tourne en `FixedUpdate` à pas fixe (0,02 s) |
| Le CSV a une ligne par essai : stratégie, graine, couverture, temps, batterie | À REMPLIR | `results.csv` écrit à la fin de l'expérience complète |