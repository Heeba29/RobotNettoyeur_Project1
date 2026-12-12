# Points de test – Robot nettoyeur (Projet 12)

Chaque point est testé avec un bouton du panneau (section « Points de test »)
ou par construction du code. Résultat : OK, ÉCHEC expliqué, ou NON TESTÉ avec la raison.

| # | Point de test | Comment le vérifier | Résultat | Explication |
|---|---|---|---|---|
| 1 | Le robot ne tombe jamais dans l'escalier, quelle que soit la stratégie | Bouton « Escalier » (4 stratégies, 150 s chacune) | À REMPLIR | Le réflexe anti-chute est prioritaire sur la stratégie et sur le retour à la base |
| 2 | Couverture d'une salle carrée vide = calcul à la main, à 1 % près | Bouton « Couverture salle vide » | ÉCHEC (5,44 % mesuré, 6,49 % attendu, écart 1,05 point) | Le calcul à la main est en surface continue (brosse de 36 cm). La grille a des cases de 10 cm : 36 cm de brosse = 3 cases = 30 cm comptés |
| 3 | Les stratégies ne lisent que les capteurs | Par construction | OK | Les stratégies sont dans un assembly séparé (`RobotNettoyeur.Strategies.asmdef`, sans référence à Unity). Elles ne reçoivent que `SensorReadings` |
| 4 | Même graine = même trajet et même couverture | Bouton « Même graine » | OK | Graine 7, deux passages : 417 / 417 cases et 14,23 m / 14,23 m |
| 5 | Sous 15 % de batterie, le robot atteint la base et ne s'arrête jamais à 0 % loin d'elle | Bouton « Batterie < 15 % » (départ à 22 %) | À REMPLIR | Retour sur le plus court chemin de la trajectoire mémorisée, plus un retour anticipé si l'autonomie restante est juste |
| 6 | À timeScale 5, résultats comparables à timeScale 1, à 2 % près | Bouton « timeScale 1 vs 5 » | À REMPLIR | Toute la logique tourne en `FixedUpdate` à pas fixe (0,02 s), le temps simulé est un nombre de pas |
| 7 | Le CSV a une ligne par essai : stratégie, graine, couverture, temps, batterie | Bouton « Expérience complète », puis ouvrir `results.csv` | À REMPLIR | `results.csv` est écrit à la racine du projet à la fin de l'expérience |

## Détail du point en échec (n° 2)
Calcul à la main : une ligne de 2,6 m avec une brosse de 36 cm balaie
2,6 × 0,36 + π × 0,18² = 1,038 m², soit 6,49 % d'une salle de 16 m².
La grille compte des cases dont le centre est sous la brosse : sur une trajectoire alignée
sur le centre des cases, 3 cases (30 cm) sont comptées au lieu de 36 cm, d'où 5,44 %.
Ce n'est pas un défaut de déplacement du robot mais une limite de résolution de la grille.